using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The pre filter tab: edits the selection mask that the reader applies before an
    /// inventory starts.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PagePreFilter page.
    /// - The page only holds the view model: the legacy page kept its logic in the code behind,
    ///   it is moved into the view model here.
    /// </summary>
    public partial class PagePreFilter : ContentPage
    {
        private readonly ViewModelPreFilter _viewModel;

        public PagePreFilter()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelPreFilter(dialogService, audioManager);
            BindingContext = _viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _viewModel.OnAppearing();
        }
    }
}
