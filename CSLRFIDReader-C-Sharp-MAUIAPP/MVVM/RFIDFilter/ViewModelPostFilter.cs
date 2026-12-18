using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the post filter tab.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms PagePostFilter code behind, which
    ///   used BleMvxApplication._POSTFILTER_*. The same state lives in GlobalVariable here.
    /// - The legacy PageFilter kept this tab commented out, therefore the values are editable
    ///   but the page is not shown by <see cref="Views.PageFilter"/>.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelPostFilter : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;
        private readonly IAudioManager _audioManager;

        #region Properties

        /// <summary>The mask that is compared against the EPC of an inventoried tag.</summary>
        [ObservableProperty]
        public partial string MaskData { get; set; } = "";

        /// <summary>The offset in bits of the mask.</summary>
        [ObservableProperty]
        public partial string MaskOffset { get; set; } = "0";

        /// <summary>True when a tag that does not match the mask is reported instead.</summary>
        [ObservableProperty]
        public partial bool MaskMatchNot { get; set; }

        /// <summary>True when the post filter is applied by the inventory.</summary>
        [ObservableProperty]
        public partial bool EnableFilter { get; set; }

        #endregion

        public ViewModelPostFilter(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Lifecycle

        /// <summary>
        /// Loads the post filter state of the application into the page.
        /// </summary>
        public void OnAppearing()
        {
            MaskData = GlobalVariable._POSTFILTER_MASK_EPC ?? "";
            MaskOffset = GlobalVariable._POSTFILTER_MASK_Offset.ToString();
            MaskMatchNot = GlobalVariable._POSTFILTER_MASK_MatchNot;
            EnableFilter = GlobalVariable._POSTFILTER_MASK_Enable;
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Stores the post filter in the application state, the same way the legacy page did.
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

            GlobalVariable._POSTFILTER_MASK_EPC = MaskData ?? "";
            GlobalVariable._POSTFILTER_MASK_Offset = offset;
            GlobalVariable._POSTFILTER_MASK_MatchNot = MaskMatchNot;
            GlobalVariable._POSTFILTER_MASK_Enable = EnableFilter;

            // The legacy page called BleMvxApplication.SaveConfig() after it stored the values.
            GlobalVariable._config?.Save();
        }

        #endregion
    }
}
