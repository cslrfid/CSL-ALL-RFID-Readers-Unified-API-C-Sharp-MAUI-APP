using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Kiloway KX2005X-BL LED tag inventory page of the application.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   PageLEDKilowayTagWithInventory page.
    /// - The page shares the view model with the EL-N2ESL CS6861 page, the kind of the tag is
    ///   given to the view model by the code behind of the page.
    /// </summary>
    public partial class PageLEDKilowayTagWithInventory : ContentPage
    {
        private readonly ViewModelLEDTagWithInventory _viewModel;

        public PageLEDKilowayTagWithInventory()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelLEDTagWithInventory(dialogService, audioManager, LEDTagKind.KILOWAY);
            BindingContext = _viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();

            _viewModel.OnAppearing();
        }

        protected override void OnDisappearing()
        {
            _viewModel.OnDisappearing();
            base.OnDisappearing();
        }
    }
}
