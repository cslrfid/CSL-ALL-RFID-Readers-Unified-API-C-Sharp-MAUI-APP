using System.Collections.ObjectModel;
using System.Windows.Input;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;
using Plugin.BLE.Abstractions.Extensions;
using CommunityToolkit.Mvvm.ComponentModel;
using CSLibrary;
using CSLibrary.NetFinder;
using static CSLibrary.RFIDDEVICE;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Maui.Controls;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    public class DeviceListViewModel : ObservableObject
    {
        private readonly IBluetoothLE _bluetoothLe;
        private readonly IMauiDialogService _dialogService;
        private readonly IAdapter _adapter;

        private bool _searchSubscribed = false;

        public IList<IService>? Services { get; private set; }
        public IDescriptor? Descriptor { get; private set; }

        private string _version = string.Empty;
        public string Version
        {
            get => _version;
            set
            {
                _version = value;
                OnPropertyChanged();
            }
        }

        public ICommand DisconnectCommand => new Command<DeviceListItemViewModel>(DisconnectDevice);
        public ICommand ConnectDisposeCommand => new Command<DeviceListItemViewModel>(ConnectAndDisposeDevice);
        public ICommand StopScanCommand => new Command(StopScan, () => RFIDReaderFinder.IsSearching);

        public ObservableCollection<DeviceListItemViewModel> Devices { get; set; } = new ObservableCollection<DeviceListItemViewModel>();

        public bool IsRefreshing => RFIDReaderFinder.IsSearching;
        public bool IsStateOn => _bluetoothLe.IsOn;
        public string StateText => GetStateText();

        /// <summary>
        /// The labels of the search scopes, in the order of the
        /// <see cref="ReaderSearchScope"/> values.
        /// </summary>
        public IReadOnlyList<string> SearchScopeLabels { get; } = new[] { "Network", "Bluetooth", "ALL" };

        private int _selectedSearchScopeIndex;

        /// <summary>
        /// The interface that the reader search uses. The value is the position of
        /// the scope in the list of the search scope labels.
        /// </summary>
        public int SelectedSearchScopeIndex
        {
            get => _selectedSearchScopeIndex;
            set
            {
                if (_selectedSearchScopeIndex == value)
                    return;

                _selectedSearchScopeIndex = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(IsBluetoothWarningVisible));

                // The search runs again with the new scope, so that the readers of
                // the interface that is not searched any more leave the list.
                RestartSearch();
            }
        }

        private ReaderSearchScope SelectedSearchScope => (ReaderSearchScope)_selectedSearchScopeIndex;

        /// <summary>
        /// The warning about the state of the Bluetooth LE stack is only of
        /// interest when the Bluetooth LE interface is searched.
        /// </summary>
        public bool IsBluetoothWarningVisible => !IsStateOn && SelectedSearchScope != ReaderSearchScope.Network;

        private DeviceListItemViewModel? _selectedDevice;
        public DeviceListItemViewModel? SelectedDevice
        {
            get { return _selectedDevice; }
            set
            {
                _selectedDevice = value;
                if (value != null)
                {
                    if (value.IsConnected)
                    {
                        _ = _dialogService.ShowAlertAsync($"This device is in OS Bluetooth list, please do the following:" + Environment.NewLine +
                            "1) in OS Bluetooth list, 'forget' it." + Environment.NewLine +
                            "2) after doing #1 above, make sure reader is not in HID mode. (characterized by fast Bluetooth LED flash). If reader is in HID mode, change to normal mode." + Environment.NewLine +
                            Environment.NewLine +
                            "After #1 & #2 above, restart this App.", "Device Connected");
                    }
                    else
                        HandleSelectedDevice(value);
                }
                OnPropertyChanged();
            }
        }

        public List<DeviceListItemViewModel>? SystemDevices { get; private set; }

        public DeviceListViewModel(IBluetoothLE bluetoothLe, IAdapter adapter, IMauiDialogService dialogService)
        {
            _bluetoothLe = bluetoothLe;
            _adapter = adapter;
            _dialogService = dialogService;

            // The search scope of the page. The desktop platforms reach the
            // TCP/IP readers as well, so every interface is searched there; on
            // Android and iOS the Bluetooth LE reader is the default.
            _selectedSearchScopeIndex = (int)GetDefaultSearchScope();

            // TODO: Implement reader disconnection for MAUI
            // CSLibrary2026 unified DisconnectAsync() returns void (it routes to the BLE or
            // TCP implementation internally), so there is nothing to discard.
            GlobalVariable._reader.DisconnectAsync();

            // Hand the Bluetooth LE adapter of the platform over to the library, so that
            // the Bluetooth LE part of the reader search can run.
            CSLibrary.DeviceFinder.Initialize(adapter, bluetoothLe);

            // Subscribe to Bluetooth events
            _bluetoothLe.StateChanged += OnStateChanged;
        }

        private void OnDeviceConnectionLost(object? sender, DeviceErrorEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                Devices.FirstOrDefault(d => d.Reader.DeviceId == e.Device.Id.ToString())?.Update();
                await _dialogService.HideLoadingAsync();
                await _dialogService.ShowToastAsync($"Connection LOST {e.Device.Name} Please reconnect reader", ToastLevel.Error, 5000);
            });
        }

        private void OnStateChanged(object? sender, BluetoothStateChangedArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                OnPropertyChanged(nameof(IsStateOn));
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(IsBluetoothWarningVisible));
            });
        }

        /// <summary>
        /// The interface that the search uses when the page is opened.
        /// </summary>
        private static ReaderSearchScope GetDefaultSearchScope()
        {
            DevicePlatform platform = DeviceInfo.Platform;

            if (platform == DevicePlatform.Android || platform == DevicePlatform.iOS)
                return ReaderSearchScope.Bluetooth;

            // Windows and Mac Catalyst reach the TCP/IP readers, so every
            // interface is searched there.
            return ReaderSearchScope.All;
        }

        /// <summary>
        /// The interfaces of the library that a search scope searches on.
        /// </summary>
        private static READERINTERFACE[] GetSearchInterfaces(ReaderSearchScope scope)
        {
            switch (scope)
            {
                case ReaderSearchScope.Network:
                    return new[] { READERINTERFACE.NETWORK };

                case ReaderSearchScope.Bluetooth:
                    return new[] { READERINTERFACE.BLUETOOTH };

                default:
                    return new[] { READERINTERFACE.NETWORK, READERINTERFACE.BLUETOOTH };
            }
        }

        private string GetStateText()
        {
            try
            {
                switch (_bluetoothLe.State)
                {
                    case BluetoothState.Unavailable:
                        return "BLE is not available on this device.";
                    case BluetoothState.Unauthorized:
                        return "You are not allowed to use BLE.";
                    case BluetoothState.TurningOn:
                        return "BLE is warming up, please wait.";
                    case BluetoothState.On:
                        return "BLE is on.";
                    case BluetoothState.TurningOff:
                        return "BLE is turning off. That's sad!";
                    case BluetoothState.Off:
                        if (DeviceInfo.Platform == DevicePlatform.iOS)
                            _ = _dialogService.ShowAlertAsync("Please put finger at bottom of screen and swipe up 'Control Center' and turn on Bluetooth. If Bluetooth is already on, turn it off and on again", "Bluetooth Required");
                        return "BLE is off. Turn it on!";
                }
            }
            catch (Exception ex)
            {
                CSLibrary.Debug.WriteLine($"Error getting state text: {ex.Message}");
            }

            return "Unknown BLE state.";
        }

        /// <summary>
        /// Starts the reader search of the library with the interface of the page:
        /// the CS463, CS203X and CS468 family over TCP/IP, the CS203XL over
        /// TCP/IP and the CS108, CS463, CS710S and CS203XL over Bluetooth LE.
        /// The scope of the page decides which of the interfaces are searched.
        /// </summary>
        private async void ScanForDevices()
        {
            try
            {
                OnPropertyChanged(nameof(StopScanCommand));
                OnPropertyChanged(nameof(IsRefreshing));

                RFIDReaderFinder.SearchDevice(GetSearchInterfaces(SelectedSearchScope));
            }
            catch (Exception)
            {
                CSLibrary.Debug.WriteLine("Can not Scan devices");
            }
        }

        /// <summary>
        /// Stops the running search and starts it again with the scope of the
        /// page, so that the readers of the interface that is not searched any
        /// more leave the list.
        /// </summary>
        private void RestartSearch()
        {
            try
            {
                RFIDReaderFinder.StopSearch();

                Devices.Clear();

                OnPropertyChanged(nameof(IsRefreshing));
                OnPropertyChanged(nameof(StopScanCommand));

                ScanForDevices();
            }
            catch (Exception ex)
            {
                CSLibrary.Debug.WriteLine($"Can not restart the reader search: {ex.Message}");
            }
        }

        private void finder_OnReaderFound(object? sender, RFIDReaderFinderEventArgs e)
        {
            if (e == null || e.Reader == null)
                return;

            RFIDReaderInfo reader = e.Reader;

            // Remove all control characters (including \r, \n, etc.)
            if (!string.IsNullOrEmpty(reader.DeviceName))
            {
                reader.DeviceName = new string(reader.DeviceName.Where(c => !char.IsControl(c)).ToArray());
            }

            AddOrUpdateDevice(reader);
        }

        private void AddOrUpdateDevice(RFIDReaderInfo reader)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    var vm = Devices.FirstOrDefault(d => d.Reader.Protocol == reader.Protocol && d.IP == (reader.IPAddress ?? reader.DeviceId));

                    if (vm == null)
                    {
                        Devices.Add(new DeviceListItemViewModel(reader));
                    }
                }
                catch (Exception)
                {
                    CSLibrary.Debug.WriteLine("Can not add device");
                }
            });
        }

        private bool _runningViewAppearing = false;
        public async Task ViewAppearing()
        {
            if (_runningViewAppearing)
                return;
            _runningViewAppearing = true;

            try
            {
                if (!_searchSubscribed)
                {
                    RFIDReaderFinder.OnReaderFound += finder_OnReaderFound;
                    _searchSubscribed = true;
                }

                // The search is stopped when the page disappears, so it is started again
                // when the page appears and the search is not running.
                if (!RFIDReaderFinder.IsSearching)
                {
                    Devices.Clear();
                    ScanForDevices();
                }

                await ListConnectedDevicesAsync();
            }
            catch (Exception)
            {
                CSLibrary.Debug.WriteLine("Device Resume Error");
            }
        }

        public async Task ViewDisappearing()
        {
            try
            {
                RFIDReaderFinder.StopSearch();

                if (_searchSubscribed)
                {
                    RFIDReaderFinder.OnReaderFound -= finder_OnReaderFound;
                    _searchSubscribed = false;
                }

                OnPropertyChanged(nameof(IsRefreshing));
            }
            catch (Exception)
            {
                CSLibrary.Debug.WriteLine("Device Suspend error");
            }

            await Task.CompletedTask;
        }

        public async Task ListConnectedDevicesAsync()
        {
            await Task.Delay(1000); // Give some time for the device disconnect
            if (DeviceInfo.Platform == DevicePlatform.iOS)
                await iosListConnectedDevicesAsync();
        }

        public async Task iosListConnectedDevicesAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.iOS)
                return;

            // The devices of the Bluetooth LE stack are only of interest when the
            // Bluetooth LE interface is searched.
            if (SelectedSearchScope == ReaderSearchScope.Network)
                return;

            Console.WriteLine("Fetching connected devices...");

            Guid serviceUuid = new Guid("00009802-0000-1000-8000-00805f9b34fb");
            var connectedDevices = _adapter.GetSystemConnectedOrPairedDevices(new[] { serviceUuid });

            foreach (var device in connectedDevices)
            {
                RFIDReaderInfo reader = new RFIDReaderInfo
                {
                    Protocol = READERPROTOCOL.BT_CSLEx10,
                    Interface = READERINTERFACE.BLUETOOTH,
                    DeviceName = device.Name,
                    DeviceId = device.Id.ToString(),
                    Rssi = device.Rssi,
                    Model = MODEL.CS710S,
                    NativeHandle = device,
                };

                AddOrUpdateDevice(reader);
            }
        }

        private void StopScan()
        {
            try
            {
                Devices.Clear();

                RFIDReaderFinder.StopSearch();

                OnPropertyChanged(nameof(IsRefreshing));
                OnPropertyChanged(nameof(StopScanCommand));
                Task.Delay(100).Wait();
            }
            catch (Exception)
            {
                CSLibrary.Debug.WriteLine("can not stop the reader search");
            }
        }

        private async void DisconnectDevice(DeviceListItemViewModel device)
        {
            try
            {
                if (!device.IsConnected)
                    return;

                await _dialogService.ShowLoadingAsync($"Disconnecting {device.Name}...");

                // The library disconnects the reader over the transport that it is
                // connected with - Bluetooth LE or TCP/IP.
                GlobalVariable._reader.DisconnectAsync();

                if (device.Device != null)
                {
                    await _adapter.DisconnectDeviceAsync(device.Device);
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowAlertAsync(ex.Message, "Disconnect Error");
            }
            finally
            {
                device.Update();
                await _dialogService.HideLoadingAsync();
            }
        }

        private async void HandleSelectedDevice(DeviceListItemViewModel item)
        {
            // The connect flow runs on the UI thread, exactly like the legacy Xamarin page
            // did. On Windows (WinUI 3) the connection is followed by the navigation back
            // to the main menu, and both the navigation and every bound property update
            // belong to the UI apartment: on a worker thread they fail with
            // "The application called an interface that was marshalled for a different
            // thread. (0x8001010E)".
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    if (await ConnectReader(item))
                    {
                        // Navigate back to main menu after successful connection
                        await AppNavigation.PopAsync();
                    }
                }
                catch (Exception ex)
                {
                    await _dialogService.ShowAlertAsync(ex.Message, "Connection Error");
                }
            });
        }

        /// <summary>
        /// Connects to the reader that the user picked, with the protocol that the search
        /// of the library reported: a Bluetooth LE reader is connected with the device of
        /// the Bluetooth LE stack, a TCP/IP reader with its IP address.
        /// </summary>
        private async Task<bool> ConnectReader(DeviceListItemViewModel item)
        {
            RFIDReaderInfo reader = item.Reader;

            CSLibrary.Debug.WriteLine($"connecting to {reader.DeviceName} ({reader.IPAddress ?? reader.DeviceId}) with the protocol {reader.Protocol}");

            // The search is stopped before the reader is connected: a running scan
            // interferes with the connection of the reader, it restarts the scan of the
            // Bluetooth LE stack and replaces the device of the search result.
            RFIDReaderFinder.StopSearch();

            bool connected = false;

            if (reader.Interface == READERINTERFACE.BLUETOOTH)
            {
                // The reader was found over Bluetooth LE: the native handle of the search
                // result is the device of the Bluetooth LE stack.
                IDevice? device = item.Device;

                if (device == null)
                {
                    await _dialogService.ShowAlertAsync("The Bluetooth LE device of the reader is not available any more.", "Connection Error");
                    return false;
                }

                GlobalVariable._deviceinfo = device;
                GlobalVariable._readerID = device.Id.ToString();

                try
                {
                    connected = await GlobalVariable._reader.ConnectAsync(_adapter, device, reader.Protocol);
                }
                catch (Exception ex)
                {
                    await _dialogService.ShowAlertAsync(ex.Message, "Connection Error");
                    return false;
                }
            }
            else
            {
                // The reader was found over TCP/IP. The protocol selects the
                // implementation: the legacy engine for the direct Rx000 protocol and
                // the CSL command set for the Ex10 protocol.
                GlobalVariable._deviceinfo = null!;
                GlobalVariable._readerID = reader.IPAddress ?? string.Empty;

                try
                {
                    connected = await GlobalVariable._reader.ConnectAsync(reader.IPAddress, reader.Protocol);
                }
                catch (Exception ex)
                {
                    await _dialogService.ShowAlertAsync(ex.Message, "Connection Error");
                    return false;
                }
            }

            if (!connected)
            {
                await _dialogService.ShowAlertAsync($"Could not connect to {item.Name} with {reader.Protocol}.", "Connection Error");

                // The search is started again, so that the user can pick another reader.
                ScanForDevices();

                return false;
            }

            // Show success message
            await _dialogService.ShowToastAsync("Initializing Reader, Please Wait.", ToastLevel.Success, 10000);

            // The configuration of the reader is created here: the library raises
            // RFState.INITIALIZATION_COMPLETE only for the readers of the CS108 and the
            // CS710S family, the readers that are connected over TCP/IP (the CS203X for
            // example) are configured right after they have been connected.
            // The commands of the reader are blocking, therefore they are not sent from
            // the thread of the user interface.
            await Task.Run(() => ReaderConfiguration.Initialize());

            return true;
        }

        private async void ConnectAndDisposeDevice(DeviceListItemViewModel item)
        {
            try
            {
                if (!await ConnectReader(item))
                    return;

                if (item.Device != null)
                {
                    await _adapter.DisconnectDeviceAsync(item.Device);
                }
            }
            catch (Exception ex)
            {
                await _dialogService.ShowAlertAsync(ex.Message, "Failed to Connect and Dispose");
            }
            finally
            {
                item.Update();
                await _dialogService.HideLoadingAsync();
            }
        }
    }
}
