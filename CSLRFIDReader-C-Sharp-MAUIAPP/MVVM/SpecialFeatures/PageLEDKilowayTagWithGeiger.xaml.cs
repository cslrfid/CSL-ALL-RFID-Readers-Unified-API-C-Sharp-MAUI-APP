using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Microsoft.Extensions.DependencyInjection;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Kiloway KX2005X-BL LED tag Geiger page of the application: it searches an LED tag and
    /// reports its signal strength with beeps.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   PageLEDKilowayTagWithGeiger page.
    /// - The page shares the view model with the EL-N2ESL CS6861 page, the kind of the tag is
    ///   given to the view model by the code behind of the page.
    /// - The page only holds the view model and the callbacks of the controls that have no command
    ///   equivalent in MAUI: the unfocused event of the power entry and the value changed event of
    ///   the threshold slider.
    /// </summary>
    public partial class PageLEDKilowayTagWithGeiger : ContentPage
    {
        private readonly ViewModelLEDTagWithGeiger _viewModel;

        public PageLEDKilowayTagWithGeiger()
        {
            InitializeComponent();

            var dialogService = Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService();
            var audioManager = Handler?.MauiContext?.Services.GetService<IAudioManager>() ?? AudioManager.Current;

            _viewModel = new ViewModelLEDTagWithGeiger(dialogService, audioManager, LEDTagKind.KILOWAY);
            BindingContext = _viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();

            _viewModel.OnAppearing();

            // The range of the threshold slider depends on the unit that the reader uses for its
            // signal strength. It is applied here, because the value of a slider is clamped to
            // its range: the range has to be in place before the value is assigned.
            sliderThreshold.Minimum = _viewModel.ThresholdMinimum;
            sliderThreshold.Maximum = _viewModel.ThresholdMaximum;
            sliderThreshold.Value = _viewModel.ThresholdValue;
        }

        protected override void OnDisappearing()
        {
            _viewModel.OnDisappearing();
            base.OnDisappearing();
        }

        /// <summary>
        /// Checks the power when the entry loses the focus.
        /// </summary>
        private async void OnEntryPowerUnfocused(object sender, FocusEventArgs e)
        {
            await _viewModel.OnPowerUnfocusedAsync();
        }

        /// <summary>
        /// Takes over the value of the threshold slider.
        /// </summary>
        private void OnThresholdValueChanged(object sender, ValueChangedEventArgs e)
        {
            _viewModel.OnThresholdChanged(e.NewValue);
        }
    }
}
