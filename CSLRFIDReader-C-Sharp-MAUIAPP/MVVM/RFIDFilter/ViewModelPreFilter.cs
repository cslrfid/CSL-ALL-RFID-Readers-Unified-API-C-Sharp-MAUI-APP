using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the pre filter tab.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PagePreFilter code behind, which
    ///   used BleMvxApplication._PREFILTER_*. The same state lives in GlobalVariable here.
    /// - The values are not persisted in CONFIG, they are reset by the main menu when a reader
    ///   is connected, exactly the same way the legacy application did it.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelPreFilter : ObservableObject
    {
        /// <summary>The banks that can be selected as the source of the pre filter mask.</summary>
        private static readonly string[] BankSelectionItems =
        {
            "Security (Bank 0)",
            "EPC (Bank 1)",
            "TID (Bank 2)",
            "User (Bank 3)"
        };

        private readonly IMauiDialogService _dialogService;
        private readonly IAudioManager _audioManager;

        #region Properties

        /// <summary>The mask that is applied before the inventory starts.</summary>
        [ObservableProperty]
        public partial string MaskData { get; set; } = "";

        /// <summary>The offset in bits of the mask.</summary>
        [ObservableProperty]
        public partial string MaskOffset { get; set; } = "0";

        /// <summary>The bank that the mask is taken from.</summary>
        [ObservableProperty]
        public partial string BankText { get; set; } = BankSelectionItems[1];

        /// <summary>True when the pre filter is applied by the inventory.</summary>
        [ObservableProperty]
        public partial bool EnableFilter { get; set; }

        #endregion

        public ViewModelPreFilter(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Lifecycle

        /// <summary>
        /// Loads the pre filter state of the application into the page.
        /// </summary>
        public void OnAppearing()
        {
            MaskData = GlobalVariable._PREFILTER_MASK_EPC ?? "";
            MaskOffset = GlobalVariable._PREFILTER_MASK_Offset.ToString();

            var bank = GlobalVariable._PREFILTER_Bank;

            if (bank < 0 || bank >= BankSelectionItems.Length)
                bank = 1;

            BankText = BankSelectionItems[bank];
            EnableFilter = GlobalVariable._PREFILTER_Enable;
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Selects the bank that the mask is taken from.
        /// </summary>
        [RelayCommand]
        private async Task SelectBankAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, BankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            BankText = answer;
        }

        /// <summary>
        /// Stores the pre filter in the application state, the same way the legacy page did.
        /// </summary>
        [RelayCommand]
        private async Task SaveAsync()
        {
            if (!uint.TryParse(MaskOffset, out var offset))
            {
                await _dialogService.ShowAlertAsync("Invalid mask offset value", "Warning", "OK");
                return;
            }

            // The legacy page played a confirmation beep before it stored the values.
            await SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEPHIGH);

            var bank = Array.IndexOf(BankSelectionItems, BankText);

            if (bank < 0)
                bank = 1;

            GlobalVariable._PREFILTER_MASK_EPC = MaskData ?? "";
            GlobalVariable._PREFILTER_MASK_Offset = offset;
            GlobalVariable._PREFILTER_Bank = bank;
            GlobalVariable._PREFILTER_Enable = EnableFilter;

            // The legacy page called BleMvxApplication.SaveConfig() after it stored the values.
            GlobalVariable._config?.Save();
        }

        #endregion
    }
}
