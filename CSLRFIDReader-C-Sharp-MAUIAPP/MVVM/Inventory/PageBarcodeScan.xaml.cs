using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Barcode Scan tab of the inventory page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageBarcodeScan page.
    /// - The page is only added to the inventory tabs when the connected reader has an
    ///   integrated barcode scanner module.
    /// </summary>
    public partial class PageBarcodeScan : ContentPage
    {
        private readonly ViewModelBarcodeScan _viewModel;

        public PageBarcodeScan()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

            _viewModel = new ViewModelBarcodeScan(dialogService);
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
