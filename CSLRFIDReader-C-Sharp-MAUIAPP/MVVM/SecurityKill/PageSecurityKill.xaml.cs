using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Security page of the application: the Security tab and the Kill Tag tab.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageSecurityKill tabbed page.
    /// - One view model is shared by both tabs, so that the selected tag and the reader event
    ///   handler are the same on both of them.
    /// - The page only creates the view model and forwards the appearing/disappearing events;
    ///   it holds no business logic.
    /// </summary>
    public partial class PageSecurityKill : TabbedPage
    {
        private readonly ViewModelSecurityKill _viewModel;

        public PageSecurityKill()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

            _viewModel = new ViewModelSecurityKill(dialogService);
            BindingContext = _viewModel;

            // Both tabs are bound to the single view model of this page.
            SecurityTabPage.BindingContext = _viewModel;
            KillTabPage.BindingContext = _viewModel;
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
