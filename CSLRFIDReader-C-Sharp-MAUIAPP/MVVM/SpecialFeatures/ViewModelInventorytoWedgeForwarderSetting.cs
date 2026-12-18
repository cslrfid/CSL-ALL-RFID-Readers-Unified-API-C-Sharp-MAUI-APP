using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Java Wedge Forwarder configuration page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelInventorytoWedgeForwarderSetting class and of the code behind of the legacy
    ///   PageInventorytoWedgeForwarderSetting page: the legacy page kept the state of the entries
    ///   in the page itself, this port keeps it in the view model.
    /// - The configuration of the forwarder is stored in <see cref="GlobalVariable"/>, the
    ///   inventory page of the forwarder reads it from there.
    /// - The legacy page showed a hint about the battery usage of Android through a platform
    ///   service, that service does not exist in MAUI, therefore the hint is not ported.
    /// </summary>
    public partial class ViewModelInventorytoWedgeForwarderSetting : ObservableObject
    {
        /// <summary>The duplicate filters that the CS710S reader supports.</summary>
        private static readonly string[] DuplicateFilterOptionsCs710 =
        {
            "0. Send Unique Tag only once \n (until buffer cleared)",
            "1. Send All Tags received",
            "2. Send unique tags using \n duplicate eliminate window",
        };

        /// <summary>The duplicate filters that the CS108 reader supports.</summary>
        private static readonly string[] DuplicateFilterOptionsCs108 =
        {
            "0. Send Unique Tag only once \n (until buffer cleared)",
            "1. Send All Tags received",
        };

        private readonly IMauiDialogService _dialogService;

        /// <summary>The IP address of the wedge forwarder.</summary>
        [ObservableProperty]
        public partial string EntryIPText { get; set; } = "";

        /// <summary>The port of the wedge forwarder.</summary>
        [ObservableProperty]
        public partial string EntryPortText { get; set; } = "";

        /// <summary>The duplicate filter that is selected.</summary>
        [ObservableProperty]
        public partial string DuplicateFilterText { get; set; } = "";

        /// <summary>The duplicate eliminate window of the reader.</summary>
        [ObservableProperty]
        public partial string RollingWindowsText { get; set; } = "";

        /// <summary>True when the duplicate eliminate window applies to the selected filter.</summary>
        [ObservableProperty]
        public partial bool RollingWindowsVisible { get; set; }

        public ViewModelInventorytoWedgeForwarderSetting(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();

            LoadSettings();
        }

        #region Lifecycle

        public void OnAppearing()
        {
        }

        public void OnDisappearing()
        {
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Selects the duplicate filter of the forwarder, the options depend on the model of the
        /// reader.
        /// </summary>
        [RelayCommand]
        private async Task SelectDuplicateFilterAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync(
                "Duplicate Filter",
                "Cancel",
                null,
                GlobalVariable._reader.rfid.GetModel() == CSLibrary.RFIDDEVICE.MODEL.CS710S ? DuplicateFilterOptionsCs710 : DuplicateFilterOptionsCs108);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            DuplicateFilterText = answer;

            UpdateRollingWindowsVisible();
        }

        /// <summary>
        /// Stores the configuration of the page in <see cref="GlobalVariable"/> and opens the
        /// inventory page of the forwarder.
        /// </summary>
        [RelayCommand]
        private async Task OKButtonClickedAsync()
        {
            SaveSettings();

            await PushPageAsync(() => new PageInventorytoWedgeForwarder());
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Copies the values of the page into the shared configuration of the forwarder.
        /// </summary>
        private void LoadSettings()
        {
            EntryIPText = GlobalVariable._WedgeIP;
            EntryPortText = GlobalVariable._WedgePort.ToString();
            RollingWindowsText = GlobalVariable._WedgeRollingWindows.ToString();

            // The legacy page started with a filter that the model of the reader supports.
            DuplicateFilterText = (GlobalVariable._reader.rfid.GetModel() == CSLibrary.RFIDDEVICE.MODEL.CS108)
                ? DuplicateFilterOptionsCs710[1]
                : DuplicateFilterOptionsCs710[2];

            UpdateRollingWindowsVisible();
        }

        /// <summary>
        /// Stores the configuration of the page in <see cref="GlobalVariable"/>, the inventory
        /// page of the forwarder reads it from there.
        /// </summary>
        private void SaveSettings()
        {
            GlobalVariable._WedgeIP = EntryIPText;

            if (int.TryParse(EntryPortText, out var port))
                GlobalVariable._WedgePort = port;

            if (DuplicateFilterText.Length > 0 && int.TryParse(DuplicateFilterText.Substring(0, 1), out var duplicateFilter))
                GlobalVariable._WedgeDuplicateFilter = duplicateFilter;

            if (int.TryParse(RollingWindowsText, out var rollingWindows))
                GlobalVariable._WedgeRollingWindows = rollingWindows;
        }

        /// <summary>
        /// The duplicate eliminate window is only shown when the selected filter uses it.
        /// </summary>
        private void UpdateRollingWindowsVisible()
        {
            try
            {
                RollingWindowsVisible = DuplicateFilterText.Substring(0, 1) == "2";
            }
            catch (Exception ex)
            {
                // Handle the visibility of the rolling windows error
                System.Diagnostics.Debug.WriteLine($"Rolling windows visibility error: {ex.Message}");
            }
        }

        /// <summary>
        /// Pushes a page on the navigation stack of the application.
        /// </summary>
        private async Task PushPageAsync(Func<Page> pageFactory)
        {
            try
            {
                await AppNavigation.PushAsync(pageFactory());
            }
            catch (Exception ex)
            {
                // Handle navigation error
                System.Diagnostics.Debug.WriteLine($"Navigation error: {ex.Message}");
            }
        }

        #endregion
    }
}
