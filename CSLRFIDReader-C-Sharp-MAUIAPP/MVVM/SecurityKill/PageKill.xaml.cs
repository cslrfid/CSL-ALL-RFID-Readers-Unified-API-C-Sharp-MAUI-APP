namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Kill Tag tab: sends the kill command to the tag that is selected by its EPC.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageKill page.
    /// - The page only holds its view and inherits the view model of the tabbed page, so that
    ///   both tabs share the same reader state.
    /// </summary>
    public partial class PageKill : ContentPage
    {
        public PageKill()
        {
            InitializeComponent();
        }
    }
}
