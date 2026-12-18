using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Impinj Special Features inventory page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelImpinjSpecialFeaturesInventory class.
    /// - The page reads the Impinj tags, it can read the tags that are protected with a PIN and it
    ///   opens the authenticate page and the protected mode page.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is ported
    ///   one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler is
    ///   marshalled to the UI thread before any bound property is changed.
    /// </summary>
    public partial class ViewModelImpinjSpecialFeaturesInventory : ObservableObject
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

        /// <summary>True when the tags that are protected with a PIN are read.</summary>
        [ObservableProperty]
        public partial bool SwitchUsePinIsToggled { get; set; }

        /// <summary>The PIN of the protected tags.</summary>
        [ObservableProperty]
        public partial string EntrySelectedPWD { get; set; } = "00000000";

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

        public ViewModelImpinjSpecialFeaturesInventory(IMauiDialogService dialogService, IAudioManager audioManager)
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
            InventorySetting();

            SetEvent(true);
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

        /// <summary>
        /// Opens the authenticate page of the feature.
        /// </summary>
        [RelayCommand]
        private async Task AuthenticateButton()
        {
            await PushPageAsync(() => new PageImpinjSpecialFeaturesConfig());
        }

        /// <summary>
        /// Opens the protected mode page of the feature.
        /// </summary>
        [RelayCommand]
        private async Task ProtectedModeButton()
        {
            await PushPageAsync(() => new PageImpinjSpecialFeaturesProtectedMode());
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

                // Barcode event handler
                GlobalVariable._reader.barcode.OnCapturedNotify += new EventHandler<CSLibrary.Barcode.BarcodeEventArgs>(Linkage_CaptureCompleted);

                // Key Button event handler
                GlobalVariable._reader.notification.OnKeyEvent += new EventHandler<CSLibrary.Notification.HotKeyEventArgs>(HotKeys_OnKeyEvent);
                GlobalVariable._reader.notification.OnVoltageEvent += new EventHandler<CSLibrary.Notification.VoltageEventArgs>(VoltageEvent);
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
                for (int cnt = 0; cnt < GlobalVariable._reader.rfid.GetAntennaPort(); cnt++)
                {
                    GlobalVariable._reader.rfid.SetPowerLevel(GlobalVariable._config.RFID_Antenna_Power[cnt], cnt);
                }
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
                rfid.SetCountry(config.RFID_Region, (int)config.RFID_FixedChannel);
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
                rfid.Options.TagRanging.flags |= CSLibrary.Constants.SelectFlags.SELECT;
                rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
                rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.TID;
                rfid.Options.TagSelected.Mask = CSLibrary.Tools.Hex.ToBytes("E2C0118");
                rfid.Options.TagSelected.MaskOffset = 0;
                rfid.Options.TagSelected.MaskLength = 25;
                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PREFILTER);

                rfid.SetRSSIdBmFilter(GlobalVariable._RSSIFILTER_Type, GlobalVariable._RSSIFILTER_Option, GlobalVariable._RSSIFILTER_Threshold_dBm);

                rfid.Options.TagRanging.multibanks = 1;
                rfid.Options.TagRanging.bank1 = CSLibrary.Constants.MemoryBank.TID;
                rfid.Options.TagRanging.offset1 = 0;
                rfid.Options.TagRanging.count1 = 6;

                rfid.Options.TagRanging.compactmode = false;
                rfid.Options.TagRanging.focus = config.RFID_Focus;
                rfid.Options.TagRanging.fastid = config.RFID_FastId;

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PRERANGING);
            }
            catch (Exception ex)
            {
                // Handle inventory setting error
                System.Diagnostics.Debug.WriteLine($"Inventory setting error: {ex.Message}");
            }
        }

        /// <summary>
        /// Selects the tags that are protected with the given PIN.
        /// </summary>
        private void SelectProtectTag(uint password)
        {
            byte[] protectedModePIN = new byte[4];

            protectedModePIN[3] = (byte)(password);
            protectedModePIN[2] = (byte)(password >> 8);
            protectedModePIN[1] = (byte)(password >> 16);
            protectedModePIN[0] = (byte)(password >> 24);

            GlobalVariable._reader.rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
            GlobalVariable._reader.rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.BANK3;
            GlobalVariable._reader.rfid.Options.TagSelected.Mask = protectedModePIN;
            GlobalVariable._reader.rfid.Options.TagSelected.MaskOffset = 0;
            GlobalVariable._reader.rfid.Options.TagSelected.MaskLength = 32;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PREFILTER);
        }

        /// <summary>
        /// Called by the reader when a tag was read.
        /// </summary>
        private void TagInventoryEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
        {
            if (e.type != CSLibrary.Constants.CallbackType.TAG_RANGING)
                return;

            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 1)
            {
                if (e.info.Bank1Data.Length != GlobalVariable._reader.rfid.Options.TagRanging.count1)
                    return;
            }

            if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 2)
            {
                if (e.info.Bank2Data.Length != GlobalVariable._reader.rfid.Options.TagRanging.count2)
                    return;
            }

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
        /// Called when the barcode scanner reads a barcode, the feature uses the barcode to
        /// identify a tag.
        /// </summary>
        private void Linkage_CaptureCompleted(object sender, CSLibrary.Barcode.BarcodeEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                switch (e.MessageType)
                {
                    case CSLibrary.Barcode.Constants.MessageType.DEC_MSG:
                        AddOrUpdateBarcodeData((CSLibrary.Barcode.Structures.DecodeMessage)e.Message);
                        break;

                    case CSLibrary.Barcode.Constants.MessageType.ERR_MSG:
                        break;
                }
            });
        }

        /// <summary>
        /// Adds the barcode to the list of the barcodes, or counts it when it is already in the
        /// list.
        /// </summary>
        private void AddOrUpdateBarcodeData(CSLibrary.Barcode.Structures.DecodeMessage decodeInfo)
        {
            if (decodeInfo == null)
                return;

            int cnt = 0;
            bool found = false;

            for (; cnt < BarcodeData.Count; cnt++)
            {
                if (BarcodeData[cnt].Code == decodeInfo.pchMessage)
                {
                    BarcodeData[cnt].Count++;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                BarcodeRecord item = new BarcodeRecord();

                item.Code = decodeInfo.pchMessage;
                item.Count = 1;

                BarcodeData.Add(item);
            }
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
        /// that is already in the list.
        /// </summary>
        private void AddOrUpdateTagData(CSLibrary.Structures.TagCallbackInfo info)
        {
            bool found = false;

            int cnt;

            lock (TagInfoList)
            {
                for (cnt = 0; cnt < TagInfoList.Count; cnt++)
                {
                    if (TagInfoList[cnt].EPC == info.epc.ToString())
                    {
                        if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks >= 1 && TagInfoList[cnt].Bank1Data != CSLibrary.Tools.Hex.ToString(info.Bank1Data))
                            continue;

                        if (GlobalVariable._reader.rfid.Options.TagRanging.multibanks == 2 && TagInfoList[cnt].Bank2Data != CSLibrary.Tools.Hex.ToString(info.Bank2Data))
                            continue;

                        TagInfoList[cnt].Bank1Data = CSLibrary.Tools.Hex.ToString(info.Bank1Data);
                        TagInfoList[cnt].Bank2Data = CSLibrary.Tools.Hex.ToString(info.Bank2Data);
                        TagInfoList[cnt].RSSI = info.rssidBm;

                        found = true;

                        break;
                    }
                }

                if (!found)
                {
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

            if (SwitchUsePinIsToggled)
            {
                // Inventory invisible tag with PIN
                if (!uint.TryParse(EntrySelectedPWD, System.Globalization.NumberStyles.HexNumber, null, out var password))
                {
                    _ = _dialogService.ShowAlertAsync("The PIN is not valid!!!", "", "OK");

                    return;
                }

                if (password == 0)
                {
                    _ = _dialogService.ShowAlertAsync("Password can not all zero!!!", "", "OK");

                    return;
                }

                SelectProtectTag(password);
            }
            else
            {
                GlobalVariable._reader.rfid.Options.TagRanging.flags |= CSLibrary.Constants.SelectFlags.SELECT;
                GlobalVariable._reader.rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
                GlobalVariable._reader.rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.TID;
                GlobalVariable._reader.rfid.Options.TagSelected.Mask = CSLibrary.Tools.Hex.ToBytes("E2C0118");
                GlobalVariable._reader.rfid.Options.TagSelected.MaskOffset = 0;
                GlobalVariable._reader.rfid.Options.TagSelected.MaskLength = 24;

                GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PREFILTER);
            }

            StartTagCount();

            _startInventory = false;

            StartInventoryButtonText = "Stop Inventory";

            ListViewRowHeight = 40 + (int)(GlobalVariable._reader.rfid.Options.TagRanging.multibanks * 10);

            OnPropertyChanged(nameof(ListViewRowHeight));

            _inventoryStartTime = DateTime.Now;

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

        /// <summary>
        /// Pushes a page on the navigation stack of the application.
        /// </summary>
        private async Task PushPageAsync(Func<Page> pageFactory)
        {
            try
            {
                await AppNavigation.PushAsync(pageFactory());
            }
            catch (Exception ex)
            {
                // Handle navigation error
                System.Diagnostics.Debug.WriteLine($"Navigation error: {ex.Message}");
            }
        }

        #endregion

        #region Barcode scan

        /// <summary>
        /// The barcodes that the scanner of the reader read, the feature uses them to identify a
        /// tag.
        /// </summary>
        public ObservableCollection<BarcodeRecord> BarcodeData { get; } = new ObservableCollection<BarcodeRecord>();

        #endregion
    }

    /// <summary>
    /// A barcode that the scanner of the reader read and how often it was read.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross BARCODERECORD class of the
    ///   Impinj Special Features page.
    /// </summary>
    public class BarcodeRecord : ObservableObject
    {
        private string _code;
        public string Code { get => _code; set => SetProperty(ref _code, value); }

        private uint _count;
        public uint Count { get => _count; set => SetProperty(ref _count, value); }
    }
}
