using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Register Tag page: reads a barcode, selects the tag with a mask and writes the
    /// barcode into the selected memory bank.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageRegisterTag page.
    /// - The page only holds the view model and the entry validation callback: MAUI has no
    ///   command equivalent for the text changed event of an entry, therefore that event is
    ///   forwarded to the view model from here.
    /// </summary>
    public partial class PageRegisterTag : ContentPage
    {
        private readonly ViewModelRegisterTag _viewModel;

        public PageRegisterTag()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelRegisterTag(dialogService, audioManager);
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

        /// <summary>
        /// Marks the selection mask as not confirmed while the user types it.
        /// </summary>
        private void OnEntryMaskTextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.OnMaskTextChanged();
        }
    }
}
