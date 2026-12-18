using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Models
{
    /// <summary>
    /// One decoded barcode and the number of times it has been read.
    ///
    /// Notes:
    /// - The property names are the PascalCase version of the legacy Xamarin.Forms/MvvmCross
    ///   members (code / count / timeOfRead) so that the XAML bindings stay readable.
    /// </summary>
    public partial class BarcodeInfo : ObservableObject
    {
        /// <summary>The decoded barcode text.</summary>
        [ObservableProperty]
        public partial string Code { get; set; } = "";

        /// <summary>How many times this barcode has been read.</summary>
        [ObservableProperty]
        public partial uint Count { get; set; }

        /// <summary>The moment the barcode was read for the first time.</summary>
        [ObservableProperty]
        public partial DateTime TimeOfRead { get; set; }
    }
}
