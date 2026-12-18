using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;

namespace CSLHandheldReader_C_Sharp_MAUIAPP
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();

            // The root of the application is a NavigationPage and not a Shell: several screens
            // of the application are tabbed pages and MAUI Shell does not support TabbedPage
            // (an exception is thrown when a TabbedPage is used in a Shell application).
            // See README.md for the details.
            MainPage = new NavigationPage(new PageMainMenu());
        }
    }
}
