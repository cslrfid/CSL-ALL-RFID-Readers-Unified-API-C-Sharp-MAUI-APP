using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Magnus S3 IC inventory page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelRFMicroS3Inventory
    ///   class.
    /// - The configuration of the tag is read from <see cref="GlobalVariable"/>, it is stored by
    ///   the Magnus S2 or S3 IC configuration page.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is ported
    ///   one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler is
    ///   marshalled to the UI thread before any bound property is changed.
    /// </summary>
    public partial class ViewModelRFMicroS3Inventory : ObservableObject
    {
        /// <summary>The power levels that are shown by the page.</summary>
        private static readonly string[] PowerOptions =
        {
            "Low (16dBm)",
            "Mid (23dBm)",
            "High (30dBm)",
            "Auto ",
            "Follow System Setting",
        };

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

        /// <summary>The power that is used by the reader, it changes when the power is cycled.</summary>
        private int _powerRunning;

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

        /// <summary>The power that the reader uses.</summary>
        [ObservableProperty]
        public partial string CurrentPower { get; set; } = "";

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
        public ObservableCollection<RFMicroTagInfoViewModel> TagInfoList { get; } = new ObservableCollection<RFMicroTagInfoViewModel>();

        public ViewModelRFMicroS3Inventory(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;

            SetPowerString();
        }

        #region Properties

        /// <summary>
        /// The title of the sensor value column, it depends on the unit of the sensor.
        /// </summary>
        public string SensorValueTitle
        {
            get
            {
                // 0 = Average value, 1 = RAW, 2 = Temperature F, 3 = Temperature C, 4 = Dry/Wet
                switch (GlobalVariable._rfMicro_SensorUnit)
                {
                    case 0:
                        return "RAW";

                    case 1:
                        return "RAW";

                    case 2:
                        return "ºF";

                    case 3:
                        return "ºC";

                    case 4:
                        return "D/W";
                }

                return "Value";
            }
        }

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
            // Confirm cancel all filter
            GlobalVariable._reader.rfid.CancelAllSelectCriteria();

            GlobalVariable._reader.rfid.StopOperation();

            ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.IDLE);

            GlobalVariable._reader.barcode.Stop();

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
        /// Shares the tags of the list through the share sheet of the operating system.
        /// </summary>
        [RelayCommand]
        private async Task ShareDataButtonAsync()
        {
            if (TagInfoList.Count == 0)
            {
                await _dialogService.ShowAlertAsync("No tag data to share!", "Share", "OK");

                return;
            }

            var dataBase = "";

            lock (TagInfoList)
            {
                for (int index = 0; index < TagInfoList.Count; index++)
                {
                    dataBase += "\"" + TagInfoList[index].EPC + "\"," +
                                "\"" + TagInfoList[index].NickName + "\"," +
                                "\"" + ((GlobalVariable._rfMicro_SensorType == 0) ? "Sensor code" : "Temperature") + "\"," +
                                TagInfoList[index].SensorAvgValue + "," +
                                "\"";

                    switch (GlobalVariable._rfMicro_SensorUnit)
                    {
                        case 0:
                            dataBase += "RAW";
                            break;

                        case 1:
                            dataBase += "RAW";
                            break;

                        case 2:
                            dataBase += "F";
                            break;

                        case 3:
                            dataBase += "C";
                            break;

                        case 4:
                            dataBase += "%";
                            break;
                    }

                    dataBase += "\"";
                }
            }

            try
            {
                await Share.RequestAsync(dataBase, "Axzon tags list");
            }
            catch (Exception ex)
            {
                await _dialogService.ShowAlertAsync("Fail to share the data !!!!!" + Environment.NewLine + ex.Message, "Share", "OK");
            }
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
        /// Applies the inventory settings of the Magnus S3 IC to the reader.
        /// </summary>
        private void InventorySetting()
        {
            var rfid = GlobalVariable._reader.rfid;
            var config = GlobalVariable._config;

            try
            {
                rfid.SetCountry(config.RFID_Region, (int)config.RFID_FixedChannel);

                rfid.Options.TagRanging.flags = CSLibrary.Constants.SelectFlags.ZERO;

                // Setting 1
                SetPower(GlobalVariable._rfMicro_Power);

                // Setting 3  // MUST SET for RFMicro
                config.RFID_DynamicQParms.toggleTarget = (GlobalVariable._rfMicro_Target == 2) ? 1U : 0U;
                rfid.SetDynamicQParms(config.RFID_DynamicQParms);

                // Setting 4
                config.RFID_FixedQParms.toggleTarget = (GlobalVariable._rfMicro_Target == 2) ? 1U : 0U;
                rfid.SetFixedQParms(config.RFID_FixedQParms);

                // Setting 2
                rfid.SetOperationMode(config.RFID_OperationMode);
                rfid.SetTagGroup(
                    CSLibrary.Constants.Selected.ASSERTED,
                    config.RFID_TagGroup.session,
                    (GlobalVariable._rfMicro_Target != 1) ? CSLibrary.Constants.SessionTarget.A : CSLibrary.Constants.SessionTarget.B);
                rfid.SetCurrentSingulationAlgorithm(config.RFID_Algorithm);

                if (rfid.GetModelName() == "CS710S")
                {
                    if (rfid.GetModelCountry().Equals("CS710S-1"))
                        rfid.SetCurrentLinkProfile(241);
                    else
                        rfid.SetCurrentLinkProfile(244);
                }
                else
                    rfid.SetCurrentLinkProfile(config.RFID_Profile);

                // Select RFMicro S3 filter
                {
                    CSLibrary.Structures.SelectCriterion extraSlecetion = new CSLibrary.Structures.SelectCriterion();

                    // Only S3 Tag
                    extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.ASLINVA_DSLINVB, 0);
                    extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.TID, 0, 28, new byte[] { 0xe2, 0x82, 0x40, 0x30 });
                    rfid.SetSelectCriteria(0, extraSlecetion);

                    // Set OCRSSI Limit
                    extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.NOTHING_DSLINVB, 0);
                    extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.BANK3, 0xd0, 8, new byte[] { (byte)(0x20 | GlobalVariable._rfMicro_minOCRSSI) });
                    rfid.SetSelectCriteria(1, extraSlecetion);

                    extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.NOTHING_DSLINVB, 0);
                    extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.BANK3, 0xd0, 8, new byte[] { (byte)(GlobalVariable._rfMicro_maxOCRSSI) });
                    rfid.SetSelectCriteria(2, extraSlecetion);

                    // Temperature and Sensor code
                    extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.NOTHING_DSLINVB, 0);
                    extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.BANK3, 0xe0, 0, new byte[] { 0x00 });
                    rfid.SetSelectCriteria(3, extraSlecetion);

                    rfid.Options.TagRanging.flags |= CSLibrary.Constants.SelectFlags.SELECT;
                }

                // Multi bank inventory
                rfid.Options.TagRanging.multibanks = 2;
                rfid.Options.TagRanging.bank1 = CSLibrary.Constants.MemoryBank.BANK0;
                rfid.Options.TagRanging.offset1 = 12; // address C
                rfid.Options.TagRanging.count1 = 3;
                rfid.Options.TagRanging.bank2 = CSLibrary.Constants.MemoryBank.USER;
                rfid.Options.TagRanging.offset2 = 8;
                rfid.Options.TagRanging.count2 = 4;
                rfid.Options.TagRanging.compactmode = false;

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_PRERANGING);
            }
            catch (Exception ex)
            {
                // Handle inventory setting error
                System.Diagnostics.Debug.WriteLine($"Inventory setting error: {ex.Message}");
            }
        }

        private void SetPowerString()
        {
            if (GlobalVariable._rfMicro_Power == 3)
                CurrentPower = "Auto " + PowerOptions[_powerRunning];
            else
                CurrentPower = PowerOptions[GlobalVariable._rfMicro_Power];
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
                for (int cnt = (int)GlobalVariable._reader.rfid.GetAntennaPort() - 1; cnt >= 0; cnt--)
                {
                    GlobalVariable._reader.rfid.SetPowerLevel(GlobalVariable._config.RFID_Antenna_Power[cnt], cnt);
                }
            }
        }

        private void SetPower(int index)
        {
            switch (index)
            {
                case 0:
                    GlobalVariable._reader.rfid.SetPowerSequencing(0);
                    GlobalVariable._reader.rfid.SetPowerLevel(160);
                    break;

                case 1:
                    GlobalVariable._reader.rfid.SetPowerSequencing(0);
                    GlobalVariable._reader.rfid.SetPowerLevel(230);
                    break;

                case 2:
                    GlobalVariable._reader.rfid.SetPowerSequencing(0);
                    GlobalVariable._reader.rfid.SetPowerLevel(300);
                    break;

                case 3:
                    SetPower(_powerRunning);
                    break;

                case 4:
                    SetConfigPower();
                    break;
            }
        }

        /// <summary>
        /// Called by the reader when a tag was read.
        /// </summary>
        private void TagInventoryEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
        {
            if (e.type != CSLibrary.Constants.CallbackType.TAG_RANGING)
                return;

            if (e.info.Bank1Data == null || e.info.Bank2Data == null)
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
        /// Adds the tag of a reader event to the list of the tags, or updates the entry of the
        /// tag that is already in the list.
        /// </summary>
        private void AddOrUpdateTagData(CSLibrary.Structures.TagCallbackInfo info)
        {
            if (info.Bank1Data.Length == 0)
                return;

            bool found = false;

            int cnt;

            if (GlobalVariable._rfMicro_Power == 4 && GlobalVariable._config.RFID_PowerSequencing_NumberofPower != 0)
                CurrentPower = (GlobalVariable._config.RFID_PowerSequencing_Level[info.antennaPort] / 10).ToString("0.0") + "dB";

            lock (TagInfoList)
            {
                UInt16 ocRSSI;
                UInt16 sensorCode;
                UInt16 temp;

                sensorCode = (UInt16)(info.Bank1Data[0] & 0x1ff); // address c
                ocRSSI = info.Bank1Data[1];     // address d
                temp = info.Bank1Data[2];       // address e

                for (cnt = 0; cnt < TagInfoList.Count; cnt++)
                {
                    if (TagInfoList[cnt].EPC == info.epc.ToString())
                    {
                        TagInfoList[cnt].OCRSSI = ocRSSI;
                        TagInfoList[cnt].RSSIColor = Colors.Black;

                        if (ocRSSI >= GlobalVariable._rfMicro_minOCRSSI && ocRSSI <= GlobalVariable._rfMicro_maxOCRSSI)
                        {
                            TagInfoList[cnt].GOODOCRSSI = ocRSSI.ToString();

                            // GlobalVariable._rfMicro_SensorType // 0 = Sensor code, 1 = Temp
                            // GlobalVariable._rfMicro_SensorUnit // 0 = code, 1 = f, 2 = c, 3 = %

                            switch (GlobalVariable._rfMicro_SensorType)
                            {
                                case 0:
                                    if (GlobalVariable._rfMicro_TagType == 1 && sensorCode >= 5 && sensorCode <= 490)
                                    {
                                        double SensorAvgValue;

                                        TagInfoList[cnt].SucessCount++;

                                        SensorAvgValue = sensorCode;

                                        switch (GlobalVariable._rfMicro_SensorUnit)
                                        {
                                            case 1: // RAW
                                                TagInfoList[cnt].SensorAvgValue = sensorCode.ToString();
                                                break;

                                            case 4: // Range Allocation
                                                if (sensorCode >= GlobalVariable._rfMicro_WetDryThresholdValue)
                                                    TagInfoList[cnt].SensorAvgValue = "Dry";
                                                else
                                                    TagInfoList[cnt].SensorAvgValue = "Wet";
                                                break;
                                        }

                                        if (TagInfoList[cnt].SucessCount >= 3)
                                            UpdateValueColor(TagInfoList[cnt], SensorAvgValue);
                                    }
                                    break;

                                default:
                                    if (temp >= 1300 && temp <= 3500)
                                    {
                                        double SensorAvgValue;

                                        TagInfoList[cnt].SucessCount++;

                                        UInt64 caldata = (UInt64)(((UInt64)info.Bank2Data[0] << 48) | ((UInt64)info.Bank2Data[1] << 32) | ((UInt64)info.Bank2Data[2] << 16) | ((UInt64)info.Bank2Data[3]));

                                        if (caldata == 0)
                                        {
                                            TagInfoList[cnt].SensorAvgValue = "NoCalData";
                                        }
                                        else
                                        {
                                            switch (GlobalVariable._rfMicro_SensorUnit)
                                            {
                                                case 0: // code
                                                    TagInfoList[cnt]._sensorValueSum += temp;
                                                    SensorAvgValue = Math.Round(TagInfoList[cnt]._sensorValueSum / TagInfoList[cnt].SucessCount, 2);
                                                    TagInfoList[cnt].SensorAvgValue = SensorAvgValue.ToString();
                                                    break;

                                                case 2: // F
                                                    TagInfoList[cnt]._sensorValueSum += GetTempF(temp, caldata);
                                                    SensorAvgValue = Math.Round(TagInfoList[cnt]._sensorValueSum / TagInfoList[cnt].SucessCount, 2);
                                                    TagInfoList[cnt].SensorAvgValue = SensorAvgValue.ToString();
                                                    break;

                                                default: // C
                                                    TagInfoList[cnt]._sensorValueSum += GetTempC(temp, caldata);
                                                    SensorAvgValue = Math.Round(TagInfoList[cnt]._sensorValueSum / TagInfoList[cnt].SucessCount, 2);
                                                    TagInfoList[cnt].SensorAvgValue = SensorAvgValue.ToString();
                                                    break;
                                            }

                                            if (TagInfoList[cnt].SucessCount >= 3)
                                                UpdateValueColor(TagInfoList[cnt], SensorAvgValue);
                                        }
                                    }
                                    break;
                            }

                            if (ocRSSI > 18)
                                TagInfoList[cnt].RSSIColor = Colors.Red;
                        }
                        else
                        {
                            TagInfoList[cnt].RSSIColor = Colors.Red;
                        }

                        found = true;

                        break;
                    }
                }

                if (!found)
                {
                    RFMicroTagInfoViewModel item = new RFMicroTagInfoViewModel();

                    item.EPC = info.epc.ToString();
                    item.NickName = GetNickName(item.EPC);
                    item.DisplayName = item.NickName != "" ? item.NickName : item.EPC;
                    item.OCRSSI = ocRSSI;
                    item.SucessCount = 0;
                    item._sensorValueSum = 0;
                    item.SensorAvgValue = "";
                    item.GOODOCRSSI = "";
                    item.RSSIColor = Colors.Black;
                    item.ValueColor = Colors.Black;

                    if (ocRSSI >= GlobalVariable._rfMicro_minOCRSSI && ocRSSI <= GlobalVariable._rfMicro_maxOCRSSI)
                    {
                        item.GOODOCRSSI = ocRSSI.ToString();

                        switch (GlobalVariable._rfMicro_SensorType)
                        {
                            case 0:
                                if (sensorCode >= 5 && sensorCode <= 490)
                                {
                                    item.SucessCount++;

                                    switch (GlobalVariable._rfMicro_SensorUnit)
                                    {
                                        case 1:
                                            item.SensorAvgValue = sensorCode.ToString();
                                            break;

                                        default:
                                            if (sensorCode >= GlobalVariable._rfMicro_WetDryThresholdValue)
                                                item.SensorAvgValue = "Dry";
                                            else
                                                item.SensorAvgValue = "Wet";
                                            break;
                                    }
                                }
                                break;

                            default:
                                if (temp >= 1300 && temp <= 3500)
                                {
                                    item.SucessCount++;

                                    UInt64 caldata = (UInt64)(((UInt64)info.Bank2Data[0] << 48) | ((UInt64)info.Bank2Data[1] << 32) | ((UInt64)info.Bank2Data[2] << 16) | ((UInt64)info.Bank2Data[3]));

                                    if (caldata == 0)
                                        item.SensorAvgValue = "NoCalData";
                                    else
                                        switch (GlobalVariable._rfMicro_SensorUnit)
                                        {
                                            case 0: // code
                                                item._sensorValueSum = temp;
                                                item.SensorAvgValue = item._sensorValueSum.ToString();
                                                break;

                                            case 2: // F
                                                item._sensorValueSum = GetTempF(temp, caldata);
                                                item.SensorAvgValue = Math.Round(item._sensorValueSum, 2).ToString();
                                                break;

                                            default: // C
                                                item._sensorValueSum = GetTempC(temp, caldata);
                                                item.SensorAvgValue = Math.Round(item._sensorValueSum, 2).ToString();
                                                break;
                                        }
                                }
                                break;
                        }

                        if (ocRSSI > 18)
                            item.RSSIColor = Colors.Red;
                    }
                    else
                    {
                        item.RSSIColor = Colors.Red;
                    }

                    TagInfoList.Insert(0, item);

                    _newTagFound = true;
                }
            }
        }

        /// <summary>
        /// Colors the value of a tag with the color of the threshold when the value passes the
        /// comparison of the threshold.
        /// </summary>
        private static void UpdateValueColor(RFMicroTagInfoViewModel item, double sensorAvgValue)
        {
            switch (GlobalVariable._rfMicro_thresholdComparison)
            {
                case 0: // >
                    if (sensorAvgValue > GlobalVariable._rfMicro_thresholdValue)
                        item.ValueColor = ToColor(GlobalVariable._rfMicro_thresholdColor);
                    else
                        item.ValueColor = Colors.Green;
                    break;

                default: // <
                    if (sensorAvgValue < GlobalVariable._rfMicro_thresholdValue)
                        item.ValueColor = ToColor(GlobalVariable._rfMicro_thresholdColor);
                    else
                        item.ValueColor = Colors.Green;
                    break;
            }
        }

        /// <summary>
        /// Returns the nickname of a tag from the shared list of the nicknames.
        /// </summary>
        private static string GetNickName(string epc)
        {
            for (int index = 0; index < ViewModelRFMicroNickname._TagNicknameList.Count; index++)
                if (ViewModelRFMicroNickname._TagNicknameList[index].EPC == epc)
                    return ViewModelRFMicroNickname._TagNicknameList[index].Nickname;

            return "";
        }

        /// <summary>
        /// Returns the color of a name of a color, the name is stored in the shared configuration
        /// of the feature.
        /// </summary>
        private static Color ToColor(string name)
        {
            switch (name)
            {
                case "Red":
                    return Colors.Red;

                case "Blue":
                    return Colors.Blue;

                case "Green":
                    return Colors.Green;

                default:
                    return Colors.Black;
            }
        }

        private static double GetTempF(UInt16 temp, UInt64 calCode)
        {
            return (GetTemperature(temp, calCode) * 1.8 + 32.0);
        }

        private static double GetTempC(UInt16 temp, UInt64 calCode)
        {
            return GetTemperature(temp, calCode);
        }

        private static double GetTemperature(UInt16 temp, UInt64 calCode)
        {
            int calCode1 = (int)(calCode >> 36) & 0x0fff;
            int calTemp1 = (int)(calCode >> 25) & 0x07ff;
            int calCode2 = (int)(calCode >> 13) & 0x0fff;
            int calTemp2 = (int)(calCode >> 2) & 0x7FF;

            double fTemperature = temp;
            fTemperature = ((double)calTemp2 - (double)calTemp1) * (fTemperature - (double)calCode1);
            fTemperature /= ((double)(calCode2) - (double)calCode1);
            fTemperature += (double)calTemp1;
            fTemperature -= 800;
            fTemperature /= 10;

            return fTemperature;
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

            SetPower(GlobalVariable._rfMicro_Power);

            StartTagCount();

            _startInventory = false;

            StartInventoryButtonText = "Stop Inventory";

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
            _startInventory = true;

            StartInventoryButtonText = "Start Inventory";

            _tagCount = false;

            GlobalVariable._reader.rfid.StopOperation();

            OnPropertyChanged(nameof(StartInventoryButtonText));

            if (_powerRunning >= 2)
                _powerRunning = 0;
            else
                _powerRunning++;

            SetPowerString();

            StopTagCount();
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
