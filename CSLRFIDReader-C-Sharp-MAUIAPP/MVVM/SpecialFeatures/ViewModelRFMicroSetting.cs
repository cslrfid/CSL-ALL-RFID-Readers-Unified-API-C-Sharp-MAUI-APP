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
    /// View model of the Magnus S2 or S3 IC configuration page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelRFMicroSetting
    ///   class and of the code behind of the legacy PageRFMicroSetting page: the legacy page kept
    ///   the state of the buttons in the page itself, this port keeps it in the view model.
    /// - The configuration of the tag is stored in <see cref="GlobalVariable"/>, the inventory
    ///   pages of the S2 and of the S3 tag read it from there.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelRFMicroSetting : ObservableObject
    {
        /// <summary>The tag types that can be selected.</summary>
        private static readonly string[] TagTypeOptions = { "Magnus S2", "Magnus S3" };

        /// <summary>The power levels that can be selected.</summary>
        private static readonly string[] PowerOptions =
        {
            "Low (16dBm)",
            "Mid (23dBm)",
            "High (30dBm)",
            "Cycle Power by Trigger Button",
            "Follow system Setting",
        };

        /// <summary>The targets that can be selected.</summary>
        private static readonly string[] TargetOptions = { "A", "B", "Toggle A/B" };

        /// <summary>The indicator profiles that can be selected.</summary>
        private static readonly string[] IndicatorsProfileOptions = { "Hot temperature", "Cold temperature", "Moisture detection" };

        /// <summary>The sensor types that can be selected.</summary>
        private static readonly string[] SensorTypeOptions = { "Humidity", "Temperature" };

        /// <summary>The units of the sensor code that can be selected.</summary>
        private static readonly string[] SensorCodeUnitOptions = { "RAW Sensor Code", "Dry / Wet" };

        /// <summary>The units of the temperature that can be selected.</summary>
        private static readonly string[] TemperatureUnitOptions = { "RAW Average", "ºF", "ºC" };

        /// <summary>The lowest value of the OCRSSI of a sensor type.</summary>
        private static readonly int[] MinOCRSSIs = { 0, 5, 10, 10 };

        /// <summary>The highest value of the OCRSSI of a sensor type.</summary>
        private static readonly int[] MaxOCRSSIs = { 21, 28, 21, 21 };

        /// <summary>The comparisons of the threshold that can be selected.</summary>
        private static readonly string[] ThresholdComparisonOptions = { ">", "<" };

        /// <summary>The values of the threshold of an indicator profile.</summary>
        private static readonly int[] ThresholdValueOptions = { 100, -1, 58 };

        /// <summary>The colors of the threshold that can be selected.</summary>
        private static readonly string[] ThresholdColorOptions = { "Red", "Blue" };

        private readonly IMauiDialogService _dialogService;

        /// <summary>The tag type that is selected.</summary>
        [ObservableProperty]
        public partial string TagTypeText { get; set; } = "";

        /// <summary>The power that is selected.</summary>
        [ObservableProperty]
        public partial string PowerText { get; set; } = "";

        /// <summary>The target that is selected.</summary>
        [ObservableProperty]
        public partial string TargetText { get; set; } = "";

        /// <summary>The indicator profile that is selected.</summary>
        [ObservableProperty]
        public partial string IndicatorsProfileText { get; set; } = "";

        /// <summary>The sensor type that is selected.</summary>
        [ObservableProperty]
        public partial string SensorTypeText { get; set; } = "";

        /// <summary>The unit of the sensor that is selected.</summary>
        [ObservableProperty]
        public partial string SensorUnitText { get; set; } = "";

        /// <summary>The lowest value of the OCRSSI.</summary>
        [ObservableProperty]
        public partial string MinOCRSSIText { get; set; } = "";

        /// <summary>The highest value of the OCRSSI.</summary>
        [ObservableProperty]
        public partial string MaxOCRSSIText { get; set; } = "";

        /// <summary>The comparison of the threshold that is selected.</summary>
        [ObservableProperty]
        public partial string ThresholdComparisonText { get; set; } = "";

        /// <summary>The value of the threshold.</summary>
        [ObservableProperty]
        public partial string ThresholdValueText { get; set; } = "";

        /// <summary>The color of the threshold that is selected.</summary>
        [ObservableProperty]
        public partial string ThresholdColorText { get; set; } = "";

        /// <summary>The value of the dry/wet threshold.</summary>
        [ObservableProperty]
        public partial string WetDryThresholdText { get; set; } = "";

        /// <summary>True when the options of the S3 tag are shown, they do not apply to the S2 tag.</summary>
        [ObservableProperty]
        public partial bool S3OptionsVisible { get; set; } = true;

        /// <summary>True when the dry/wet threshold is shown, it only applies to the sensor code.</summary>
        [ObservableProperty]
        public partial bool WetDryThresholdVisible { get; set; }

        public ViewModelRFMicroSetting(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();

            // The page starts on the S3 tag, the same way the legacy page did.
            TagTypeText = TagTypeOptions[1];
            PowerText = PowerOptions[1];
            TargetText = TargetOptions[2];
            WetDryThresholdText = "160";

            SetIndicatorsProfile(0);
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
        /// Selects the type of the tag, the options of the S3 tag are hidden for the S2 tag.
        /// </summary>
        [RelayCommand]
        private async Task SelectTagTypeAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Tag Type", "Cancel", null, TagTypeOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            TagTypeText = answer;

            switch (Array.IndexOf(TagTypeOptions, answer))
            {
                case 0: // S2
                    SetIndicatorsProfile(2);

                    S3OptionsVisible = false;
                    WetDryThresholdText = "13";
                    break;

                case 1: // S3
                    S3OptionsVisible = true;
                    WetDryThresholdText = "160";
                    break;
            }

            UpdateWetDryThresholdVisible();
        }

        /// <summary>
        /// Selects the power of the reader.
        /// </summary>
        [RelayCommand]
        private async Task SelectPowerAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Power", "Cancel", null, PowerOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            PowerText = answer;
        }

        /// <summary>
        /// Selects the target of the reader.
        /// </summary>
        [RelayCommand]
        private async Task SelectTargetAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Target", "Cancel", null, TargetOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            TargetText = answer;
        }

        /// <summary>
        /// Selects the indicator profile of the tag, it applies the sensor type, the unit and the
        /// threshold of the profile.
        /// </summary>
        [RelayCommand]
        private async Task SelectIndicatorsProfileAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Indicators Profile", "Cancel", null, IndicatorsProfileOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            SetIndicatorsProfile((uint)Array.IndexOf(IndicatorsProfileOptions, answer));

            UpdateWetDryThresholdVisible();
        }

        /// <summary>
        /// Selects the type of the sensor of the tag, it applies the OCRSSI and the unit of the
        /// sensor type.
        /// </summary>
        [RelayCommand]
        private async Task SelectSensorTypeAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Sensor Type", "Cancel", null, SensorTypeOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            SetSensorType((uint)Array.IndexOf(SensorTypeOptions, answer));

            UpdateWetDryThresholdVisible();
        }

        /// <summary>
        /// Selects the unit of the sensor, the units that can be selected depend on the type of
        /// the sensor.
        /// </summary>
        [RelayCommand]
        private async Task SelectSensorUnitAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync(
                "Sensor Unit",
                "Cancel",
                null,
                SensorTypeText == SensorTypeOptions[0] ? SensorCodeUnitOptions : TemperatureUnitOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            SensorUnitText = answer;

            UpdateWetDryThresholdVisible();
        }

        /// <summary>
        /// Selects the comparison of the threshold.
        /// </summary>
        [RelayCommand]
        private async Task SelectThresholdComparisonAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Threshold Comparison", "Cancel", null, ThresholdComparisonOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            ThresholdComparisonText = answer;
        }

        /// <summary>
        /// Selects the color of the threshold.
        /// </summary>
        [RelayCommand]
        private async Task SelectThresholdColorAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Threshold Color", "Cancel", null, ThresholdColorOptions);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            ThresholdColorText = answer;
        }

        /// <summary>
        /// Shows the list of the nicknames of the tags, it is a read only page.
        /// </summary>
        [RelayCommand]
        private async Task NicknameButton()
        {
            await PushPageAsync(() => new PageRFMicroNickname());
        }

        /// <summary>
        /// Stores the configuration of the page in <see cref="GlobalVariable"/> and opens the
        /// inventory page of the tag type that is selected.
        /// </summary>
        [RelayCommand]
        private async Task OKButtonClickedAsync()
        {
            SaveSettings();

            switch (GlobalVariable._rfMicro_TagType)
            {
                case 0: // S2
                    await PushPageAsync(() => new PageRFMicronS2Inventory());
                    break;

                case 1: // S3
                    await PushPageAsync(() => new PageRFMicronS3Inventory());
                    break;
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Stores the configuration of the page in <see cref="GlobalVariable"/>, the inventory
        /// pages of the S2 and of the S3 tag read it from there.
        /// </summary>
        private void SaveSettings()
        {
            GlobalVariable._rfMicro_TagType = Array.IndexOf(TagTypeOptions, TagTypeText);
            GlobalVariable._rfMicro_Power = Array.IndexOf(PowerOptions, PowerText);
            GlobalVariable._rfMicro_Target = Array.IndexOf(TargetOptions, TargetText);
            GlobalVariable._rfMicro_SensorType = Array.IndexOf(SensorTypeOptions, SensorTypeText);

            switch (GlobalVariable._rfMicro_SensorType)
            {
                case 0: // Sensor code
                    switch (Array.IndexOf(SensorCodeUnitOptions, SensorUnitText))
                    {
                        case 0: // RAW
                            GlobalVariable._rfMicro_SensorUnit = 1;
                            break;

                        default: // Dry / Wet
                            GlobalVariable._rfMicro_SensorUnit = 4;
                            break;
                    }
                    break;

                default: // Temperature
                    switch (Array.IndexOf(TemperatureUnitOptions, SensorUnitText))
                    {
                        case 0: // Ave Sensor code
                            GlobalVariable._rfMicro_SensorUnit = 0;
                            break;

                        case 1: // Temperature F
                            GlobalVariable._rfMicro_SensorUnit = 2;
                            break;

                        default: // Temperature C
                            GlobalVariable._rfMicro_SensorUnit = 3;
                            break;
                    }
                    break;
            }

            GlobalVariable._rfMicro_minOCRSSI = int.TryParse(MinOCRSSIText, out var minOCRSSI) ? minOCRSSI : 0;
            GlobalVariable._rfMicro_maxOCRSSI = int.TryParse(MaxOCRSSIText, out var maxOCRSSI) ? maxOCRSSI : 0;
            GlobalVariable._rfMicro_thresholdComparison = Array.IndexOf(ThresholdComparisonOptions, ThresholdComparisonText);
            GlobalVariable._rfMicro_thresholdValue = int.TryParse(ThresholdValueText, out var thresholdValue) ? thresholdValue : 0;
            GlobalVariable._rfMicro_thresholdColor = ThresholdColorText;
            GlobalVariable._rfMicro_WetDryThresholdValue = int.TryParse(WetDryThresholdText, out var wetDryThreshold) ? wetDryThreshold : 0;
        }

        /// <summary>
        /// Applies the sensor type, the unit and the threshold of an indicator profile.
        /// </summary>
        private bool SetIndicatorsProfile(uint index)
        {
            switch (index)
            {
                case 0:
                    IndicatorsProfileText = IndicatorsProfileOptions[0];
                    SetSensorType(1);
                    SensorUnitText = TemperatureUnitOptions[1];
                    ThresholdComparisonText = ThresholdComparisonOptions[0];
                    ThresholdValueText = ThresholdValueOptions[0].ToString();
                    ThresholdColorText = ThresholdColorOptions[0];
                    break;

                case 1:
                    IndicatorsProfileText = IndicatorsProfileOptions[1];
                    SetSensorType(1);
                    SensorUnitText = TemperatureUnitOptions[2];
                    ThresholdComparisonText = ThresholdComparisonOptions[1];
                    ThresholdValueText = ThresholdValueOptions[1].ToString();
                    ThresholdColorText = ThresholdColorOptions[1];
                    break;

                case 2:
                    IndicatorsProfileText = IndicatorsProfileOptions[2];
                    SetSensorType(0);
                    SensorUnitText = SensorCodeUnitOptions[1];
                    ThresholdComparisonText = ThresholdComparisonOptions[0];
                    ThresholdValueText = ThresholdValueOptions[2].ToString();
                    ThresholdColorText = ThresholdColorOptions[1];
                    break;

                default:
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Applies the OCRSSI and the unit of a sensor type.
        /// </summary>
        private bool SetSensorType(uint index)
        {
            if (index >= SensorTypeOptions.Length)
                return false;

            SensorTypeText = SensorTypeOptions[index];
            MinOCRSSIText = MinOCRSSIs[index].ToString();
            MaxOCRSSIText = MaxOCRSSIs[index].ToString();

            switch (index)
            {
                case 0:
                    SensorUnitText = SensorCodeUnitOptions[1];
                    break;

                default:
                    SensorUnitText = TemperatureUnitOptions[2];
                    break;
            }

            return true;
        }

        /// <summary>
        /// The dry/wet threshold is only shown when the sensor code is reported as dry or wet.
        /// </summary>
        private void UpdateWetDryThresholdVisible()
        {
            WetDryThresholdVisible =
                Array.IndexOf(SensorTypeOptions, SensorTypeText) == 0 &&
                Array.IndexOf(SensorCodeUnitOptions, SensorUnitText) == 1;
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
