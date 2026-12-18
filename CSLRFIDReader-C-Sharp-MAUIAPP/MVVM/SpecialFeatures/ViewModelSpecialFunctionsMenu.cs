using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Special Functions menu page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelSpecialFunctionsMenu class.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The screens that are not ported yet yet answer with a message, exactly like the main
    ///   menu does for the screens that are not ported.
    /// </summary>
    public partial class ViewModelSpecialFunctionsMenu : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        public ViewModelSpecialFunctionsMenu(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            // Stop the running operation of the reader before a special function takes over.
            GlobalVariable._reader.rfid.StopOperation();
            GlobalVariable._reader.barcode.Stop();
            GlobalVariable._reader.rfid.CancelAllSelectCriteria();
        }

        public void OnDisappearing()
        {
        }

        #endregion

        #region Command Implementations

        [RelayCommand]
        private async Task MultiBankInventoryButton()
        {
            await PushPageAsync(() => new PageMultiBankInventorySetting());
        }

        [RelayCommand]
        private async Task ImpinjSpecialFeaturesButton()
        {
            await PushPageAsync(() => new PageImpinjSpecialFeaturesInventory());
        }

        [RelayCommand]
        private async Task RFMicroButton()
        {
            await PushPageAsync(() => new PageRFMicroSetting());
        }

        [RelayCommand]
        private async Task N2ESLButton()
        {
            await PushPageAsync(() => new PageLEDTagWithInventory());
        }

        [RelayCommand]
        private async Task KilowayKX2005XBLButton()
        {
            await PushPageAsync(() => new PageLEDKilowayTagWithInventory());
        }

        [RelayCommand]
        private async Task AsygnButton()
        {
            await PushPageAsync(() => new PageAsygnInventory());
        }

        [RelayCommand]
        private async Task InventorytoWedgeForwarderButton()
        {
            await PushPageAsync(() => new PageInventorytoWedgeForwarderSetting());
        }

        #endregion

        #region Helper Methods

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
        /// Informs the user that a screen of the legacy application has not been ported yet.
        /// </summary>
        private Task ShowNotPortedAsync(string screenName)
        {
            return _dialogService.ShowAlertAsync($"The {screenName} screen has not been ported to MAUI yet.", "Not Available Yet", "OK");
        }

        #endregion
    }
}
