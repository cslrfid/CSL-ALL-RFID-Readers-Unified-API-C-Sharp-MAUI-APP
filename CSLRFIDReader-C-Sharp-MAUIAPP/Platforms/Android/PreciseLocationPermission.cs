using Android;

namespace CSLHandheldReader_C_Sharp_MAUIAPP
{
    /// <summary>
    /// The precise location permission of Android.
    ///
    /// MAUI's <c>Permissions.LocationWhenInUse</c> asks for the coarse and the fine location
    /// at the same time. On Android 10 and Android 11 the user can answer with the approximate
    /// location only, and the Bluetooth LE scan of the reader finds nothing with the
    /// approximate location on those versions. This permission asks for the precise location
    /// alone, so that the user is asked for it directly.
    /// </summary>
    public class PreciseLocationPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            new (string androidPermission, bool isRuntime)[]
            {
                (Manifest.Permission.AccessFineLocation, true)
            };
    }
}
