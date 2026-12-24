using Android.App;
using Android.Content;

namespace CSLHandheldReader_C_Sharp_MAUIAPP
{
    /// <summary>
    /// Saves a file with the file dialog of Android (ACTION_CREATE_DOCUMENT).
    ///
    /// From Android 10 (API 29) on the scoped storage of Android protects the public folders
    /// of the device: the app cannot write into the documents folder of the device any more
    /// and no permission changes that (the flag requestLegacyExternalStorage of the manifest
    /// is ignored by an app that targets Android 11 or newer). The user has to say where the
    /// file belongs, which is what this helper asks for. Android 9 and older write the file
    /// directly into the public documents folder, there the storage permission of the manifest
    /// is enough.
    /// </summary>
    public static class DocumentSaveHelper
    {
        // The request code of the file dialog. It only has to be different from the request
        // codes of the other requests of the application.
        const int RequestCode = 0x5A17;

        static TaskCompletionSource<Android.Net.Uri?>? _pendingRequest;

        /// <summary>
        /// Shows the file dialog of Android and waits for the location the user has chosen.
        /// </summary>
        /// <param name="fileName">The name of the file, the dialog shows it as the title.</param>
        /// <param name="mimeType">The type of the file, for example "text/csv".</param>
        /// <returns>
        /// The location of the file, or null when the user cancelled the dialog.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the dialog cannot be shown, for example when there is no Activity.
        /// </exception>
        public static async Task<Android.Net.Uri?> PickSaveLocationAsync(string fileName, string mimeType)
        {
            Activity? activity;

            try
            {
                activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
            }
            catch (Exception)
            {
                // The platform does not know a current Activity.
                activity = null;
            }

            if (activity == null)
                throw new InvalidOperationException("There is no current Activity to show the file dialog of Android.");

            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType(mimeType);
            intent.PutExtra(Intent.ExtraTitle, fileName);

            var completion = new TaskCompletionSource<Android.Net.Uri?>();

            _pendingRequest = completion;

            try
            {
                activity.StartActivityForResult(intent, RequestCode);
            }
            catch (Exception)
            {
                _pendingRequest = null;
                throw;
            }

            try
            {
                return await completion.Task;
            }
            finally
            {
                if (ReferenceEquals(_pendingRequest, completion))
                    _pendingRequest = null;
            }
        }

        /// <summary>
        /// Called by the MainActivity with the result of the file dialog.
        /// </summary>
        internal static void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            if (requestCode != RequestCode)
                return;

            var pending = _pendingRequest;
            _pendingRequest = null;

            pending?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
        }
    }
}
