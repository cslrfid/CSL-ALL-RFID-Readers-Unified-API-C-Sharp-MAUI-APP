using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the RSSI filter tab.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PageRSSIFilter code behind, which
    ///   used BleMvxApplication._RSSIFILTER_*. The same state lives in GlobalVariable here.
    /// - The threshold is stored in dBm. When the reader displays the RSSI in dBuV
    ///   (CONFIG.RFID_DBm is false) the value is converted to dBuV for the page and back to
    ///   dBm when it is saved, exactly the same way the legacy page did it.
    /// - The order of the captions matches the order of the CSLibrary2026 enumerations
    ///   RSSIFILTERTYPE (DISABLE, RSSI) and RSSIFILTEROPTION (DISABLE, LESSOREQUAL,
    ///   GREATEROREQUAL).
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelRSSIFilter : ObservableObject
    {
        /// <summary>The selections of the filter type, indexed by RSSIFILTERTYPE.</summary>
        private static readonly string[] FilterTypeItems =
        {
            "Disable",
            "Enable RSSI Filter"
        };

        /// <summary>The selections of the comparison option, indexed by RSSIFILTEROPTION.</summary>
        private static readonly string[] FilterOptionItems =
        {
            "Disable",
            "Less than or Equal",
            "Greater than or Equal"
        };

        private readonly IMauiDialogService _dialogService;
        private readonly IAudioManager _audioManager;

        #region Properties

        /// <summary>The caption of the selected filter type.</summary>
        [ObservableProperty]
        public partial string FilterTypeText { get; set; } = FilterTypeItems[0];

        /// <summary>The caption of the selected comparison option.</summary>
        [ObservableProperty]
        public partial string FilterOptionText { get; set; } = FilterOptionItems[2];

        /// <summary>The caption of the threshold entry, dBm or dBV.</summary>
        [ObservableProperty]
        public partial string ThresholdLabel { get; set; } = "Threshold(dBm)";

        /// <summary>The threshold in the unit of <see cref="ThresholdLabel"/>.</summary>
        [ObservableProperty]
        public partial string ThresholdText { get; set; } = "0.00";

        #endregion

        public ViewModelRSSIFilter(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Lifecycle

        /// <summary>
        /// Loads the RSSI filter state of the application into the page.
        /// </summary>
        public void OnAppearing()
        {
            var type = (uint)GlobalVariable._RSSIFILTER_Type;
            FilterTypeText = type < FilterTypeItems.Length ? FilterTypeItems[type] : FilterTypeItems[0];

            var option = (uint)GlobalVariable._RSSIFILTER_Option;
            FilterOptionText = option < FilterOptionItems.Length ? FilterOptionItems[option] : FilterOptionItems[0];

            var config = GlobalVariable._config;

            if (config == null || config.RFID_DBm)
            {
                ThresholdLabel = "Threshold(dBm)";
                ThresholdText = GlobalVariable._RSSIFILTER_Threshold_dBm.ToString("F2");
            }
            else
            {
                ThresholdLabel = "Threshold(dBV)";
                ThresholdText = CSLibrary.Tools.dBConverion.dBm2dBuV(GlobalVariable._RSSIFILTER_Threshold_dBm).ToString("F2");
            }
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Selects the RSSI filter type.
        /// </summary>
        [RelayCommand]
        private async Task SelectFilterTypeAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, FilterTypeItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            FilterTypeText = answer;
        }

        /// <summary>
        /// Selects the comparison option of the RSSI filter.
        /// </summary>
        [RelayCommand]
        private async Task SelectFilterOptionAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, FilterOptionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            FilterOptionText = answer;
        }

        /// <summary>
        /// Stores the RSSI filter in the application state, the same way the legacy page did.
        /// </summary>
        [RelayCommand]
        private async Task SaveAsync()
        {
            if (!double.TryParse(ThresholdText, out var threshold))
            {
                await _dialogService.ShowAlertAsync("Invalid threshold value", "Warning", "OK");
                return;
            }

            // The legacy page played a confirmation beep before it stored the values.
            await SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEPHIGH);

            var typeIndex = Array.IndexOf(FilterTypeItems, FilterTypeText);

            if (typeIndex >= 0)
                GlobalVariable._RSSIFILTER_Type = (CSLibrary.Constants.RSSIFILTERTYPE)typeIndex;

            var optionIndex = Array.IndexOf(FilterOptionItems, FilterOptionText);

            if (optionIndex >= 0)
                GlobalVariable._RSSIFILTER_Option = (CSLibrary.Constants.RSSIFILTEROPTION)optionIndex;

            var config = GlobalVariable._config;

            if (config == null || config.RFID_DBm)
                GlobalVariable._RSSIFILTER_Threshold_dBm = threshold;
            else
                GlobalVariable._RSSIFILTER_Threshold_dBm = CSLibrary.Tools.dBConverion.dBuV2dBm(threshold);

            // The legacy page called BleMvxApplication.SaveConfig() after it stored the values.
            config?.Save();
        }

        #endregion
    }
}
