using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using Plugin.BLE;
using Plugin.BLE.Abstractions.Contracts;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;

public partial class PageDeviceList : ContentPage
{
    private DeviceListViewModel _viewModel;

    public PageDeviceList()
    {
        InitializeComponent();
        
        // Initialize Bluetooth LE
        var ble = CrossBluetoothLE.Current;
        var adapter = ble.Adapter;
        
        // Get dialog service from dependency injection
        var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
        
        // Create and set the view model
        _viewModel = new DeviceListViewModel(ble, adapter, dialogService);
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        
        // Check and request permissions before starting scan
        await CheckAndRequestPermissions();
        await _viewModel.ViewAppearing();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        await _viewModel.ViewDisappearing();
    }
    
    private async Task CheckAndRequestPermissions()
    {
        try
        {
            // For Android, we need location permission for Bluetooth scanning
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return;

            // The Bluetooth permissions of Android 12 and later are runtime permissions
            // ("Nearby devices"). Without them the scan of the readers fails with a
            // SecurityException, and the reader search then finds nothing at all.
            if (!await PermissionService.IsBluetoothPermissionGrantedAsync())
            {
                if (!await PermissionService.RequestBluetoothPermissionAsync())
                {
                    await DisplayAlertAsync("Permission Required",
                        "The Bluetooth permission is required to search for the reader. Please grant the \"Nearby devices\" permission in the app settings.",
                        "OK");
                    return;
                }
            }

            if (await PermissionService.IsLocationPermissionGrantedAsync())
                return;

            if (!await PermissionService.RequestLocationPermissionAsync())
            {
                await DisplayAlertAsync("Permission Required", 
                    PermissionService.ScanNeedsLocationPermission
                        ? "The precise location permission is required for Bluetooth scanning on Android. Please grant the \"Precise location\" permission in the app settings."
                        : "Location permission is required for Bluetooth scanning on Android. Please grant permission in app settings.", 
                    "OK");
                return;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Permission check error: {ex.Message}");
        }
    }
}