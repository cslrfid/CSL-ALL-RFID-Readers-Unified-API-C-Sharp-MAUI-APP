using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using static CSLibrary.RFIDDEVICE;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the main menu.
    ///
    /// Notes:
    /// - The property names are kept identical to the legacy Xamarin.Forms/MvvmCross page so
    ///   that the XAML bindings of <see cref="PageMainMenu"/> stay untouched.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelMainMenu : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        public ViewModelMainMenu(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();

            // Initialize app version
            UpdateAppVersion();

            // Request permissions on Android
            GetPermission();
        }

        #region Properties

        [ObservableProperty]
        public partial string connectedButton { get; set; } = "Press to Scan/Connect Reader";

        [ObservableProperty]
        public partial string labelVoltage { get; set; } = "";

        [ObservableProperty]
        public partial string connectedButtonTextColor { get; set; } = "Red";

        [ObservableProperty]
        public partial string labelAppVersion { get; set; } = "Version MAUI";

        /// <summary>
        /// The color of the battery label: red when the battery level is low, black otherwise.
        /// </summary>
        public string labelVoltageTextColor => GlobalVariable._batteryLow ? "Red" : "Black";

        #endregion

        #region Lifecycle

        public void OnAppearing()
        {
            GlobalVariable._reader.rfid.StopOperation();
            GlobalVariable._reader.barcode.Stop();

            GlobalVariable._inventoryEntryPoint = 0;

            SetEvent(true);

            CheckConnection();

            if (GlobalVariable._reader.rfid.GetModel() != MODEL.UNKNOWN)
                GlobalVariable._reader.rfid.CancelAllSelectCriteria();

            GlobalVariable._reader.rfid.Options.TagRanging.focus = false;
            GlobalVariable._reader.rfid.Options.TagRanging.fastid = false;
        }

        public void OnDisappearing()
        {
            SetEvent(false);
        }

        #endregion

        #region Event handling

        void SetEvent(bool onoff)
        {
            GlobalVariable._reader.CancelEventOnReaderStateChanged();
            GlobalVariable._reader.notification.ClearEventHandler(); // Key Button event handler
            GlobalVariable._reader.rfid.ClearEventHandler(); // Cancel RFID event handler
            GlobalVariable._reader.barcode.ClearEventHandler(); // Cancel Barcode event handler

            if (onoff)
            {
                GlobalVariable._reader.OnReaderStateChanged += new EventHandler<CSLibrary.Events.OnReaderStateChangedEventArgs>(ReaderStateCChangedEvent);
                GlobalVariable._reader.notification.OnVoltageEvent += new EventHandler<CSLibrary.Notification.VoltageEventArgs>(VoltageEvent);
                GlobalVariable._reader.notification.OnKeyEvent += new EventHandler<CSLibrary.Notification.HotKeyEventArgs>(HotKeys_OnKeyEvent);
                GlobalVariable._reader.rfid.OnStateChanged += new EventHandler<CSLibrary.Events.OnStateChangedEventArgs>(StateChangedEvent);
            }
        }

        void ReaderStateCChangedEvent(object sender, CSLibrary.Events.OnReaderStateChangedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                switch (e.type)
                {
                    case CSLibrary.Constants.ReaderCallbackType.COMMUNICATION_ERROR:
                        {
                            _ = _dialogService.ShowAlertAsync("Reader communication error, Please reset reader", "Communication Error", "OK");
                        }
                        break;

                    case CSLibrary.Constants.ReaderCallbackType.CONNECTION_LOST:
                        break;

                    default:
                        break;
                }

                CheckConnection();
            });
        }

        void VoltageEvent(object sender, CSLibrary.Notification.VoltageEventArgs e)
        {
            var config = GlobalVariable._config;

            if (config == null) // reader not connected
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (e.Voltage == 0xffff)
                {
                    labelVoltage = "Battery ERROR";
                    return;
                }

                double voltage = (double)e.Voltage / 1000;

                {
                    var batlow = ClassBattery.BatteryLow(voltage);

                    if (GlobalVariable._batteryLow && batlow == ClassBattery.BATTERYLEVELSTATUS.NORMAL)
                    {
                        GlobalVariable._batteryLow = false;
                        OnPropertyChanged(nameof(labelVoltageTextColor));
                    }
                    else if (!GlobalVariable._batteryLow && batlow != ClassBattery.BATTERYLEVELSTATUS.NORMAL)
                    {
                        GlobalVariable._batteryLow = true;

                        if (batlow == ClassBattery.BATTERYLEVELSTATUS.LOW)
                        {
                            _ = _dialogService.ShowAlertAsync("20% Battery Life Left, Please Recharge RFID Reader or Replace Freshly Charged Battery", "Battery Warning", "OK");
                        }

                        OnPropertyChanged(nameof(labelVoltageTextColor));
                    }
                }

                switch (config.BatteryLevelIndicatorFormat)
                {
                    case 0:
                        labelVoltage = "Battery " + voltage.ToString("0.000") + "v";
                        break;

                    default:
                        labelVoltage = "Battery " + ClassBattery.Voltage2Percent(voltage).ToString("0") + "%" + " " + voltage.ToString("0.000") + "v";
                        break;
                }
            });
        }

        void HotKeys_OnKeyEvent(object sender, CSLibrary.Notification.HotKeyEventArgs e)
        {
            /*            if (GlobalVariable._config == null) // reader not connected
                return;

            if (e.KeyCode == CSLibrary.Notification.Key.BUTTON)
            {
                if (e.KeyDown)
                {
                    _keyPressStartTime = DateTime.Now;
                }
                else
                {
                    double duration = (DateTime.Now - _keyPressStartTime).TotalMilliseconds;

                    for (int cnt = 0; cnt < GlobalVariable._config.RFID_Shortcut.Length; cnt++)
                    {
                        if (duration >= GlobalVariable._config.RFID_Shortcut[cnt].DurationMin && duration <= GlobalVariable._config.RFID_Shortcut[cnt].DurationMax)
                        {
                            switch (GlobalVariable._config.RFID_Shortcut[cnt].Function)
                            {
                                case CONFIG.MAINMENUSHORTCUT.FUNCTION.INVENTORY:
                                    GlobalVariable._inventoryEntryPoint = 0;
                                    InventoryButtonAsync();
                                    break;

                                case CONFIG.MAINMENUSHORTCUT.FUNCTION.BARCODE:
                                    GlobalVariable._inventoryEntryPoint = 1;
                                    InventoryButtonAsync();
                                    break;
                            }

                            break;
                        }
                    }
                }
            }
            */
        }

        void StateChangedEvent(object sender, CSLibrary.Events.OnStateChangedEventArgs e)
        {
            if (e.state == CSLibrary.Constants.RFState.INITIALIZATION_COMPLETE)
            {
                //bool LoadSuccess = GlobalVariable._config.Load(GlobalVariable._deviceinfo.Id.ToString(), GlobalVariable._reader.rfid.GetModel());
                //bool LoadSuccess = GlobalVariable._config.Load(GlobalVariable._deviceinfo.Id.ToString());

                GlobalVariable._config = new CONFIG(GlobalVariable._reader.rfid.GetModel());
                GlobalVariable._config.readerID = GlobalVariable._readerID;
                GlobalVariable._config.Load(GlobalVariable._readerID);

                {
                    if (GlobalVariable._reader.rfid.GetModel() == MODEL.CS710S)
                    {
                        if (new Version(GlobalVariable._reader.rfid.GetFirmwareVersionString()) < new Version("2.1.2"))
                        {
                            if (GlobalVariable._config.RFID_Profile == 343)
                                GlobalVariable._config.RFID_Profile = 244;
                        }

                        if (new Version(GlobalVariable._reader.rfid.GetFirmwareVersionString()) >= new Version("2.1.2"))
                        {
                            if (GlobalVariable._reader.rfid.GetModelCountry().Equals("CS710S-1"))
                            {
                                if (GlobalVariable._config.RFID_Profile == 343)
                                    GlobalVariable._config.RFID_Profile = 342;
                                else if (GlobalVariable._config.RFID_Profile == 244)
                                    GlobalVariable._config.RFID_Profile = 241;
                            }
                        }
                    }
                }

                // System Setting
                //                Xamarin.Essentials.DeviceDisplay.KeepScreenOn = GlobalVariable._config._keepScreenOn;
                GlobalVariable._batteryLow = false;
                // This handler is called from the reader callback thread, so the bound
                // property has to be refreshed on the UI thread: WinUI 3 rejects a
                // binding update from another thread with 0x8001010E, and the exception
                // is swallowed by the packet processor, which would abort the rest of
                // the initialization (antenna, power, battery polling, power boost).
                MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(labelVoltageTextColor)));

                // Set Country and Region information
                if (GlobalVariable._config.RFID_Region == "" || GlobalVariable._config.readerModel != GlobalVariable._reader.rfid.GetModel())
                {
                    GlobalVariable._config.readerModel = GlobalVariable._reader.rfid.GetModel();
                    GlobalVariable._config.RFID_Region = GlobalVariable._reader.rfid.GetCurrentCountry();

                    if (GlobalVariable._reader.rfid.IsFixedChannel())
                    {
                        GlobalVariable._config.RFID_FrequenceSwitch = 1;
                        GlobalVariable._config.RFID_FixedChannel = GlobalVariable._reader.rfid.GetCurrentFrequencyChannel();
                    }
                    else
                    {
                        GlobalVariable._config.RFID_FrequenceSwitch = 0; // Hopping
                    }
                }

                int portNum = GlobalVariable._reader.rfid.GetAntennaPort();
                for (uint cnt = 0; cnt < portNum; cnt++)
                {
                    GlobalVariable._reader.rfid.SetAntennaPortState(cnt, GlobalVariable._config.RFID_AntennaEnable[cnt] ? CSLibrary.Constants.AntennaPortState.ENABLED : CSLibrary.Constants.AntennaPortState.DISABLED);
                    GlobalVariable._reader.rfid.SetPowerLevel(GlobalVariable._config.RFID_Antenna_Power[cnt], (int)cnt);
                    GlobalVariable._reader.rfid.SetInventoryDuration(GlobalVariable._config.RFID_Antenna_Dwell[cnt], cnt);
                }

                if ((GlobalVariable._reader.bluetoothIC.GetFirmwareVersion() & 0x0F0000) != 0x030000) // ignore CS463
                    /*
                if (GlobalVariable._reader.rfid.GetFirmwareVersion() < 0x0002061D || GlobalVariable._reader.siliconlabIC.GetFirmwareVersion() < 0x00010010 || GlobalVariable._reader.bluetoothIC.GetFirmwareVersion() < 0x00010011)
                {
                    _userDialogs.AlertAsync("Firmware too old" + Environment.NewLine +
                                            "Please upgrade firmware to at least :" + Environment.NewLine +
                                            "RFID Processor firmware: V2.6.44" + Environment.NewLine +
                                            "SiliconLab Firmware: V1.0.16" + Environment.NewLine +
                                            "Bluetooth Firmware: V1.0.17");
                }
                    */
                    ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.IDLE);
                GlobalVariable._reader.battery.SetPollingTime(GlobalVariable._config.RFID_BatteryPollingTime);
                GlobalVariable._reader.rfid.SetPowerBoost(GlobalVariable._config.RFID_PowerBoost);
            }
        }

        #endregion

        #region Command Implementations

        [RelayCommand]
        private async Task ReadWriteButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageReadWrite());
        }

        [RelayCommand]
        private async Task InventoryButtonAsync()
        {
            if (!await RequireIdleReaderAsync())
                return;

            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageInventoryTabs());
        }

        [RelayCommand]
        private async Task RegisterTagButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageRegisterTag());
        }

        [RelayCommand]
        private async Task SpecialFuncButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageSpecialFunctionsMenu());
        }

        [RelayCommand]
        private async Task GeigerButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageGeiger());
        }

        [RelayCommand]
        private async Task SettingButtonAsync()
        {
            if (!await RequireIdleReaderAsync())
                return;

            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageSetting());
        }

        [RelayCommand]
        private async Task SecurityButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageSecurityKill());
        }

        [RelayCommand]
        private async Task FilterButtonAsync()
        {
            if (!await RequireReaderAsync())
                return;

            await PushPageAsync(() => new PageFilter());
        }

        [RelayCommand]
        private async Task ConnectButtonAsync()
        {
            if (!await RequireIdleReaderAsync())
                return;

            // for Geiger and Read/Write
            GlobalVariable._SELECT_EPC = "";
            GlobalVariable._SELECT_PC = 3000;

            // for PreFilter
            GlobalVariable._PREFILTER_MASK_EPC = "";
            GlobalVariable._PREFILTER_MASK_Offset = 0;
            GlobalVariable._PREFILTER_MASK_Truncate = 0;
            GlobalVariable._PREFILTER_Enable = false;

            // for Post Filter
            GlobalVariable._POSTFILTER_MASK_EPC = "";
            GlobalVariable._POSTFILTER_MASK_Offset = 0;
            GlobalVariable._POSTFILTER_MASK_MatchNot = false;
            GlobalVariable._POSTFILTER_MASK_Enable = false;

            labelVoltage = "";

            await PushPageAsync(() => new PageDeviceList());

            CheckConnection();
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// True when a reader is connected.
        /// </summary>
        private static bool IsReaderConnected()
        {
            return GlobalVariable._reader.Status != CSLibrary.HighLevelInterface.READERSTATE.DISCONNECT;
        }

        /// <summary>
        /// Shows the "reader not connected" message and returns false when no reader is connected.
        /// </summary>
        private async Task<bool> RequireReaderAsync()
        {
            if (IsReaderConnected())
                return true;

            await _dialogService.ShowToastAsync("Reader NOT connected\n\nPlease connect to reader first!!!", ToastLevel.Warning, 2500);

            return false;
        }

        /// <summary>
        /// Shows the "reader is busy" message and returns false when the reader is still
        /// processing a previous command.
        /// </summary>
        private async Task<bool> RequireIdleReaderAsync()
        {
            if (!GlobalVariable._reader.BLEBusy)
                return true;

            await _dialogService.ShowToastAsync("Configuring Reader, Please Wait", ToastLevel.Info, 1000);

            return false;
        }

        /// <summary>
        /// Informs the user that a screen of the legacy application has not been ported yet.
        /// </summary>
        private async Task ShowNotPortedAsync(string screenName)
        {
            await _dialogService.ShowAlertAsync($"The {screenName} screen has not been ported to MAUI yet.", "Not Available Yet", "OK");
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

        /// <summary>
        /// Updates the app version string shown in the navigation bar.
        ///
        /// The version is always rendered on a single line: the native navigation bar has a
        /// fixed height and is not allowed to grow, so a two line version would not be
        /// hosted by the bar in portrait.
        /// </summary>
        public void UpdateAppVersion()
        {
            labelAppVersion = "Version " + Tools.GetAppVersion();
        }

        private void CheckConnection()
        {
            if (IsReaderConnected())
            {
                connectedButton = "Connected to " + GetReaderDisplayName() + " /Select Another";
                connectedButtonTextColor = "Blue";
            }
            else
            {
                connectedButton = "Press to Scan/Connect Reader";
                connectedButtonTextColor = "Red";
            }
        }

        /// <summary>
        /// The name of the connected reader followed by its connection identifier
        /// (the BLE device id or the IP address). The reader name is read from the reader
        /// itself, therefore it is guarded because the reader modules are only available
        /// while a reader is connected.
        /// </summary>
        private string GetReaderDisplayName()
        {
            string name;

            try
            {
                name = GlobalVariable._reader.ReaderName;
            }
            catch (Exception)
            {
                name = "";
            }

            if (string.IsNullOrEmpty(name))
                name = GlobalVariable._readerID;

            if (string.IsNullOrEmpty(GlobalVariable._readerID) || GlobalVariable._readerID == name)
                return name;

            return name + " (" + GlobalVariable._readerID + ")";
        }

        /// <summary>
        /// MUST grant location permission for Bluetooth scanning on Android.
        /// The explanation is shown before the permission is requested, the same way the
        /// legacy Xamarin.Forms application did.
        /// </summary>
        private async void GetPermission()
        {
            try
            {
                if (DeviceInfo.Platform != DevicePlatform.Android)
                    return;

                if (await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>() == PermissionStatus.Granted)
                    return;

                await _dialogService.ShowAlertAsync(
                    "This app collects location data in the background.  In terms of the features using this location data in the background, this App collects location data when it is reading temperature RFID tag in the “Magnus S3 with GPS for Advantech” page.  The purpose of this is to correlate the RFID tag with the actual GNSS location of the tag.  In other words, this is to track the physical location of the logistics item tagged with the RFID tag.",
                    "Location Permission",
                    "OK");

                while (await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
                {
                    if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
                    {
                        // Could show a message to user about why permission is needed
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Permission error: {ex.Message}");
            }
        }

        #endregion
    }
}
