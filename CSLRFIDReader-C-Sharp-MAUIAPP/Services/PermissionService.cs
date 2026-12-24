namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// Asks the user for the runtime permissions that the application needs on Android.
    ///
    /// Notes:
    /// - The runtime permission dialog of Android needs the current Activity and the main
    ///   thread. MAUI throws "The current Activity cannot be detected. Ensure that you have
    ///   called Init in your Activity or Application class." when the Activity is unknown
    ///   (the Activity is registered in Platforms\Android\MainActivity.cs) and it throws
    ///   "Permission request must be invoked on main thread." when the request is made from
    ///   another thread. Both cases are handled here.
    /// - The permissions of the application are:
    ///   - the location permission: the Bluetooth LE scan of the reader needs the precise
    ///     location on Android 9 to Android 11, and the GPS feature of the Magnus S3 page
    ///     needs the location on every version,
    ///   - the Bluetooth permissions: on Android 12 and later they are runtime permissions
    ///     (BLUETOOTH_SCAN, BLUETOOTH_CONNECT and BLUETOOTH_ADVERTISE). Without them the
    ///     Bluetooth LE scan of the reader fails with a SecurityException, and the library of
    ///     the reader swallows that exception, so the scan silently finds nothing at all.
    ///     Android 11 and older do not have these permissions: there the scan uses the
    ///     install time permissions of the manifest.
    /// - The application does not need the storage permissions from Android 10 (API 29) on:
    ///   the scoped storage of Android protects the public folders of the device there, and the
    ///   file dialog of Android asks the user where an exported file belongs
    ///   (Platforms\Android\DocumentSaveHelper.cs). Android 9 and older write the exported
    ///   files directly into the public documents folder, and there the storage permissions of
    ///   the manifest are needed.
    /// </summary>
    public static class PermissionService
    {
        /// <summary>
        /// True when the app runs on Android 12 (API 31) or newer. Android 12 turned the
        /// Bluetooth permissions into runtime permissions, and the Bluetooth LE scan does not
        /// need the location any more from that version on.
        /// </summary>
        private static bool IsAndroid12OrNewer => DeviceInfo.Version.Major >= 12;

        /// <summary>
        /// True when the app runs on Android 9 (API 28) or older. Only there the exported files
        /// are written into the public documents folder of the device, and only there the
        /// storage permissions of the manifest are needed for that.
        /// </summary>
        public static bool NeedsStoragePermission => DeviceInfo.Version.Major <= 9;

        /// <summary>
        /// True when the Bluetooth LE scan of the reader needs the location permission. That
        /// is the case on Android 9 to Android 11; from Android 12 on the scan uses the
        /// Bluetooth permissions of Android, and the location is only needed by the GPS
        /// feature of the Magnus S3 page.
        /// </summary>
        public static bool ScanNeedsLocationPermission => !IsAndroid12OrNewer;

        /// <summary>
        /// The Bluetooth permissions of the application.
        /// </summary>
        private static Permissions.BasePermission BluetoothPermission => new Permissions.Bluetooth();

        /// <summary>
        /// The location permission of the application.
        /// </summary>
        private static Permissions.BasePermission LocationPermission =>
#if ANDROID
            // The Bluetooth LE scan of the reader needs the precise location on Android 9 to
            // Android 11, and the user can answer with the approximate location only there.
            IsAndroid12OrNewer ? new Permissions.LocationWhenInUse() : new PreciseLocationPermission();
#else
            new Permissions.LocationWhenInUse();
#endif

        /// <summary>
        /// Checks whether the Bluetooth permissions are granted.
        /// </summary>
        /// <returns>
        /// True when the permissions are granted, or when the platform does not need them.
        /// </returns>
        public static async Task<bool> IsBluetoothPermissionGrantedAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            return await IsPermissionGrantedAsync(BluetoothPermission);
        }

        /// <summary>
        /// Shows the permission dialog of Android for the Bluetooth permissions ("Nearby
        /// devices") and waits for the answer of the user.
        /// </summary>
        /// <returns>
        /// True when the permissions are granted, or when the platform does not need them.
        /// </returns>
        public static async Task<bool> RequestBluetoothPermissionAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            return await RequestPermissionAsync(BluetoothPermission);
        }

        /// <summary>
        /// Checks whether the location permission is granted.
        /// </summary>
        /// <returns>
        /// True when the permission is granted, or when the platform does not need the permission.
        /// </returns>
        public static async Task<bool> IsLocationPermissionGrantedAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            return await IsPermissionGrantedAsync(LocationPermission);
        }

        /// <summary>
        /// Shows the permission dialog of Android for the location permission and waits for the
        /// answer of the user.
        /// </summary>
        /// <returns>
        /// True when the permission is granted, or when the platform does not need the permission.
        /// </returns>
        public static async Task<bool> RequestLocationPermissionAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            return await RequestPermissionAsync(LocationPermission);
        }

        /// <summary>
        /// Checks whether the storage permissions are granted.
        /// </summary>
        /// <returns>
        /// True when the permissions are granted, or when the platform does not need them.
        /// </returns>
        public static async Task<bool> IsStoragePermissionGrantedAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            if (!NeedsStoragePermission)
                return true;

            return await IsPermissionGrantedAsync(new Permissions.StorageWrite());
        }

        /// <summary>
        /// Shows the permission dialog of Android for the storage permissions and waits for the
        /// answer of the user.
        /// </summary>
        /// <returns>
        /// True when the permissions are granted, or when the platform does not need them.
        /// </returns>
        public static async Task<bool> RequestStoragePermissionAsync()
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return true;

            if (!NeedsStoragePermission)
                return true;

            // The read permission is asked for as well: the legacy Xamarin.Forms application
            // asked for both of them, and the export files of the public documents folder are
            // read by the other applications of the device.
            var writeGranted = await RequestPermissionAsync(new Permissions.StorageWrite());
            var readGranted = await RequestPermissionAsync(new Permissions.StorageRead());

            return writeGranted && readGranted;
        }

        private static async Task<bool> IsPermissionGrantedAsync(Permissions.BasePermission permission)
        {
            var status = await permission.CheckStatusAsync();

            return status == PermissionStatus.Granted;
        }

        private static async Task<bool> RequestPermissionAsync(Permissions.BasePermission permission)
        {
            var status = PermissionStatus.Unknown;

            async Task RequestAsync()
            {
                status = await permission.RequestAsync();
            }

            // The dialog is shown by the Activity, therefore the request has to be made on the
            // main thread.
            await MainThread.InvokeOnMainThreadAsync(RequestAsync);

            return status == PermissionStatus.Granted;
        }
    }
}
