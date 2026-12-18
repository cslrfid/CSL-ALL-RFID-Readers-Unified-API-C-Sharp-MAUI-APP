namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// The interface that the reader search of the device list page uses.
    /// </summary>
    /// <remarks>
    /// The values are the position of the scope in the list of the search scope
    /// labels of the page, so that the picker and the view model stay in sync.
    /// </remarks>
    public enum ReaderSearchScope
    {
        /// <summary>
        /// The readers are searched over TCP/IP only.
        /// </summary>
        Network = 0,

        /// <summary>
        /// The readers are searched over Bluetooth Low Energy only.
        /// </summary>
        Bluetooth = 1,

        /// <summary>
        /// The readers are searched over every interface.
        /// </summary>
        All = 2,
    }
}
