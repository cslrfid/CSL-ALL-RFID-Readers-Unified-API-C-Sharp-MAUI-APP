using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Multi Bank Inventory page of the application.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross PageMultiBankInventory page.
    /// - The page only holds the view model and the lifecycle: it forwards the appearing and
    ///   disappearing of the page to the view model and creates the view model there, exactly
    ///   like the other pages of the application.
    /// </summary>
    public partial class PageMultiBankInventory : ContentPage
    {
        private readonly ViewModelMultiBankInventory _viewModel;

        public PageMultiBankInventory()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelMultiBankInventory(dialogService, audioManager);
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
