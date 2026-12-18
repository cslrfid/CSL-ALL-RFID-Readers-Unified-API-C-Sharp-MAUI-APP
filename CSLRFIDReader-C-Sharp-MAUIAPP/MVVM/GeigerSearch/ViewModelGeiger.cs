using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Geiger search page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelGeiger class.
    ///   The legacy application already used CSLibrary2026, therefore every reader call is
    ///   ported one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the ranging event on its own callback thread, therefore the handler
    ///   is marshalled to the UI thread before any bound property is changed. WinUI 3 rejects a
    ///   binding update from another thread with 0x8001010E.
    /// </summary>
    public partial class ViewModelGeiger : ObservableObject
    {
        /// <summary>The banks that can be selected as the source of the selection mask.</summary>
        private static readonly string[] BankSelectionItems =
        {
            "Security (Bank 0)",
            "EPC (Bank 1)",
            "TID (Bank 2)",
            "User (Bank 3)"
        };

        /// <summary>The interval of the beep timer, the same rate as the legacy page used.</summary>
        private const int BeepIntervalMilliseconds = 50;

        /// <summary>The highest power that the reader accepts.</summary>
        private const uint MaxPower = 300;

        private readonly IMauiDialogService _dialogService;

        private readonly IAudioManager _audioManager;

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

        /// <summary>The signal strength that is shown to the user, in dBm or in dBuV.</summary>
        private int _rssiValue;

        /// <summary>True when a tag was read, the progress bar is empty before that.</summary>
        private bool _rssiValid;

        /// <summary>The signal strength that starts the beep of the tag.</summary>
        private int _threshold;

        /// <summary>The power of the antenna.</summary>
        private uint _power = MaxPower;

        /// <summary>The timer that plays the beeps of the search.</summary>
        private Timer? _beepTimer;

        #region Properties

        /// <summary>The bank that the selection mask is taken from.</summary>
        [ObservableProperty]
        public partial string BankText { get; set; } = "EPC (Bank 1)";

        /// <summary>The mask that selects the tag that is searched.</summary>
        [ObservableProperty]
        public partial string SelectedMask { get; set; } = "";

        /// <summary>The power of the antenna, the reader accepts 0 to 300.</summary>
        [ObservableProperty]
        public partial string PowerText { get; set; } = "300";

        /// <summary>The caption of the threshold, it shows the unit of the reader.</summary>
        [ObservableProperty]
        public partial string ThresholdLabel { get; set; } = "Threshold dBm";

        /// <summary>The value of the threshold that is shown to the user.</summary>
        [ObservableProperty]
        public partial string ThresholdText { get; set; } = "";

        /// <summary>The signal strength of the tag that was read last.</summary>
        [ObservableProperty]
        public partial string RssiText { get; set; } = "RSSI";

        /// <summary>The caption of the button that starts and stops the search.</summary>
        [ObservableProperty]
        public partial string StartButtonText { get; set; } = "Start";

        #endregion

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
        /// slider, because the value of a slider is clamped to its range: the range has to be
        /// in place before the value is assigned.
        /// </summary>
        public double ThresholdValue { get; private set; } = -47;

        /// <summary>
        /// The progress of the signal strength bar. The value of the bar is the position of the
        /// signal strength between the lowest and the highest value of the threshold slider.
        /// </summary>
        public double RssiProgress
        {
            get
            {
                if (!_rssiValid)
                    return 0;

                var range = ThresholdMaximum - ThresholdMinimum;

                if (range <= 0)
                    return 0;

                return Math.Clamp((_rssiValue - ThresholdMinimum) / range, 0, 1);
            }
        }

        public ViewModelGeiger(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Lifecycle

        public void OnAppearing()
        {
            // The page starts on the EPC bank, the same way the legacy page did.
            GlobalVariable._geiger_Bank = 1;
            BankText = "EPC (Bank 1)";
            SelectedMask = GlobalVariable._SELECT_EPC ?? "";

            UpdateThreshold();

            InventorySetting();

            SetEvent(true);
        }

        public void OnDisappearing()
        {
            // The search is stopped when the page is left, the same way the legacy page did.
            StopGeiger();

            SetEvent(false);
        }

        #endregion

        #region Event handling

        private void SetEvent(bool onoff)
        {
            // The reader is shared by every page, therefore the handlers of this page have to be
            // removed, otherwise they would still receive the events of the next page.
            GlobalVariable._reader.rfid.ClearEventHandler();
            GlobalVariable._reader.notification.ClearEventHandler(); // Key Button event handler

            if (onoff)
            {
                GlobalVariable._reader.rfid.OnAsyncCallback += new EventHandler<CSLibrary.Events.OnAsyncCallbackEventArgs>(TagSearchOneEvent);
                GlobalVariable._reader.notification.OnKeyEvent += new EventHandler<CSLibrary.Notification.HotKeyEventArgs>(HotKeys_OnKeyEvent);
            }
        }

        /// <summary>
        /// Called by the reader when a tag was read.
        /// </summary>
        private void TagSearchOneEvent(object sender, CSLibrary.Events.OnAsyncCallbackEventArgs e)
        {
            if (e.type != CSLibrary.Constants.CallbackType.TAG_RANGING)
                return;

            // The reader raises the event on its callback thread, the bound properties may only
            // be changed on the UI thread.
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _rssiBuV = (int)Math.Round(e.info.rssi); // dBuV, it drives the beeps
                _noTagCount = 0;

                // The value that is shown is dBm or dBuV, the reader decides which one it uses.
                _rssiValue = (int)Math.Round(UseDBm ? e.info.rssidBm : e.info.rssi);
                _rssiValid = true;

                RssiText = _rssiValue.ToString();

                OnPropertyChanged(nameof(RssiProgress));
            });
        }

        /// <summary>
        /// Called when the button of the reader is pressed, it starts and stops the search.
        /// </summary>
        private void HotKeys_OnKeyEvent(object sender, CSLibrary.Notification.HotKeyEventArgs e)
        {
            // The reader raises the event on its callback thread, the bound properties may only
            // be changed on the UI thread.
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!CheckPageActive())
                    return;

                if (e.KeyCode != CSLibrary.Notification.Key.BUTTON)
                    return;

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
            });
        }

        /// <summary>
        /// True when the Geiger page is the page that is shown. The legacy application used the
        /// title of the current page for the same purpose.
        /// </summary>
        private static bool CheckPageActive()
        {
            try
            {
                return AppNavigation.CurrentPage is PageGeiger;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Checking the current page error: {ex.Message}");
                return false;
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
                    SelectedMask = GlobalVariable._SELECT_EPC ?? "";
                    break;

                case 2: // TID
                    if (!string.IsNullOrEmpty(GlobalVariable._SELECT_TID))
                        SelectedMask = GlobalVariable._SELECT_TID;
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
        /// Takes over the value of the threshold slider.
        /// It is called by the code behind of the page, because MAUI has no command equivalent
        /// for the value changed event of a slider.
        /// </summary>
        public void OnThresholdChanged(double value)
        {
            _threshold = (int)value;

            ThresholdText = _threshold.ToString();
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// True when the reader reports its signal strength in dBm, otherwise it reports it in
        /// dBuV. The legacy application used the same unit for the threshold and for the beeps.
        /// </summary>
        private bool UseDBm => GlobalVariable._config?.RFID_DBm ?? true;

        /// <summary>
        /// Sets the range of the threshold slider and the threshold itself, they depend on the
        /// unit that the reader uses for its signal strength.
        /// </summary>
        private void UpdateThreshold()
        {
            if (UseDBm)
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

            ThresholdText = _threshold.ToString();
        }

        /// <summary>
        /// Applies the inventory settings of the Geiger search to the reader.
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

                if (config != null)
                {
                    // Set Geiger parameters
                    rfid.SetInventoryDuration(config.RFID_Antenna_Dwell);
                    rfid.SetTagDelayTime((uint)config.RFID_CompactInventoryDelayTime); // for CS108 only
                    rfid.SetIntraPacketDelayTime((uint)config.RFID_IntraPacketDelayTime); // for CS710S only

                    config.RFID_FixedQParms.qValue = 1;
                    config.RFID_FixedQParms.toggleTarget = 1;
                    rfid.SetFixedQParms(config.RFID_FixedQParms);
                }

                rfid.SetDuplicateEliminationRollingWindow(0);
                rfid.SetCurrentSingulationAlgorithm(CSLibrary.Constants.SingulationAlgorithm.FIXEDQ);
                rfid.SetRSSIFilter(CSLibrary.Constants.RSSIFILTERTYPE.DISABLE);

                // Multi bank inventory
                rfid.Options.TagRanging.flags = CSLibrary.Constants.SelectFlags.SELECT;
                rfid.Options.TagRanging.multibanks = 0;
                rfid.Options.TagRanging.compactmode = true;
                rfid.Options.TagRanging.focus = config?.RFID_Focus ?? false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Inventory setting error: {ex.Message}");
            }
        }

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

                var mask = SelectedMask ?? "";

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
            StartButtonText = "Stop";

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
            StartButtonText = "Start";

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
        /// Plays the beep of the tag that was read last. The stronger the signal of the tag,
        /// the shorter the pause between the beeps.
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

                    if ((UseDBm && CSLibrary.Tools.dBConverion.dBuV2dBm(_rssiBuV) >= _threshold) ||
                        (!UseDBm && _rssiBuV >= _threshold))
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
