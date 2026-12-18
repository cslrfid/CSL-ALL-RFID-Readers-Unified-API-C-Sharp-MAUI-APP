using System;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Security and Kill Tag tabs.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelSecurityKill
    ///   class and of the code behind of PageSecurity. The legacy application already used
    ///   CSLibrary2026, therefore every reader call is ported one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayActionSheet or Page.DisplayAlert directly.
    /// - The reader raises the access completed event on its own callback thread, therefore the
    ///   event is marshalled to the UI thread before any bound property is changed. WinUI 3
    ///   rejects a binding update from another thread with 0x8001010E.
    /// </summary>
    public partial class ViewModelSecurityKill : ObservableObject
    {
        /// <summary>The permissions that can be selected for a memory bank.</summary>
        private static readonly string[] PermissionSelectionItems =
        {
            nameof(CSLibrary.Constants.Permission.UNLOCK),
            nameof(CSLibrary.Constants.Permission.PERM_UNLOCK),
            nameof(CSLibrary.Constants.Permission.LOCK),
            nameof(CSLibrary.Constants.Permission.PERM_LOCK),
            nameof(CSLibrary.Constants.Permission.UNCHANGED)
        };

        /// <summary>The text of the permanent lock button while the whole tag is permalocked.</summary>
        private const string PermanentLockTextLock = nameof(CSLibrary.Constants.Permission.PERM_LOCK);

        /// <summary>The text of the permanent lock button while the per-bank permissions apply.</summary>
        private const string PermanentLockTextNotApply = "NOT APPLY";

        /// <summary>The permission that leaves a memory bank unchanged.</summary>
        private const string UnchangedPermissionText = nameof(CSLibrary.Constants.Permission.UNCHANGED);

        private readonly IMauiDialogService _dialogService;

        /// <summary>True after the tag values have been loaded from GlobalVariable once.</summary>
        private bool _initialized;

        #region Properties

        /// <summary>The EPC of the tag that is locked or killed.</summary>
        [ObservableProperty]
        public partial string SelectedEpc { get; set; } = "";

        /// <summary>The access password of the tag that is locked.</summary>
        [ObservableProperty]
        public partial string AccessPassword { get; set; } = "00000000";

        /// <summary>The EPC of the tag that is killed.</summary>
        [ObservableProperty]
        public partial string KillSelectedEpc { get; set; } = "";

        /// <summary>The kill password of the tag that is killed.</summary>
        [ObservableProperty]
        public partial string KillPassword { get; set; } = "00000000";

        /// <summary>The permission of the EPC memory bank.</summary>
        [ObservableProperty]
        public partial string EpcPermission { get; set; } = UnchangedPermissionText;

        /// <summary>The permission of the access password.</summary>
        [ObservableProperty]
        public partial string AccessPasswordPermission { get; set; } = UnchangedPermissionText;

        /// <summary>The permission of the kill password.</summary>
        [ObservableProperty]
        public partial string KillPasswordPermission { get; set; } = UnchangedPermissionText;

        /// <summary>The permission of the TID memory bank.</summary>
        [ObservableProperty]
        public partial string TidPermission { get; set; } = UnchangedPermissionText;

        /// <summary>The permission of the USER memory bank.</summary>
        [ObservableProperty]
        public partial string UserPermission { get; set; } = UnchangedPermissionText;

        /// <summary>PERM_LOCK while the whole tag is permalocked, NOT APPLY otherwise.</summary>
        [ObservableProperty]
        public partial string PermanentLock { get; set; } = PermanentLockTextNotApply;

        /// <summary>
        /// False while the whole tag is permalocked: the per-bank permissions are not applied
        /// then, exactly like the legacy page disabled those buttons.
        /// </summary>
        [ObservableProperty]
        public partial bool AreBankPermissionsEnabled { get; set; } = true;

        /// <summary>The result of the last lock operation.</summary>
        [ObservableProperty]
        public partial string LockStatus { get; set; } = "";

        /// <summary>The result of the last kill operation.</summary>
        [ObservableProperty]
        public partial string KillStatus { get; set; } = "";

        #endregion

        public ViewModelSecurityKill(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            // The selected tag is read at page creation, the same way the legacy InitFromBundle
            // did it. It is read only once so that tab switches do not overwrite the user input.
            if (!_initialized)
            {
                SelectedEpc = GlobalVariable._SELECT_EPC ?? "";
                KillSelectedEpc = SelectedEpc;
                _initialized = true;
            }

            SetEvent(true);
        }

        public void OnDisappearing()
        {
            // The reader is shared by every page, therefore the handlers of this page have to be
            // removed, otherwise they would still receive the events of the next page.
            SetEvent(false);

            try
            {
                GlobalVariable._reader.rfid.StopOperation();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the reader operation error: {ex.Message}");
            }
        }

        #endregion

        #region Event handling

        private void SetEvent(bool onoff)
        {
            GlobalVariable._reader.rfid.ClearEventHandler();

            if (onoff)
            {
                GlobalVariable._reader.rfid.OnAccessCompleted += new EventHandler<CSLibrary.Events.OnAccessCompletedEventArgs>(TagCompletedEvent);
            }
        }

        /// <summary>
        /// Called by the reader when a lock or a kill command has finished.
        /// </summary>
        private void TagCompletedEvent(object sender, CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            // The reader raises the event on its callback thread, the bound properties may only
            // be changed on the UI thread.
            MainThread.BeginInvokeOnMainThread(() =>
            {
                switch (e.access)
                {
                    case CSLibrary.Constants.TagAccess.LOCK:
                        LockStatus = e.success ? "Update Lock Status SUCCESS" : "Update Lock Status FAIL";
                        break;

                    case CSLibrary.Constants.TagAccess.KILL:
                        KillStatus = e.success
                            ? "Kill Tag command sent!"
                            : "Kill Tag command ERROR! errcode = 0x" + GlobalVariable._reader.rfid.LastMacErrorCode.ToString("X4");
                        break;
                }
            });
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Selects the permission of the EPC memory bank.
        /// </summary>
        [RelayCommand]
        private async Task EpcPermissionButtonAsync()
        {
            var answer = await SelectPermissionAsync();

            if (answer != null)
                EpcPermission = answer;
        }

        /// <summary>
        /// Selects the permission of the access password.
        /// </summary>
        [RelayCommand]
        private async Task AccessPasswordPermissionButtonAsync()
        {
            var answer = await SelectPermissionAsync();

            if (answer != null)
                AccessPasswordPermission = answer;
        }

        /// <summary>
        /// Selects the permission of the kill password.
        /// </summary>
        [RelayCommand]
        private async Task KillPasswordPermissionButtonAsync()
        {
            var answer = await SelectPermissionAsync();

            if (answer != null)
                KillPasswordPermission = answer;
        }

        /// <summary>
        /// Selects the permission of the TID memory bank.
        /// </summary>
        [RelayCommand]
        private async Task TidPermissionButtonAsync()
        {
            var answer = await SelectPermissionAsync();

            if (answer != null)
                TidPermission = answer;
        }

        /// <summary>
        /// Selects the permission of the USER memory bank.
        /// </summary>
        [RelayCommand]
        private async Task UserPermissionButtonAsync()
        {
            var answer = await SelectPermissionAsync();

            if (answer != null)
                UserPermission = answer;
        }

        /// <summary>
        /// Switches between the per-bank permissions and the permanent lock of the whole tag.
        /// The per-bank permission buttons are disabled while the whole tag is permalocked.
        /// </summary>
        [RelayCommand]
        private Task PermanentLockButtonAsync()
        {
            var permanentLockApplied = PermanentLock == PermanentLockTextLock;

            PermanentLock = permanentLockApplied ? PermanentLockTextNotApply : PermanentLockTextLock;
            AreBankPermissionsEnabled = permanentLockApplied;

            return Task.CompletedTask;
        }

        /// <summary>
        /// Selects the tag and applies the permissions of the selected banks.
        /// </summary>
        [RelayCommand]
        private async Task ApplySecurityButtonAsync()
        {
            var rfid = GlobalVariable._reader.rfid;

            if (rfid.State != CSLibrary.Constants.RFState.IDLE)
            {
                await _dialogService.ShowToastAsync("Reader is busy now, please try later", ToastLevel.Warning, 2000);
                return;
            }

            if (!TryParseHexPassword(AccessPassword, out var accessPassword))
            {
                await _dialogService.ShowAlertAsync("Invalid access password", "Warning", "OK");
                return;
            }

            try
            {
                var mask = SelectedEpc ?? "";

                rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
                rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(mask);
                rfid.Options.TagSelected.epcMaskOffset = 0;
                rfid.Options.TagSelected.epcMaskLength = (uint)rfid.Options.TagSelected.epcMask.Length * 8;
                rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.DISABLE_ALL;
                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

                rfid.Options.TagLock.accessPassword = accessPassword;
                rfid.Options.TagLock.retryCount = 7;
                rfid.Options.TagLock.flags = CSLibrary.Constants.SelectFlags.SELECT;

                if (PermanentLock == PermanentLockTextLock)
                {
                    rfid.Options.TagLock.permanentLock = true;
                }
                else
                {
                    rfid.Options.TagLock.permanentLock = false;
                    rfid.Options.TagLock.epcMemoryBankPermissions = ParsePermission(EpcPermission);
                    rfid.Options.TagLock.accessPasswordPermissions = ParsePermission(AccessPasswordPermission);
                    rfid.Options.TagLock.killPasswordPermissions = ParsePermission(KillPasswordPermission);
                    rfid.Options.TagLock.tidMemoryBankPermissions = ParsePermission(TidPermission);
                    rfid.Options.TagLock.userMemoryBankPermissions = ParsePermission(UserPermission);
                }

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_LOCK);

                LockStatus = "WAIT";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Apply security error: {ex.Message}");
                await _dialogService.ShowAlertAsync("Something error, please verify value", "Alert", "OK");
            }
        }

        /// <summary>
        /// Selects the tag and sends the kill command.
        /// </summary>
        [RelayCommand]
        private async Task KillTagButtonAsync()
        {
            var rfid = GlobalVariable._reader.rfid;

            if (rfid.State != CSLibrary.Constants.RFState.IDLE)
            {
                await _dialogService.ShowToastAsync("Reader is busy now, please try later", ToastLevel.Warning, 2000);
                return;
            }

            if (!TryParseHexPassword(KillPassword, out var killPassword))
            {
                await _dialogService.ShowAlertAsync("Invalid kill password", "Warning", "OK");
                return;
            }

            try
            {
                var mask = KillSelectedEpc ?? "";

                rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
                rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(mask);
                rfid.Options.TagSelected.epcMaskOffset = 0;
                rfid.Options.TagSelected.epcMaskLength = (uint)rfid.Options.TagSelected.epcMask.Length * 8;
                rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.DISABLE_ALL;
                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

                rfid.Options.TagKill.killPassword = killPassword;
                rfid.Options.TagKill.retryCount = 7;
                rfid.Options.TagKill.flags = CSLibrary.Constants.SelectFlags.SELECT;

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_KILL);

                KillStatus = "WAIT";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Kill tag error: {ex.Message}");
                await _dialogService.ShowAlertAsync("Something error, please verify value", "Alert", "OK");
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Asks the user for the permission of a memory bank.
        /// </summary>
        /// <returns>The selected permission, or null when the user cancelled.</returns>
        private async Task<string?> SelectPermissionAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, PermissionSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return null;

            return answer;
        }

        /// <summary>
        /// Converts the permission text of a button to the value of the library.
        /// </summary>
        private static CSLibrary.Constants.Permission ParsePermission(string text)
        {
            if (Enum.TryParse<CSLibrary.Constants.Permission>(text, out var permission))
                return permission;

            return CSLibrary.Constants.Permission.UNCHANGED;
        }

        /// <summary>
        /// Parses a password that is entered as a hexadecimal number.
        /// </summary>
        private static bool TryParseHexPassword(string? text, out uint password)
        {
            return uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out password);
        }

        #endregion
    }
}
