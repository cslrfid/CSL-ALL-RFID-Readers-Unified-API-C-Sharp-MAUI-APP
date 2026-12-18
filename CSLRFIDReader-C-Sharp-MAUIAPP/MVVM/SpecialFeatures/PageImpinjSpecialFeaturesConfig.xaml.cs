using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Impinj Special Features authenticate page of the application.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   PageImpinjSpecialFeaturesConfig page.
    /// - The page only holds the view model and the lifecycle: it forwards the appearing and
    ///   disappearing of the page to the view model and creates the view model there, exactly like
    ///   the other pages of the application.
    /// </summary>
    public partial class PageImpinjSpecialFeaturesConfig : ContentPage
    {
        private readonly ViewModelImpinjSpecialFeaturesConfig _viewModel;

        public PageImpinjSpecialFeaturesConfig()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

            _viewModel = new ViewModelImpinjSpecialFeaturesConfig(dialogService);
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
