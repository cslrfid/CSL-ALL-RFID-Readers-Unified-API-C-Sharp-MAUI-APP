using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the LED tag Geiger page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelLEDTagWithGeiger
    ///   class (the EL-N2ESL CS6861 tag) and of the legacy ViewModelLEDKilowayTagWithGeiger class
    ///   (the Kiloway KX2005X-BL tag). The two legacy classes only differ by the bank that
    ///   switches the LED on, therefore this port handles both tags with the
    ///   <see cref="LEDTagKind"/> of the constructor.
    /// - The page searches the tag of the mask with the power of the user and beeps faster when
    ///   the tag is closer to the reader.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler is
    ///   marshalled to the UI thread before any bound property is changed.
    /// </summary>
    public partial class ViewModelLEDTagWithGeiger : ObservableObject
    {
        /// <summary>The interval of the beep timer, the same rate as the legacy page used.</summary>
        private const int BeepIntervalMilliseconds = 50;

        /// <summary>The highest power that the reader accepts.</summary>
        private const uint MaxPower = 300;

        /// <summary>The banks that can be selected as the source of the selection mask.</summary>
        private static readonly string[] BankSelectionItems =
        {
            "Security (Bank 0)",
            "EPC (Bank 1)",
            "TID (Bank 2)",
            "User (Bank 3)",
        };

        private readonly IMauiDialogService _dialogService;

        private readonly IAudioManager _audioManager;

        /// <summary>The kind of the LED tag of the page.</summary>
        private readonly LEDTagKind _kind;

        /// <summary>True while the search is running.</summary>
        private bool _startInventory;

        /// <summary>True while the button of the reader is held down.</summary>
        private bool _keyDown;

        /// <summary>The number of beeps that were played for the current tag.</summary>
        private int _beepSoundCount;

        /// <summary>The number of ticks that passed without a tag.</summary>
        private int _noTagCount;

        /// <summary>The signal strength of the last tag in dBuV, it drives the beeps.</summary>
        private int _rssiBuV;

        /// <summary>The power of the antenna.</summary>
        private uint _power = MaxPower;

        /// <summary>The threshold of the beep, it depends on the unit of the reader.</summary>
        private int _threshold;

        /// <summary>The timer that plays the beeps of the search.</summary>
        private Timer? _beepTimer;

        /// <summary>The caption of the start/stop button.</summary>
        [ObservableProperty]
        public partial string StartGeigerButtonText { get; set; } = "Start";

        /// <summary>The mask that selects the tag that is searched.</summary>
        [ObservableProperty]
        public partial string EntryEPC { get; set; } = "";

        /// <summary>The power of the antenna, the reader accepts 0 to 300.</summary>
        [ObservableProperty]
        public partial string PowerText { get; set; } = "300";

        /// <summary>The threshold of the beep of the tag.</summary>
        [ObservableProperty]
        public partial string LabelThresholdValueText { get; set; } = "0";

        /// <summary>The signal strength of the tag that was read last.</summary>
        [ObservableProperty]
        public partial string RssiStart { get; set; } = "RSSI";

        /// <summary>The progress of the signal strength bar.</summary>
        [ObservableProperty]
        public partial double ProgressbarRSSIValue { get; set; }

        /// <summary>The caption of the threshold, it shows the unit of the reader.</summary>
        [ObservableProperty]
        public partial string ThresholdLabel { get; set; } = "Threshold";

        /// <summary>The bank that the selection mask is taken from.</summary>
        [ObservableProperty]
        public partial string BankText { get; set; } = "TID (Bank 2)";

        /// <summary>
        /// The lowest value of the threshold slider, it depends on the unit of the reader.
        /// </summary>
        public double ThresholdMinimum { get; private set; } = -90;

        /// <summary>
        /// The highest value of the threshold slider, it depends on the unit of the reader.
        /// </summary>
        public double ThresholdMaximum { get; private set; } = -10;

        /// <summary>
        /// The value of the threshold slider. The code behind of the page assigns it to the
        /// slider, because the value of a slider is clamped to its range: the range has to be in
        /// place before the value is assigned.
        /// </summary>
        public double ThresholdValue { get; private set; } = -47;

        /// <summary>
        /// The progress of the signal strength bar, it is a value between 0 and 1.
        /// </summary>
        public double RssiProgress
        {
            get
            {
                var range = ThresholdMaximum - ThresholdMinimum;

                if (range <= 0)
                    return 0;

                return Math.Clamp((ProgressbarRSSIValue - ThresholdMinimum) / range, 0, 1);
            }
        }

        public ViewModelLEDTagWithGeiger(IMauiDialogService dialogService, IAudioManager audioManager, LEDTagKind kind)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
            _kind = kind;

            EntryEPC = GlobalVariable._SELECT_TID ?? "";

            // The legacy page started with the TID bank, the same way it did.
            GlobalVariable._geiger_Bank = 2;
            BankText = BankSelectionItems[2];

            _threshold = GlobalVariable._config.RFID_DBm ? -47 : 60;

            LabelThresholdValueText = _threshold.ToString();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            UpdateThreshold();

            SetEvent(true);

            InventorySetting();
        }

        public void OnDisappearing()
        {
            // The search is stopped when the page is left, the same way the legacy page did.
            StopGeiger();

            SetEvent(false);
        }

        #endregion

        #region Event handling

        private void SetEvent(bool enable)
        {
            // The reader is shared by every page, therefore the handlers of this page have to be
            // removed, otherwise they would still receive the events of the next page.
            GlobalVariable._reader.rfid.ClearEventHandler();
            GlobalVariable._reader.notification.ClearEventHandler();

            if (enable)
            {
                GlobalVariable._reader.rfid.OnAsyncCallback += new EventHandler<CSLibrary.Events.OnAsyncCallbackEventArgs>(TagSearchOneEvent);
                GlobalVariable._reader.notification.OnKeyEvent += new EventHandler<CSLibrary.Notification.HotKeyEventArgs>(HotKeys_OnKeyEvent);
            }
        }

        /// <summary>
        /// Applies the settings of the search to the reader.
        /// </summary>
        private void InventorySetting()
        {
            var rfid = GlobalVariable._reader.rfid;
            var config = GlobalVariable._config;

            try
            {
                // Cancel old setting
                rfid.CancelAllSelectCriteria();
                rfid.SetPowerSequencing(0);

                // Set Geiger parameters
                rfid.SetTagDelayTime(0);
                rfid.SetIntraPacketDelayTime(0);
                rfid.SetDuplicateEliminationRollingWindow(0);
                rfid.SetInventoryDuration(0);

                config.RFID_FixedQParms.qValue = 0;
                config.RFID_FixedQParms.toggleTarget = 1;
                rfid.SetFixedQParms(config.RFID_FixedQParms);

                rfid.SetCurrentSingulationAlgorithm(CSLibrary.Constants.SingulationAlgorithm.FIXEDQ);
                rfid.SetRSSIFilter(CSLibrary.Constants.RSSIFILTERTYPE.DISABLE);

                switch (rfid.GetModel())
                {
                    case CSLibrary.RFIDDEVICE.MODEL.CS710S:
                        if (rfid.GetCountry() == 1)
                            rfid.SetCurrentLinkProfile(241);
                        else
                            rfid.SetCurrentLinkProfile(244);
                        break;

                    default:
                        rfid.SetCurrentLinkProfile(config.RFID_Profile);
                        break;
                }

                rfid.SetOperationMode(CSLibrary.Constants.RadioOperationMode.CONTINUOUS);
                rfid.SetTagGroup(CSLibrary.Constants.Selected.ASSERTED, CSLibrary.Constants.Session.S0, CSLibrary.Constants.SessionTarget.A);

                // Multi bank inventory
                rfid.Options.TagRanging.flags = CSLibrary.Constants.SelectFlags.SELECT;
                rfid.Options.TagRanging.compactmode = false;
                rfid.Options.TagRanging.focus = false;

                rfid.Options.TagRanging.multibanks = 1;

                if (_kind == LEDTagKind.KILOWAY)
                {
                    rfid.Options.TagRanging.bank1 = CSLibrary.Constants.MemoryBank.BANK0;
                    rfid.Options.TagRanging.offset1 = 4;
                }
                else
                {
                    rfid.Options.TagRanging.bank1 = CSLibrary.Constants.MemoryBank.USER;
                    rfid.Options.TagRanging.offset1 = 112;
                }

                rfid.Options.TagRanging.count1 = 1;
            }
            catch (Exception ex)
            {
                // Handle inventory setting error
                System.Diagnostics.Debug.WriteLine($"Inventory setting error: {ex.Message}");
            }
        }

        /// <summary>
        /// Called by the reader when a tag was read.
        /// </summary>
        private void TagSearchOneEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
        {
            switch (e.type)
            {
                case CSLibrary.Constants.CallbackType.TAG_RANGING:
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        _rssiBuV = (int)Math.Round(e.info.rssi);
                        _noTagCount = 0;

                        if (GlobalVariable._config.RFID_DBm)
                            ProgressbarRSSIValue = e.info.rssidBm;
                        else
                            ProgressbarRSSIValue = e.info.rssi;

                        RssiStart = ((int)Math.Round(ProgressbarRSSIValue)).ToString();

                        OnPropertyChanged(nameof(RssiProgress));
                    });
                    break;
            }
        }

        /// <summary>
        /// Called when the button of the reader is pressed, it starts and stops the search.
        /// </summary>
        private void HotKeys_OnKeyEvent(object sender, CSLibrary.Notification.HotKeyEventArgs e)
        {
            if (e.KeyCode == CSLibrary.Notification.Key.BUTTON)
            {
                if (e.KeyDown)
                {
                    if (!_keyDown)
                        StartGeiger();

                    _keyDown = true;
                }
                else
                {
                    if (_keyDown)
                        StopGeiger();

                    _keyDown = false;
                }
            }
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Starts the search, or stops it when it is already running.
        /// </summary>
        [RelayCommand]
        private void StartGeigerButton()
        {
            if (!_startInventory)
                StartGeiger();
            else
                StopGeiger();
        }

        /// <summary>
        /// Selects the bank that the selection mask is taken from.
        /// </summary>
        [RelayCommand]
        private async Task SelectBankAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, BankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            if (BankText == answer)
                return;

            BankText = answer;

            GlobalVariable._geiger_Bank = int.Parse(answer.Substring(answer.Length - 2, 1));

            switch (GlobalVariable._geiger_Bank)
            {
                case 1: // EPC
                    EntryEPC = GlobalVariable._SELECT_EPC ?? "";
                    break;

                case 2: // TID
                    EntryEPC = GlobalVariable._SELECT_TID ?? "";
                    break;
            }
        }

        #endregion

        #region Entry validation

        /// <summary>
        /// Checks the power when the entry loses the focus. The reader only accepts a power
        /// between 0 and 300, every other value is rejected.
        /// It is called by the code behind of the page, because MAUI has no command equivalent
        /// for the unfocused event of an entry.
        /// </summary>
        public async Task OnPowerUnfocusedAsync()
        {
            if (uint.TryParse(PowerText, out var value) && value <= MaxPower)
            {
                _power = value;
                PowerText = value.ToString();
                return;
            }

            await _dialogService.ShowAlertAsync("Value not valid!!!", "", "OK");

            _power = MaxPower;
            PowerText = MaxPower.ToString();
        }

        /// <summary>
        /// Takes over the value of the threshold entry.
        /// It is called by the code behind of the page, because MAUI has no command equivalent for
        /// the unfocused event of an entry.
        /// </summary>
        public void OnThresholdUnfocused()
        {
            if (int.TryParse(LabelThresholdValueText, out var value))
                _threshold = value;
            else
                LabelThresholdValueText = _threshold.ToString();
        }

        /// <summary>
        /// Takes over the value of the threshold slider.
        /// It is called by the code behind of the page, because MAUI has no command equivalent for
        /// the value changed event of a slider.
        /// </summary>
        public void OnThresholdChanged(double value)
        {
            _threshold = (int)value;

            LabelThresholdValueText = _threshold.ToString();
        }

        /// <summary>
        /// Sets the range of the threshold slider and the threshold itself, they depend on the
        /// unit that the reader uses for its signal strength.
        /// </summary>
        private void UpdateThreshold()
        {
            if (GlobalVariable._config.RFID_DBm)
            {
                ThresholdMinimum = -90;
                ThresholdMaximum = -10;
                ThresholdValue = -47;
                ThresholdLabel = "Threshold dBm";
            }
            else
            {
                ThresholdMinimum = 17;
                ThresholdMaximum = 97;
                ThresholdValue = 60;
                ThresholdLabel = "Threshold dBuV";
            }

            _threshold = (int)ThresholdValue;

            LabelThresholdValueText = _threshold.ToString();
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Starts the search: the reader selects the tag of the mask and reports its signal
        /// strength, the beeps follow the signal strength.
        /// </summary>
        private void StartGeiger()
        {
            if (_startInventory)
                return;

            var rfid = GlobalVariable._reader.rfid;

            // The power of the entry is taken over when the entry loses the focus. It is read
            // again here, so that a power that was typed but not confirmed is used as well.
            if (uint.TryParse(PowerText, out var power) && power <= MaxPower)
                _power = power;

            try
            {
                rfid.SetPowerLevel(_power);

                rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;

                var mask = EntryEPC ?? "";

                if (GlobalVariable._geiger_Bank == 1) // if EPC
                {
                    var epcMask = new CSLibrary.Structures.S_MASK(mask);

                    rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
                    rfid.Options.TagSelected.epcMask = epcMask;
                    rfid.Options.TagSelected.epcMaskOffset = 0;
                    rfid.Options.TagSelected.epcMaskLength = (uint)epcMask.Length * 8;
                }
                else
                {
                    var bankMask = CSLibrary.Tools.Hex.ToBytes(mask);

                    rfid.Options.TagSelected.bank = (CSLibrary.Constants.MemoryBank)GlobalVariable._geiger_Bank;
                    rfid.Options.TagSelected.Mask = bankMask;
                    rfid.Options.TagSelected.MaskOffset = 0;
                    rfid.Options.TagSelected.MaskLength = (uint)bankMask.Length * 8;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Setting the selection mask error: {ex.Message}");

                _ = _dialogService.ShowAlertAsync("The selection mask is not valid", "Warning", "OK");

                return;
            }

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_RANGING);

            _startInventory = true;

            StartGeigerButtonText = "Stop";

            _beepSoundCount = 0;
            _noTagCount = 0;

            StartBeepTimer();
        }

        /// <summary>
        /// Stops the search and the beeps.
        /// </summary>
        private void StopGeiger()
        {
            _startInventory = false;

            StartGeigerButtonText = "Start";

            try
            {
                GlobalVariable._reader.rfid.StopOperation();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the reader operation error: {ex.Message}");
            }

            StopBeepTimer();

            SoundPlayer.StopAll();
        }

        /// <summary>
        /// Starts the timer that plays the beeps of the search.
        /// </summary>
        private void StartBeepTimer()
        {
            StopBeepTimer();

            _beepTimer = new Timer(_ => MainThread.BeginInvokeOnMainThread(() => _ = OnBeepTickAsync()), null, 0, BeepIntervalMilliseconds);
        }

        /// <summary>
        /// Stops the timer that plays the beeps of the search.
        /// </summary>
        private void StopBeepTimer()
        {
            _beepTimer?.Dispose();
            _beepTimer = null;
        }

        /// <summary>
        /// Plays the beep of the tag that was read last. The stronger the signal of the tag, the
        /// shorter the pause between the beeps.
        /// </summary>
        private async Task OnBeepTickAsync()
        {
            try
            {
                if (_rssiBuV == 0)
                {
                    _noTagCount++;

                    if (_noTagCount > 2)
                        SoundPlayer.StopAll();
                }
                else
                {
                    if (_beepSoundCount == 0 && _rssiBuV >= 20 && _rssiBuV < 60)
                        await SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEPHIGH);

                    _beepSoundCount++;

                    if ((GlobalVariable._config.RFID_DBm && CSLibrary.Tools.dBConverion.dBuV2dBm(_rssiBuV) >= _threshold) ||
                        (!GlobalVariable._config.RFID_DBm && _rssiBuV >= _threshold))
                    {
                        await SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEP3S);

                        _beepSoundCount = 1;
                        _rssiBuV = 0;
                    }
                    else if (_rssiBuV >= 50)
                    {
                        if (_beepSoundCount >= 5)
                        {
                            _beepSoundCount = 0;
                            _rssiBuV = 0;
                        }
                    }
                    else if (_rssiBuV >= 40)
                    {
                        if (_beepSoundCount >= 10)
                        {
                            _beepSoundCount = 0;
                            _rssiBuV = 0;
                        }
                    }
                    else if (_rssiBuV >= 30)
                    {
                        if (_beepSoundCount >= 20)
                        {
                            _beepSoundCount = 0;
                            _rssiBuV = 0;
                        }
                    }
                    else if (_rssiBuV >= 20)
                    {
                        if (_beepSoundCount >= 40)
                        {
                            _beepSoundCount = 0;
                            _rssiBuV = 0;
                        }
                    }
                }

                if (_startInventory)
                    return;

                // The search was stopped, the sounds and the timer are stopped as well.
                SoundPlayer.StopAll();

                StopBeepTimer();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Beep error: {ex.Message}");
            }
        }

        #endregion
    }
}
