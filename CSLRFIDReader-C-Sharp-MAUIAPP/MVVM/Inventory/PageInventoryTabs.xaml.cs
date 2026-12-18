namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views
{
    /// <summary>
    /// The inventory page of the application: the RFID inventory and, on the readers that have
    /// an integrated barcode scanner module, the barcode scan.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageInventorynScan tabbed page.
    /// - The Barcode Scan tab is only added when the connected reader has a barcode scanner
    ///   module: the barcode subsystem of the library reports that the module is missing as
    ///   soon as the reader does not answer the hardware check that is sent when the reader
    ///   connects.
    /// </summary>
    public partial class PageInventoryTabs : TabbedPage
    {
        /// <summary>The value of GlobalVariable._inventoryEntryPoint that opens the barcode scan.</summary>
        private const int BarcodeEntryPoint = 1;

        /// <summary>The Barcode Scan tab, or null when the reader has no barcode scanner module.</summary>
        private PageBarcodeScan? _barcodePage;

        public PageInventoryTabs()
        {
            InitializeComponent();

            AddBarcodeTab();
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();

            // The barcode module of the reader answers the hardware check of the library a
            // moment after the reader has connected. The tab is therefore looked up again
            // when the page appears, so that a module that answered late is still offered.
            AddBarcodeTab();
        }

        /// <summary>
        /// Adds the Barcode Scan tab when the connected reader has an integrated barcode
        /// scanner module. The tab is added at most once.
        /// </summary>
        private void AddBarcodeTab()
        {
            if (_barcodePage != null)
                return;

            if (!GlobalVariable.HasBarcodeModule)
                return;

            _barcodePage = new PageBarcodeScan();
            Children.Add(_barcodePage);

            // The hardware shortcut of the reader can open the application directly on the
            // barcode scan, the same way the legacy application did.
            if (GlobalVariable._inventoryEntryPoint == BarcodeEntryPoint)
                CurrentPage = _barcodePage;
        }
    }
}
