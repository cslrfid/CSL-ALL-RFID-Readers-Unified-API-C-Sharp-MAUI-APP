using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Read/Write page: reads and writes the memory banks of a single tag.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageReadWrite page.
    /// - The page only holds the view model and the entry validation callbacks: MAUI has no
    ///   command equivalent for the text changed event of an entry, therefore those events are
    ///   forwarded to the view model from here.
    /// </summary>
    public partial class PageReadWrite : ContentPage
    {
        private readonly ViewModelReadWrite _viewModel;

        public PageReadWrite()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();

            _viewModel = new ViewModelReadWrite(dialogService);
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
        /// Validates the protocol control value while the user types: only hexadecimal digits
        /// are accepted and the length of the EPC is recalculated.
        /// </summary>
        private void OnEntryPcTextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.OnPcTextChanged();
        }

        /// <summary>
        /// Completes the protocol control value when the entry loses the focus.
        /// </summary>
        private async void OnEntryPcUnfocused(object sender, FocusEventArgs e)
        {
            await _viewModel.OnPcUnfocusedAsync();
        }

        /// <summary>
        /// Validates the electronic product code while the user types: only hexadecimal digits
        /// are accepted and the value is marked when it does not match the length of the PC.
        /// </summary>
        private void OnEntryEpcTextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.OnEpcTextChanged();
        }

        /// <summary>
        /// Checks the electronic product code when the entry loses the focus and gives the focus
        /// back to the entry when the value is invalid.
        /// </summary>
        private async void OnEntryEpcUnfocused(object sender, FocusEventArgs e)
        {
            if (await _viewModel.OnEpcUnfocusedAsync() && _viewModel.IsEpcSelected)
                entryEPC.Focus();
        }
    }
}
