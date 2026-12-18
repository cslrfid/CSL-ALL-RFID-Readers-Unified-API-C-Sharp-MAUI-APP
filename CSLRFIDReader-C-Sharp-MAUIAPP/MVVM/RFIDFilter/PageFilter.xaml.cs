namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The RFID Filter page: the pre filter and the RSSI filter of the reader.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageFilter tabbed page.
    /// - The legacy page hosted the pre filter and the RSSI filter, the post filter tab was
    ///   commented out. The same tabs are shown here.
    /// - The legacy ViewModelFilter was an empty MvvmCross view model, a MAUI TabbedPage does
    ///   not need one, therefore each tab owns its view model instead.
    /// </summary>
    public partial class PageFilter : TabbedPage
    {
        public PageFilter()
        {
            InitializeComponent();
        }
    }
}
