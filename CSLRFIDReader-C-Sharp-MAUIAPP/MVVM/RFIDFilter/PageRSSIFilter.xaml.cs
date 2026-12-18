using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The RSSI filter tab: edits the RSSI filter type, the comparison option and the
    /// threshold that the reader applies to the inventoried tags.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageRSSIFilter page.
    /// - The page only holds the view model: the legacy page kept its logic in the code behind,
    ///   it is moved into the view model here.
    /// </summary>
    public partial class PageRSSIFilter : ContentPage
    {
        private readonly ViewModelRSSIFilter _viewModel;

        public PageRSSIFilter()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelRSSIFilter(dialogService, audioManager);
            BindingContext = _viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _viewModel.OnAppearing();
        }
    }
}
