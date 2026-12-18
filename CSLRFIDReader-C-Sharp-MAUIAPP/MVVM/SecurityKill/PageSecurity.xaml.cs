namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The Security tab: applies the per-bank permissions or the permanent lock to the tag
    /// that is selected by its EPC.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageSecurity page.
    /// - The page only holds its view and inherits the view model of the tabbed page, so that
    ///   both tabs share the same reader state.
    /// </summary>
    public partial class PageSecurity : ContentPage
    {
        public PageSecurity()
        {
            InitializeComponent();
        }
    }
}
