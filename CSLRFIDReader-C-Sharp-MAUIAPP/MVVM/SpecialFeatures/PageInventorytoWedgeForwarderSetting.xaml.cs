using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Java Wedge Forwarder configuration page of the application.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   PageInventorytoWedgeForwarderSetting page.
    /// - The page only holds the view model and the lifecycle: it forwards the appearing and
    ///   disappearing of the page to the view model and creates the view model there, exactly like
    ///   the other pages of the application.
    /// - The state of the legacy page was kept by the page itself, this port keeps it in the view
    ///   model.
    /// </summary>
    public partial class PageInventorytoWedgeForwarderSetting : ContentPage
    {
        private readonly ViewModelInventorytoWedgeForwarderSetting _viewModel;

        public PageInventorytoWedgeForwarderSetting()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

            _viewModel = new ViewModelInventorytoWedgeForwarderSetting(dialogService);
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
