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

        /// <summary>
        /// True when the explanation of the location permission was already shown, so that the
        /// explanation is not repeated every time the main menu appears.
        /// </summary>
        private bool _permissionExplained;

        public ViewModelMainMenu(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();

            // Initialize app version
            UpdateAppVersion();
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

            // The permissions are requested here and not in the constructor: the runtime
            // permission dialog of Android needs the current Activity, and the Activity does not
            // exist yet while the application object is built.
            GetPermission();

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
                // The configuration of the reader is created, the settings that were saved
                // for the reader are loaded and they are applied to the reader (region,
                // antenna ports, power settings).
                ReaderConfiguration.Initialize();

                // System Setting
                //                Xamarin.Essentials.DeviceDisplay.KeepScreenOn = GlobalVariable._config._keepScreenOn;
                GlobalVariable._batteryLow = false;

                // This handler is called from the reader callback thread, so the bound
                // property has to be refreshed on the UI thread: WinUI 3 rejects a
                // binding update from another thread with 0x8001010E, and the exception
                // is swallowed by the packet processor.
                MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(labelVoltageTextColor)));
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

                // The Bluetooth permissions of Android 12 and later are runtime permissions
                // ("Nearby devices"). They are asked for right away, the same way the legacy
                // Xamarin.Forms application did it in its MainActivity, so that the reader can
                // be searched without another dialog.
                await PermissionService.RequestBluetoothPermissionAsync();

                if (await PermissionService.IsLocationPermissionGrantedAsync())
                    return;

                if (!_permissionExplained)
                {
                    _permissionExplained = true;

                    await _dialogService.ShowAlertAsync(
                        "This app collects location data in the background.  In terms of the features using this location data in the background, this App collects location data when it is reading temperature RFID tag in the “Magnus S3 with GPS for Advantech” page.  The purpose of this is to correlate the RFID tag with the actual GNSS location of the tag.  In other words, this is to track the physical location of the logistics item tagged with the RFID tag.",
                        "Location Permission",
                        "OK");
                }

                while (!await PermissionService.IsLocationPermissionGrantedAsync())
                {
                    if (!await PermissionService.RequestLocationPermissionAsync())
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
