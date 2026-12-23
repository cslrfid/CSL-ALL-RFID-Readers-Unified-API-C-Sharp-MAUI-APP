using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    public partial class PageSetting : TabbedPage
    {
        private const string AntennaPageTitle = "Antenna Setting";
        private const string PowerSequencingPageTitle = "Power Sequencing Configuration";

        public PageSetting()
        {
            InitializeComponent();
            BindingContext = new ViewModelSetting();

            var antennaPortCount = GetAntennaPortCount();

            if (antennaPortCount == 1)
            {
                // Only one antenna: the power sequencing page is relevant, the antenna page is not.
                RemoveChildPage(AntennaPageTitle);
            }
            else
            {
                // Multi antenna reader: the antenna page is relevant, power sequencing is not.
                RemoveChildPage(PowerSequencingPageTitle);
            }
        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height); //must be called
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is ViewModelSetting viewModel)
            {
                viewModel.ViewAppearing();
            }
        }

        protected override void OnDisappearing()
        {
            if (BindingContext is ViewModelSetting viewModel)
            {
                viewModel.ViewDisappearing();
            }
            base.OnDisappearing();
        }

        /// <summary>
        /// Removes a child page by title. Using the title instead of an index keeps the
        /// code correct when pages are added or reordered.
        /// </summary>
        private void RemoveChildPage(string title)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (Children[i].Title == title)
                {
                    Children.RemoveAt(i);
                    return;
                }
            }
        }

        /// <summary>
        /// The number of antenna ports of the connected reader: a reader with one antenna
        /// port has no antenna settings, a reader with more than one antenna port has no
        /// power sequencing settings.
        /// </summary>
        /// <remarks>
        /// The antenna ports of the reader are the ports of the model of the reader, so the
        /// number of them is the number of the ports that the antenna settings page shows.
        /// </remarks>
        private static int GetAntennaPortCount()
        {
            try
            {
                return ReaderAntenna.GetPorts().Count;
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}
