using System;
using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Java Wedge Forwarder inventory page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelInventorytoWedgeForwarder class.
    /// - The tags that the reader reads are sent to the wedge forwarder through an UDP socket, the
    ///   address and the duplicate filter of the forwarder are configured by the settings page.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is ported
    ///   one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler is
    ///   marshalled to the UI thread before any bound property is changed.
    /// </summary>
    public partial class ViewModelInventorytoWedgeForwarder : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        private readonly IAudioManager _audioManager;

        /// <summary>True while the inventory is running.</summary>
        private bool _startInventory = true;

        /// <summary>True while the button of the reader is held down.</summary>
        private bool _keyDown;

        /// <summary>The number of new tags that triggered the alert.</summary>
        private int _tagCountForAlert;

        /// <summary>True when a tag was found while the alert was armed.</summary>
        private bool _newTagFound;

        /// <summary>True while the tag counter timer is running.</summary>
        private bool _tagCount = false;

        /// <summary>The number of tags that were counted during the current second.</summary>
        private int _tagsCount;

        /// <summary>The text of the start/stop inventory button.</summary>
        [ObservableProperty]
        public partial string StartInventoryButtonText { get; set; } = "Start Inventory";

        /// <summary>The text of the tag counter, the tags are counted once per second.</summary>
        [ObservableProperty]
        public partial string TagPerSecondText { get; set; } = "0 tags/s";

        /// <summary>The text of the tag counter.</summary>
        [ObservableProperty]
        public partial string NumberOfTagsText { get; set; } = "0 tags";

        /// <summary>The text of the battery voltage label.</summary>
        [ObservableProperty]
        public partial string LabelVoltage { get; set; } = "";

        /// <summary>The height of the list view rows.</summary>
        [ObservableProperty]
        public partial int ListViewRowHeight { get; set; } = -1;

        /// <summary>The time of the inventory start.</summary>
        private DateTime _inventoryStartTime;

        /// <summary>The elapsed inventory time.</summary>
        private double _inventoryTime = 0;

        /// <summary>True while the voltage event handler must not refresh the label.</summary>
        private bool _cancelVoltageValue = false;

        /// <summary>The timer that counts the tags once per second.</summary>
        private Timer? _tagCountTimer;

        /// <summary>The tags that are shown in the list.</summary>
        public ObservableCollection<TagInfoViewModel> TagInfoList { get; } = new ObservableCollection<TagInfoViewModel>();

        public ViewModelInventorytoWedgeForwarder(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Properties

        /// <summary>
        /// The caption of the filter, it shows when a filter is enabled.
        /// </summary>
        public string FilterIndicator =>
            (GlobalVariable._PREFILTER_Enable || GlobalVariable._POSTFILTER_MASK_Enable || GlobalVariable._RSSIFILTER_Type != CSLibrary.Constants.RSSIFILTERTYPE.DISABLE) ? "Filter On" : "";

        /// <summary>
        /// The time of the inventory, the value is in seconds.
        /// </summary>
        public string InventoryTime => ((uint)_inventoryTime).ToString() + "s";

        #endregion

        #region Lifecycle

        public void OnAppearing()
        {
            SetEvent(true);

            InventorySetting();
        }

        public void OnDisappearing()
        {
            StopInventory();

            SetEvent(false);
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Starts the inventory, or stops it when it is already running.
        /// </summary>
        [RelayCommand]
        private void StartInventoryButton()
        {
            if (_startInventory)
                StartInventory();
            else
                StopInventory();
        }

        /// <summary>
        /// Clears the list of the tags.
        /// </summary>
        [RelayCommand]
        private void ClearButton()
        {
            ClearClick();
        }

        #endregion

        #region Event handling

        private void SetEvent(bool enable)
        {
            // The reader is shared by every page, therefore the handlers of this page have to be
            // removed, otherwise they would still receive the events of the next page.
            GlobalVariable._reader.rfid.ClearEventHandler();
            GlobalVariable._reader.barcode.ClearEventHandler();
            GlobalVariable._reader.notification.ClearEventHandler();

            if (enable)
            {
                // RFID event handler
                GlobalVariable._reader.rfid.OnAsyncCallback += new EventHandler<CSLibrary.Events.OnAsyncCallbackEventArgs>(TagInventoryEvent);
                GlobalVariable._reader.rfid.OnStateChanged += new EventHandler<CSLibrary.Events.OnStateChangedEventArgs>(StateChangedEvent);

                // Key Button event handler
                GlobalVariable._reader.notification.OnKeyEvent += new EventHandler<CSLibrary.Notification.HotKeyEventArgs>(HotKeys_OnKeyEvent);
                GlobalVariable._reader.notification.OnVoltageEvent += new EventHandler<CSLibrary.Notification.VoltageEventArgs>(VoltageEvent);
            }
        }

        /// <summary>
        /// Applies the inventory settings of the page to the reader.
        /// </summary>
        private void InventorySetting()
        {
            var rfid = GlobalVariable._reader.rfid;
            var config = GlobalVariable._config;

            try
            {
                rfid.CancelAllSelectCriteria();
                rfid.Options.TagRanging.flags = CSLibrary.Constants.SelectFlags.ZERO;

                SetConfigPower();
                rfid.SetInventoryDuration(config.RFID_Antenna_Dwell);
                rfid.SetTagDelayTime((uint)config.RFID_CompactInventoryDelayTime); // for CS108 only
                rfid.SetIntraPacketDelayTime((uint)config.RFID_IntraPacketDelayTime); // for CS710S only
                rfid.SetDuplicateEliminationRollingWindow(config.RFID_DuplicateEliminationRollingWindow);
                rfid.SetCurrentLinkProfile(config.RFID_Profile);
                rfid.SetTagGroup(config.RFID_TagGroup);

                if (config.RFID_Algorithm == CSLibrary.Constants.SingulationAlgorithm.DYNAMICQ)
                {
                    config.RFID_DynamicQParms.toggleTarget = config.RFID_ToggleTarget ? 1U : 0;
                    rfid.SetDynamicQParms(config.RFID_DynamicQParms);
                }
                else
                {
                    config.RFID_FixedQParms.toggleTarget = config.RFID_ToggleTarget ? 1U : 0;
                    rfid.SetFixedQParms(config.RFID_FixedQParms);
                }

                // Select Criteria filter
                if (GlobalVariable._PREFILTER_Enable)
                {
                    rfid.Options.TagRanging.flags |= CSLibrary.Constants.SelectFlags.SELECT;
                    rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;

                    if (GlobalVariable._PREFILTER_Bank == 1)
                    {
                        rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
                        rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(GlobalVariable._PREFILTER_MASK_EPC);
                        rfid.Options.TagSelected.epcMaskOffset = GlobalVariable._PREFILTER_MASK_Offset;
                        rfid.Options.TagSelected.epcMaskLength = (uint)(GlobalVariable._PREFILTER_MASK_EPC.Length) * 4;
                    }
                    else
                    {
                        rfid.Options.TagSelected.bank = (CSLibrary.Constants.MemoryBank)GlobalVariable._PREFILTER_Bank;
                        rfid.Options.TagSelected.Mask = CSLibrary.Tools.Hex.ToBytes(GlobalVariable._PREFILTER_MASK_EPC);
                        rfid.Options.TagSelected.MaskOffset = GlobalVariable._PREFILTER_MASK_Offset;
                        rfid.Options.TagSelected.MaskLength = (uint)(GlobalVariable._PREFILTER_MASK_EPC.Length) * 4;
                    }

                    rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PREFILTER);
                }

                rfid.SetRSSIdBmFilter(GlobalVariable._RSSIFILTER_Type, GlobalVariable._RSSIFILTER_Option, GlobalVariable._RSSIFILTER_Threshold_dBm);

                rfid.Options.TagRanging.multibanks = 0;

                if (GlobalVariable._config.RFID_MBI_MultiBank1Enable)
                {
                    rfid.Options.TagRanging.multibanks++;
                    rfid.Options.TagRanging.bank1 = GlobalVariable._config.RFID_MBI_MultiBank1;
                    rfid.Options.TagRanging.offset1 = GlobalVariable._config.RFID_MBI_MultiBank1Offset;
                    rfid.Options.TagRanging.count1 = GlobalVariable._config.RFID_MBI_MultiBank1Count;
                }

                if (GlobalVariable._config.RFID_MBI_MultiBank2Enable)
                {
                    rfid.Options.TagRanging.multibanks++;

                    if (rfid.Options.TagRanging.multibanks == 1)
                    {
                        rfid.Options.TagRanging.bank1 = GlobalVariable._config.RFID_MBI_MultiBank2;
                        rfid.Options.TagRanging.offset1 = GlobalVariable._config.RFID_MBI_MultiBank2Offset;
                        rfid.Options.TagRanging.count1 = GlobalVariable._config.RFID_MBI_MultiBank2Count;
                    }
                    else
                    {
                        rfid.Options.TagRanging.bank2 = GlobalVariable._config.RFID_MBI_MultiBank2;
                        rfid.Options.TagRanging.offset2 = GlobalVariable._config.RFID_MBI_MultiBank2Offset;
                        rfid.Options.TagRanging.count2 = GlobalVariable._config.RFID_MBI_MultiBank2Count;
                    }
                }

                rfid.Options.TagRanging.compactmode = false;
                rfid.Options.TagRanging.focus = GlobalVariable._config.RFID_Focus;
                rfid.Options.TagRanging.fastid = GlobalVariable._config.RFID_FastId;

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PRERANGING);
            }
            catch (Exception ex)
            {
                // Handle inventory setting error
                System.Diagnostics.Debug.WriteLine($"Inventory setting error: {ex.Message}");
            }
        }

        private void SetConfigPower()
        {
            if (GlobalVariable._reader.rfid.GetAntennaPort() == 1)
            {
                if (GlobalVariable._config.RFID_PowerSequencing_NumberofPower == 0)
                {
                    GlobalVariable._reader.rfid.SetPowerSequencing(0);
                    GlobalVariable._reader.rfid.SetPowerLevel(GlobalVariable._config.RFID_Antenna_Power[0]);
                }
                else
                    GlobalVariable._reader.rfid.SetPowerSequencing(GlobalVariable._config.RFID_PowerSequencing_NumberofPower, GlobalVariable._config.RFID_PowerSequencing_Level, GlobalVariable._config.RFID_PowerSequencing_DWell);
            }
            else
            {
                // The power level is applied to the antenna ports of the reader, which
                // follow the model of the reader.
                foreach (ReaderAntennaPort port in ReaderAntenna.GetPorts())
                {
                    GlobalVariable._reader.rfid.SetPowerLevel(GlobalVariable._config.RFID_Antenna_Power[port.Port], port.Port);
                }
            }
        }

        /// <summary>
        /// Sends the EPC of a tag to the wedge forwarder through an UDP socket.
        /// </summary>
        private static void SendData(string message)
        {
            try
            {
                UdpClient client = new UdpClient();
                IPEndPoint ip = new IPEndPoint(IPAddress.Parse(GlobalVariable._WedgeIP), GlobalVariable._WedgePort);

                byte[] bytes = System.Text.Encoding.ASCII.GetBytes(message + System.Environment.NewLine);

                client.Send(bytes, bytes.Length, ip);
                client.Close();
            }
            catch (Exception ex)
            {
                // Handle the send data error
                System.Diagnostics.Debug.WriteLine($"Send data error: {ex.Message}");
            }
        }

        /// <summary>
        /// Called by the reader when a tag was read.
        /// </summary>
        private void TagInventoryEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
        {
            if (e.type != CSLibrary.Constants.CallbackType.TAG_RANGING)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                _tagCountForAlert++;

                if (_tagCountForAlert == 1)
                {
                    _ = SoundPlayer.PlaySound(_audioManager, _newTagFound ? SoundSelect.BEEPHIGH : SoundSelect.BEEP3S);

                    _newTagFound = false;
                }
                else if (_tagCountForAlert >= 5)
                    _tagCountForAlert = 0;

                AddOrUpdateTagData(e.info);

                _tagsCount++;
            });
        }

        /// <summary>
        /// Called when the reader reports a new state.
        /// </summary>
        private void StateChangedEvent(object sender, CSLibrary.Events.OnStateChangedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                switch (e.state)
                {
                    case CSLibrary.Constants.RFState.IDLE:
                        ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.IDLE);

                        _cancelVoltageValue = true;

                        if (GlobalVariable._reader.rfid.GetModelName() == "CS710S")
                        {
                            switch (GlobalVariable._reader.rfid.LastMacErrorCode)
                            {
                                case 0x00:  // normal end
                                    break;

                                default:
                                    _ = _dialogService.ShowAlertAsync("Last error : 0x" + GlobalVariable._reader.rfid.LastMacErrorCode.ToString("X4"), "Mac error", "OK");
                                    break;
                            }
                        }
                        else
                        {
                            switch (GlobalVariable._reader.rfid.LastMacErrorCode)
                            {
                                case 0x00:  // normal end
                                    break;

                                case 0x0309:    // 
                                    _ = _dialogService.ShowAlertAsync("Too near to metal, please move CS108 away from metal and start inventory again.", "Mac error", "OK");
                                    break;

                                default:
                                    _ = _dialogService.ShowAlertAsync("Mac error : 0x" + GlobalVariable._reader.rfid.LastMacErrorCode.ToString("X4"), "Mac error", "OK");
                                    break;
                            }
                        }

                        InventoryStopped();

                        break;
                }
            });
        }

        /// <summary>
        /// Called when the reader reports the voltage of its battery.
        /// </summary>
        private void VoltageEvent(object sender, CSLibrary.Notification.VoltageEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (e.Voltage == 0xffff)
                {
                    LabelVoltage = "Battery ERROR";
                }
                else
                {
                    // to fix CS108 voltage bug
                    if (_cancelVoltageValue)
                    {
                        _cancelVoltageValue = false;
                        return;
                    }

                    switch (GlobalVariable._config.BatteryLevelIndicatorFormat)
                    {
                        case 0:
                            LabelVoltage = "Battery " + ((double)e.Voltage / 1000).ToString("0.000") + "v";
                            break;

                        default:
                            LabelVoltage = "Battery " + ClassBattery.Voltage2Percent((double)e.Voltage / 1000).ToString("0") + "%";
                            break;
                    }
                }

                OnPropertyChanged(nameof(LabelVoltage));
            });
        }

        /// <summary>
        /// Called when the button of the reader is pressed, it starts and stops the inventory.
        /// </summary>
        private void HotKeys_OnKeyEvent(object sender, CSLibrary.Notification.HotKeyEventArgs e)
        {
            if (e.KeyCode == CSLibrary.Notification.Key.BUTTON)
            {
                if (e.KeyDown)
                {
                    if (!_keyDown)
                        StartInventory();

                    _keyDown = true;
                }
                else
                {
                    if (_keyDown)
                        StopInventory();

                    _keyDown = false;
                }
            }
        }

        /// <summary>
        /// Adds the tag of a reader event to the list of the tags, or updates the entry of the tag
        /// that is already in the list, and sends the tag to the wedge forwarder.
        /// </summary>
        private void AddOrUpdateTagData(CSLibrary.Structures.TagCallbackInfo info)
        {
            try
            {
                if (GlobalVariable._WedgeDuplicateFilter == 1 || GlobalVariable._WedgeDuplicateFilter == 2)
                    SendData(info.epc.ToString());

                bool found = false;

                int cnt;

                lock (TagInfoList)
                {
                    for (cnt = 0; cnt < TagInfoList.Count; cnt++)
                    {
                        if (TagInfoList[cnt].EPC == info.epc.ToString())
                        {
                            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 1)
                                if (TagInfoList[cnt].Bank1Data.Length > 0)
                                    if (info.Bank1Data.Length > 0)
                                        if (TagInfoList[cnt].Bank1Data != CSLibrary.Tools.Hex.ToString(info.Bank1Data))
                                            continue;

                            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 2)
                                if (TagInfoList[cnt].Bank2Data.Length > 0)
                                    if (info.Bank2Data.Length > 0)
                                        if (TagInfoList[cnt].Bank2Data != CSLibrary.Tools.Hex.ToString(info.Bank2Data))
                                            continue;

                            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 1 && info.Bank1Data.Length > 0)
                                TagInfoList[cnt].Bank1Data = CSLibrary.Tools.Hex.ToString(info.Bank1Data);

                            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 2 && info.Bank2Data.Length > 0)
                                TagInfoList[cnt].Bank2Data = CSLibrary.Tools.Hex.ToString(info.Bank2Data);

                            TagInfoList[cnt].RSSI = info.rssidBm;

                            found = true;

                            break;
                        }
                    }

                    if (!found)
                    {
                        if (GlobalVariable._WedgeDuplicateFilter == 0)
                            SendData(info.epc.ToString());

                        TagInfoViewModel item = new TagInfoViewModel();

                        item.EPC = info.epc.ToString();
                        item.Bank1Data = CSLibrary.Tools.Hex.ToString(info.Bank1Data);
                        item.Bank2Data = CSLibrary.Tools.Hex.ToString(info.Bank2Data);
                        item.RSSI = info.rssidBm;
                        item.PC = info.pc.ToUshorts()[0];

                        TagInfoList.Insert(0, item);

                        _newTagFound = true;
                    }
                }
            }
            catch (Exception ex)
            {
                // Handle AddOrUpdateTagData error
                System.Diagnostics.Debug.WriteLine($"AddOrUpdateTagData error: {ex.Message}");
            }
        }

        private void ClearClick()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                lock (TagInfoList)
                {
                    TagInfoList.Clear();

                    NumberOfTagsText = TagInfoList.Count.ToString() + " tags";

                    OnPropertyChanged(nameof(NumberOfTagsText));

                    _tagsCount = 0;

                    TagPerSecondText = "0 tags/s";

                    OnPropertyChanged(nameof(TagPerSecondText));
                }
            });
        }

        /// <summary>
        /// Starts the inventory, the tag counter and the timer of the inventory time are started.
        /// </summary>
        private void StartInventory()
        {
            if (_startInventory == false)
                return;

            StartTagCount();

            _startInventory = false;

            StartInventoryButtonText = "Stop Inventory";

            ListViewRowHeight = 40 + (int)(GlobalVariable._reader.rfid.Options.TagRanging.multibanks * 10);

            OnPropertyChanged(nameof(ListViewRowHeight));

            _inventoryStartTime = DateTime.Now;

            if (GlobalVariable._WedgeDuplicateFilter == 2)
                GlobalVariable._reader.rfid.SetDuplicateEliminationRollingWindow((uint)GlobalVariable._WedgeRollingWindows);
            else
                GlobalVariable._reader.rfid.SetDuplicateEliminationRollingWindow(0);

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_EXERANGING);

            ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.INVENTORY);

            _cancelVoltageValue = true;

            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        /// <summary>
        /// Stops the inventory and the tag counter.
        /// </summary>
        private void StopInventory()
        {
            if (_startInventory)
                return;

            _startInventory = true;

            StartInventoryButtonText = "Start Inventory";

            _tagCount = false;

            GlobalVariable._reader.rfid.StopOperation();

            StopTagCount();

            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        /// <summary>
        /// Stops the inventory when the reader reports that it reached its idle state.
        /// </summary>
        private void InventoryStopped()
        {
            _startInventory = true;

            StartInventoryButtonText = "Start Inventory";

            _tagCount = false;

            StopTagCount();

            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        /// <summary>
        /// Starts the timer that counts the tags once per second and refreshes the texts of the
        /// page.
        /// </summary>
        private void StartTagCount()
        {
            _tagCount = true;

            _tagsCount = 0;

            _inventoryStartTime = DateTime.Now;

            if (_tagCountTimer == null)
                _tagCountTimer = new Timer(_ => OnTagCountTick());

            _tagCountTimer?.Change(TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1000));
        }

        /// <summary>
        /// Stops the timer that counts the tags once per second.
        /// </summary>
        private void StopTagCount()
        {
            _tagCount = false;

            _tagCountTimer?.Dispose();

            _tagCountTimer = null;
        }

        /// <summary>
        /// The tick of the timer that counts the tags once per second and refreshes the texts of
        /// the page.
        /// </summary>
        private void OnTagCountTick()
        {
            _inventoryTime = (DateTime.Now - _inventoryStartTime).TotalSeconds;

            OnPropertyChanged(nameof(InventoryTime));

            _tagCountForAlert = 0;

            NumberOfTagsText = TagInfoList.Count.ToString() + " tags";

            OnPropertyChanged(nameof(NumberOfTagsText));

            TagPerSecondText = _tagsCount.ToString() + " tags/s";

            OnPropertyChanged(nameof(TagPerSecondText));

            _tagsCount = 0;

            if (_tagCount)
                _tagCountTimer?.Change(TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1000));
        }

        #endregion
    }
}
