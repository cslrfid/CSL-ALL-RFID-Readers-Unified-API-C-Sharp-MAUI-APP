using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace CSLHandheldReader_C_Sharp_MAUIAPP
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            // MAUI does not register the Activity on its own: without this call the platform has
            // no "current Activity" and every runtime permission request fails with
            // "The current Activity cannot be detected. Ensure that you have called Init in your
            // Activity or Application class.".
            // The call has to be made BEFORE the base implementation, because the base
            // implementation creates the MAUI window and with it the first page, and the page
            // asks for the location permission while it appears.
            Microsoft.Maui.ApplicationModel.Platform.Init(this, savedInstanceState);

            base.OnCreate(savedInstanceState);
        }

        // The runtime permissions of Android exist since Android 6 (API 23), therefore the
        // callback is only called from that version on.
        public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
        {
            // MAUI does not forward the result of a runtime permission request to the caller of
            // Permissions.RequestAsync: without this call the await of the request never completes.
            Microsoft.Maui.ApplicationModel.Platform.OnRequestPermissionsResult(requestCode, permissions, grantResults);

            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        }

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);

            // The result of the file dialog of Android, with that dialog the user says where an
            // exported file belongs (see DocumentSaveHelper).
            DocumentSaveHelper.OnActivityResult(requestCode, resultCode, data);
        }
    }
}
