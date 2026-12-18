using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The nickname list page of the Magnus S2 or S3 IC tags.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross PageRFMicroNickname page.
    /// - The page only holds the view model and the lifecycle: it forwards the appearing and
    ///   disappearing of the page to the view model and creates the view model there, exactly like
    ///   the other pages of the application.
    /// </summary>
    public partial class PageRFMicroNickname : ContentPage
    {
        private readonly ViewModelRFMicroNickname _viewModel;

        public PageRFMicroNickname()
        {
            InitializeComponent();

            _viewModel = new ViewModelRFMicroNickname();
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
