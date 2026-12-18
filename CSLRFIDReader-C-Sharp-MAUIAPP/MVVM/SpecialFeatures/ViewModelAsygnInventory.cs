using System;
using System.Collections.ObjectModel;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using CSLibrary;
using CSLibrary.Structures;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Asygn temperature tag inventory page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelAsygnInventory class.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is
    ///   ported one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler
    ///   is marshalled to the UI thread before any bound property is changed.
    /// </summary>
    public partial class ViewModelAsygnInventory : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        /// <summary>True while the inventory is running.</summary>
        private bool _startInventory = true;

        /// <summary>True while the button of the reader is held down.</summary>
        private bool _keyDown;

        /// <summary>The number of new tags that triggered the alert.</summary>
        private int _tagCountForAlert;

        /// <summary>True when a tag was found while the alert was armed.</summary>
        private bool _newTagFound;

        /// <summary>True when a new tag was found during this search.</summary>
        private bool _newTag;

        /// <summary>True while the tag counter timer is running.</summary>
        private bool _tagCount = false;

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

        /// <summary>The text of the elapsed inventory time.</summary>
        [ObservableProperty]
        public partial string InventoryTime { get; set; } = "0s";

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
        public ObservableCollection<TagInfoWithTempViewModel> TagInfoList { get; } = new ObservableCollection<TagInfoWithTempViewModel>();

        public ViewModelAsygnInventory(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Properties

        /// <summary>
        /// The caption of the filter, it shows when a filter is enabled.
        /// </summary>
        public string FilterIndicator => (GlobalVariable._PREFILTER_Enable || GlobalVariable._POSTFILTER_MASK_Enable || GlobalVariable._RSSIFILTER_Type != CSLibrary.Constants.RSSIFILTERTYPE.DISABLE) ? "Filter On" : "";

        /// <summary>
        /// The bank of the Asygn feature: the user bank is read by the reader.
        /// </summary>
        public string BankText => "USER (Bank 4)";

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

        [RelayCommand]
        private void StartInventoryButton()
        {
            StartInventoryClick();
        }

        [RelayCommand]
        private void ClearButton()
        {
            ClearClick();
        }

        #endregion

        #region Helpers

        private void ClearClick()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                lock (TagInfoList)
                {
                    TagInfoList.Clear();
                    NumberOfTagsText = TagInfoList.Count.ToString() + " tags";
                    OnPropertyChanged(nameof(NumberOfTagsText));

                    TagPerSecondText = "0 tags/s";
                    OnPropertyChanged(nameof(TagPerSecondText));
                }
            });
        }

        private void SetEvent(bool enable)
        {
            // Cancel RFID event handler
            GlobalVariable._reader.rfid.ClearEventHandler();

            // Cancel Barcode event handler
            GlobalVariable._reader.barcode.ClearEventHandler();

            // Key Button event handler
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

        void SetConfigPower()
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

        void InventorySetting()
        {
            GlobalVariable._reader.rfid.CancelAllSelectCriteria();
            GlobalVariable._reader.rfid.Options.TagRanging.flags = CSLibrary.Constants.SelectFlags.ZERO;

            SetConfigPower();
            GlobalVariable._reader.rfid.SetInventoryDuration(GlobalVariable._config.RFID_Antenna_Dwell);
            GlobalVariable._reader.rfid.SetTagDelayTime((uint)GlobalVariable._config.RFID_CompactInventoryDelayTime); // for CS108 only
            GlobalVariable._reader.rfid.SetIntraPacketDelayTime((uint)GlobalVariable._config.RFID_IntraPacketDelayTime); // for CS710S only
            GlobalVariable._reader.rfid.SetDuplicateEliminationRollingWindow(GlobalVariable._config.RFID_DuplicateEliminationRollingWindow);
            GlobalVariable._reader.rfid.SetCurrentLinkProfile(GlobalVariable._config.RFID_Profile);
            GlobalVariable._reader.rfid.SetOperationMode(GlobalVariable._config.RFID_OperationMode);
            GlobalVariable._reader.rfid.SetTagGroup(GlobalVariable._config.RFID_TagGroup);

            if (GlobalVariable._config.RFID_Algorithm == CSLibrary.Constants.SingulationAlgorithm.DYNAMICQ)
            {
                GlobalVariable._config.RFID_DynamicQParms.toggleTarget = GlobalVariable._config.RFID_ToggleTarget ? 1U : 0;
                GlobalVariable._reader.rfid.SetDynamicQParms(GlobalVariable._config.RFID_DynamicQParms);
            }
            else
            {
                GlobalVariable._config.RFID_FixedQParms.toggleTarget = GlobalVariable._config.RFID_ToggleTarget ? 1U : 0;
                GlobalVariable._reader.rfid.SetFixedQParms(GlobalVariable._config.RFID_FixedQParms);
            }

            // Select Criteria filter
            {
                GlobalVariable._reader.rfid.Options.TagRanging.flags |= CSLibrary.Constants.SelectFlags.SELECT;
                GlobalVariable._reader.rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
                GlobalVariable._reader.rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.TID;
                GlobalVariable._reader.rfid.Options.TagSelected.Mask = new byte[] { 0xE2, 0x83, 0xa1 };
                GlobalVariable._reader.rfid.Options.TagSelected.MaskOffset = 0;
                GlobalVariable._reader.rfid.Options.TagSelected.MaskLength = 24;
                GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PREFILTER);
            }

            GlobalVariable._reader.rfid.SetRSSIdBmFilter(GlobalVariable._RSSIFILTER_Type, GlobalVariable._RSSIFILTER_Option, GlobalVariable._RSSIFILTER_Threshold_dBm);

            GlobalVariable._reader.rfid.Options.TagRanging.multibanks = 1;
            GlobalVariable._reader.rfid.Options.TagRanging.bank1 = CSLibrary.Constants.MemoryBank.USER;
            GlobalVariable._reader.rfid.Options.TagRanging.offset1 = 0;
            GlobalVariable._reader.rfid.Options.TagRanging.count1 = 7;

            GlobalVariable._reader.rfid.Options.TagRanging.compactmode = false;
            GlobalVariable._reader.rfid.Options.TagRanging.focus = GlobalVariable._config.RFID_Focus;
            GlobalVariable._reader.rfid.Options.TagRanging.fastid = GlobalVariable._config.RFID_FastId;
            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PRERANGING);
        }

        void StartInventory()
        {
            if (_startInventory == false)
                return;

            StartTagCount();

            _startInventory = false;
            StartInventoryButtonText = "Stop Inventory";

            ListViewRowHeight = 40 + (int)(GlobalVariable._reader.rfid.Options.TagRanging.multibanks * 10);

            _inventoryStartTime = DateTime.Now;
            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_EXERANGING);
            ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.INVENTORY);
            _cancelVoltageValue = true;

            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        void StopInventory()
        {
            if (_startInventory)
                return;

            _startInventory = true;
            StartInventoryButtonText = "Start Inventory";

            _tagCount = false;
            GlobalVariable._reader.rfid.StopOperation();
            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        void StartInventoryClick()
        {
            if (_startInventory)
            {
                StartInventory();
            }
            else
            {
                StopInventory();
            }
        }

        void StartTagCount()
        {
            _tagCount = true;
            _tagCountForAlert = 0;

            _inventoryStartTime = DateTime.Now;
            _tagCountTimer?.Change(TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1000));
        }

        void StopTagCount()
        {
            _tagCount = false;
            _tagCountTimer?.Dispose();
            _tagCountTimer = null;
        }

        public float decodeAsygnTemperature(int iUser5, int iUser6, int iUser1)
        {
            switch (iUser1 & 0xC000)
            {
                case 0xc000:
                    iUser1 &= 0x1FFF; iUser1 /= 8;
                    break;

                case 0x8000:
                    iUser1 &= 0xFFF; iUser1 /= 4;
                    break;

                case 0x4000:
                    iUser1 &= 0x7FF; iUser1 /= 2;
                    break;

                default:
                    iUser1 &= 0x3FF;
                    break;
            }

            float temperature = -1;

            if (iUser5 == 3000)
            {
                float calibOffset = (float)3860.27 - (float)iUser6;
                float acqTempCorrected = (float)iUser1 + calibOffset / 8;
                temperature = (float)0.3378 * acqTempCorrected - (float)133;
            }
            else if (iUser5 == 1835)
            {
                float expAcqTemp = (float)398.54 - (float)iUser5 / (float)100;
                expAcqTemp /= (float)0.669162;
                float calibOffset = ((float)8 * expAcqTemp) - (float)iUser6;
                float acqTempCorrected = (float)iUser1 + calibOffset;
                acqTempCorrected /= 8;
                temperature = (float)-0.669162 * acqTempCorrected;
                temperature += (float)398.54;
            }

            return (float)System.Math.Round((double)temperature, 2);
        }

        void TagInventoryEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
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
                    // The new tag alert sound is played by the audio manager of the application.
                }
                else if (_tagCountForAlert >= 5)
                    _tagCountForAlert = 0;

                AddOrUpdateTagData(e.info);
                TagPerSecondText = TagInfoList.Count.ToString() + " tags/s";
                OnPropertyChanged(nameof(TagPerSecondText));
            });
        }

        void StateChangedEvent(object sender, CSLibrary.Events.OnStateChangedEventArgs e)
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

        private void AddOrUpdateTagData(CSLibrary.Structures.TagCallbackInfo info)
        {
            if (info.Bank1Data.Length != 7)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                bool found = false;

                int cnt;

                lock (TagInfoList)
                {
                    for (cnt = 0; cnt < TagInfoList.Count; cnt++)
                    {
                        if (TagInfoList[cnt].EPC == info.epc.ToString())
                        {
                            TagInfoList[cnt].RSSI = info.rssidBm;
                            TagInfoList[cnt].Temp = decodeAsygnTemperature(info.Bank1Data[5], info.Bank1Data[6], info.Bank1Data[1]);
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        TagInfoWithTempViewModel item = new TagInfoWithTempViewModel();

                        item.EPC = info.epc.ToString();
                        item.RSSI = info.rssidBm;
                        item.Temp = decodeAsygnTemperature(info.Bank1Data[5], info.Bank1Data[6], info.Bank1Data[1]);
                        item.PC = info.pc.ToUshorts()[0];

                        TagInfoList.Insert(0, item);

                        _newTagFound = true;
                        _newTag = true;
                    }
                }
            });
        }

        void VoltageEvent(object sender, CSLibrary.Notification.VoltageEventArgs e)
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

        void HotKeys_OnKeyEvent(object sender, CSLibrary.Notification.HotKeyEventArgs e)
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

        void InventoryStopped()
        {
            _startInventory = true;
            StartInventoryButtonText = "Start Inventory";
            _tagCount = false;
            OnPropertyChanged(nameof(StartInventoryButtonText));
        }

        #endregion
    }

    /// <summary>
    /// The tag that is shown in the list of the Asygn page, with the temperature that was
    /// decoded by the reader.
    /// </summary>
    public class TagInfoWithTempViewModel : ObservableObject
    {
        private string _epc;
        public string EPC { get => _epc; set => SetProperty(ref _epc, value); }

        private string _epcOrg;
        public string EPC_ORG { get => _epcOrg; set => SetProperty(ref _epcOrg, value); }

        private float _rssi;
        public float RSSI
        {
            get
            {
                if (displayFormat == 1)
                    return _rssi;

                if (GlobalVariable._config.RFID_DBm)
                    return (float)Math.Round(_rssi);

                return (float)(CSLibrary.Tools.dBConverion.dBm2dBuV(_rssi, 0));
            }
            set { SetProperty(ref _rssi, value); }
        }

        private float _temp;
        public float Temp { get => _temp; set => SetProperty(ref _temp, value); }

        private ushort _pc;
        public ushort PC { get => _pc; set => SetProperty(ref _pc, value); }

        // Additional for Backend Server
        public DateTime timeOfRead;
        public string locationOfRead;
        public string eCompass;
        public int displayFormat = 0;

        public TagInfoWithTempViewModel()
        {
        }
    }
}
