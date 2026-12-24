using System.Threading.Tasks;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// Keeps the tag that the user selected in one of the lists of the scanned tags.
    ///
    /// Notes:
    /// - The selection is written to the global variables, the other pages (Read/Write,
    ///   Geiger Search, Security/Kill) read them when they appear.
    /// - The confirmation dialog is the one of the legacy Xamarin.Forms application: the
    ///   user confirms that the tag is the one he wants to work with.
    /// </summary>
    public static class SelectedTagService
    {
        /// <summary>The title of the confirmation dialog of the tag selection.</summary>
        public const string SelectTitle = "Select Tag";

        /// <summary>The message of the confirmation dialog of the tag selection.</summary>
        public const string SelectMessage = "Selected Tag for Read/Write and Geiger search";

        /// <summary>
        /// Asks the user to confirm the selection and keeps the tag in the global variables.
        /// </summary>
        /// <param name="dialogService">The dialog service of the page.</param>
        /// <param name="epc">The electronic product code of the selected tag.</param>
        /// <param name="pc">The protocol control value of the selected tag.</param>
        /// <returns>True when the user confirmed the selection.</returns>
        public static async Task<bool> SelectAsync(IMauiDialogService dialogService, string? epc, ushort pc)
        {
            var confirmed = await dialogService.ShowConfirmAsync(SelectMessage, SelectTitle);

            if (!confirmed)
                return false;

            // for Geiger and Read/Write
            GlobalVariable._SELECT_EPC = epc ?? "";
            GlobalVariable._SELECT_PC = pc;

            return true;
        }
    }
}
