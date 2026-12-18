using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using CSLibrary;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Multi Bank Inventory configuration page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelMultiBankInventorySetting class.
    /// - The switches and the entries of the page bind to the properties of this view model,
    ///   the bank of an extra bank is selected with a action sheet.
    /// - The configuration is stored in <see cref="GlobalVariable._config"/>, the single shared
    ///   reader configuration of the application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelMultiBankInventorySetting : ObservableObject
    {
        /// <summary>The banks that can be selected as the source of an extra bank.</summary>
        private static readonly string[] BankSelectionItems =
        {
            "TID (Bank 2)",
            "User (Bank 3)",
            "Security (Bank 0)",
            "EPC (Bank 1)",
        };

        private readonly IMauiDialogService _dialogService;

        /// <summary>
        /// The location of the name of a bank in the list of the selectable banks, indexed by
        /// the value of the bank.
        /// </summary>
        private readonly int[] bankSelectItemLocationMapping = new int[] { 2, 3, 0, 1 };

        /// <summary>True when the first extra bank is used.</summary>
        [ObservableProperty]
        public partial bool SwitchMultiBank1Enable { get; set; }

        /// <summary>The offset of the first extra bank.</summary>
        [ObservableProperty]
        public partial string EntryOffset1 { get; set; } = "";

        /// <summary>The number of words of the first extra bank.</summary>
        [ObservableProperty]
        public partial string EntryCount1 { get; set; } = "";

        /// <summary>True when the second extra bank is used.</summary>
        [ObservableProperty]
        public partial bool SwitchMultiBank2Enable { get; set; }

        /// <summary>The offset of the second extra bank.</summary>
        [ObservableProperty]
        public partial string EntryOffset2 { get; set; } = "";

        /// <summary>The number of words of the second extra bank.</summary>
        [ObservableProperty]
        public partial string EntryCount2 { get; set; } = "";

        /// <summary>The name of the bank that the first extra bank reads from.</summary>
        [ObservableProperty]
        public partial string EntryBank1 { get; set; } = "";

        /// <summary>The name of the bank that the second extra bank reads from.</summary>
        [ObservableProperty]
        public partial string EntryBank2 { get; set; } = "";

        public ViewModelMultiBankInventorySetting(IMauiDialogService dialogService)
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
        /// Selects the bank that the first extra bank reads from, the bank is chosen with an
        /// action sheet.
        /// </summary>
        [RelayCommand]
        private async Task SelectBank1Async()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, BankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            EntryBank1 = answer;

            try
            {
                GlobalVariable._config.RFID_MBI_MultiBank1 = (CSLibrary.Constants.MemoryBank)UInt16.Parse(answer.Substring(answer.Length - 2, 1));
            }
            catch (Exception)
            {
                // The answer is not a bank name, it is ignored.
            }
        }

        /// <summary>
        /// Selects the bank that the second extra bank reads from, the bank is chosen with an
        /// action sheet.
        /// </summary>
        [RelayCommand]
        private async Task SelectBank2Async()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, BankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            EntryBank2 = answer;

            try
            {
                GlobalVariable._config.RFID_MBI_MultiBank2 = (CSLibrary.Constants.MemoryBank)UInt16.Parse(answer.Substring(answer.Length - 2, 1));
            }
            catch (Exception)
            {
                // The answer is not a bank name, it is ignored.
            }
        }

        /// <summary>
        /// Applies the configuration of the page to the shared reader configuration and saves it,
        /// then returns to the Multi Bank Inventory page.
        /// </summary>
        [RelayCommand]
        private async Task OKButtonClicked()
        {
            SaveConfig();

            await PushPageAsync(() => new PageMultiBankInventory());
        }

        #endregion

        #region Helper Methods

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

        /// <summary>
        /// Copies the values of the switches and the entries of the page into the shared reader
        /// configuration and saves the configuration.
        /// </summary>
        private void SaveConfig()
        {
            GlobalVariable._config.RFID_MBI_MultiBank1Enable = SwitchMultiBank1Enable;
            GlobalVariable._config.RFID_MBI_MultiBank1Offset = UInt16.TryParse(EntryOffset1, out var offset1) ? offset1 : (UInt16)0;
            GlobalVariable._config.RFID_MBI_MultiBank1Count = UInt16.TryParse(EntryCount1, out var count1) ? count1 : (UInt16)0;

            GlobalVariable._config.RFID_MBI_MultiBank2Enable = SwitchMultiBank2Enable;
            GlobalVariable._config.RFID_MBI_MultiBank2Offset = UInt16.TryParse(EntryOffset2, out var offset2) ? offset2 : (UInt16)0;
            GlobalVariable._config.RFID_MBI_MultiBank2Count = UInt16.TryParse(EntryCount2, out var count2) ? count2 : (UInt16)0;

            GlobalVariable._config?.Save();
        }

        /// <summary>
        /// Copies the values of the page into the shared reader configuration.
        /// </summary>
        private void LoadSettings()
        {
            SwitchMultiBank1Enable = GlobalVariable._config.RFID_MBI_MultiBank1Enable;
            EntryOffset1 = GlobalVariable._config.RFID_MBI_MultiBank1Offset.ToString();
            EntryCount1 = GlobalVariable._config.RFID_MBI_MultiBank1Count.ToString();
            SwitchMultiBank2Enable = GlobalVariable._config.RFID_MBI_MultiBank2Enable;
            EntryOffset2 = GlobalVariable._config.RFID_MBI_MultiBank2Offset.ToString();
            EntryCount2 = GlobalVariable._config.RFID_MBI_MultiBank2Count.ToString();

            EntryBank1 = GetBankName(GlobalVariable._config.RFID_MBI_MultiBank1);
            EntryBank2 = GetBankName(GlobalVariable._config.RFID_MBI_MultiBank2);
        }

        /// <summary>
        /// Returns the name of a bank from its value.
        /// </summary>
        private string GetBankName(CSLibrary.Constants.MemoryBank bank)
        {
            return BankSelectionItems[bankSelectItemLocationMapping[(int)bank]];
        }

        #endregion
    }
}
