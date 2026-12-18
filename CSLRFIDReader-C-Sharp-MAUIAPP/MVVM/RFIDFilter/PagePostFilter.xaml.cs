using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The post filter tab: edits the mask that is compared against the EPC after a tag has
    /// been inventoried.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PagePostFilter page.
    /// - The legacy PageFilter kept this tab commented out, therefore it is not part of the
    ///   tabbed page. The page is ported so that the tab can be enabled without more work.
    /// </summary>
    public partial class PagePostFilter : ContentPage
    {
        private readonly ViewModelPostFilter _viewModel;

        public PagePostFilter()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelPostFilter(dialogService, audioManager);
            BindingContext = _viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _viewModel.OnAppearing();
        }
    }
}
