using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Register Tag page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelRegisterTag
    ///   class and of the code behind of PageRegisterTag. The legacy application already used
    ///   CSLibrary2026, therefore every reader call is ported one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the barcode and the access completed events on its own callback
    ///   thread, therefore they are marshalled to the UI thread before any bound property is
    ///   changed. WinUI 3 rejects a binding update from another thread with 0x8001010E.
    /// </summary>
    public partial class ViewModelRegisterTag : ObservableObject
    {
        /// <summary>The banks that can be selected as the source of the selection mask.</summary>
        private static readonly string[] SelectMaskBankSelectionItems = { "EPC", "TID" };

        /// <summary>The banks that can be written.</summary>
        private static readonly string[] WriteBankSelectionItems = { "USER", "EPC" };

        private const string Automatic1DefaultText = "Automatic Cycle 1, 2, 3 with Step 2 Fixed";
        private const string Automatic2DefaultText = "Automatic Cycle 2, 3 using same UPC from Step 1";

        private readonly IMauiDialogService _dialogService;
        private readonly IAudioManager _audioManager;

        /// <summary>True while the barcode scanner of the reader is running.</summary>
        private bool _barcodeScanning;

        /// <summary>The number of write attempts of the automatic cycles.</summary>
        private uint _tagCount;

        /// <summary>The number of successful write attempts of the automatic cycles.</summary>
        private uint _successTagCount;

        /// <summary>0 is stopped, 1 is the first automatic cycle, 2 is the second one.</summary>
        private int _automatic;

        /// <summary>True after the tag has been selected at least once.</summary>
        private bool _alreadySelect;

        private int _selecttagOffset;
        private int _writeOffset;
        private int _tagPopulation = 16;
        private string _algorithm = "D";

        #region Properties

        /// <summary>The bank of the selection mask.</summary>
        [ObservableProperty]
        public partial string SelectBankText { get; set; } = "EPC";

        /// <summary>The bank that is written.</summary>
        [ObservableProperty]
        public partial string WriteBankText { get; set; } = "EPC";

        /// <summary>The barcode that is read in step 1, it is the value that is written.</summary>
        [ObservableProperty]
        public partial string BarcodeValue { get; set; } = "";

        /// <summary>The selection mask that is entered in step 2.</summary>
        [ObservableProperty]
        public partial string MaskValue { get; set; } = "";

        /// <summary>The color of the mask entry: red while the user has not pressed Select.</summary>
        [ObservableProperty]
        public partial string MaskTextColor { get; set; } = "Black";

        /// <summary>The singulation algorithm that the selection uses.</summary>
        public string AlgorithmText => _algorithm == "F" ? "Fixed Q" : "Dynamic Q";

        /// <summary>The tag population that the Q value is calculated from.</summary>
        [ObservableProperty]
        public partial string TagPopulationValue { get; set; } = "16";

        /// <summary>The color of the Q value captions: red until Select is pressed.</summary>
        [ObservableProperty]
        public partial string QValueColor { get; set; } = "Blue";

        /// <summary>The offset in bits of the selection mask.</summary>
        public string SelectOffsetText => _selecttagOffset.ToString();

        /// <summary>The offset in words of the write operation.</summary>
        public string WriteOffsetText => _writeOffset.ToString();

        /// <summary>The result of the last write operation.</summary>
        [ObservableProperty]
        public partial string LastWriteResult { get; set; } = "NA";

        /// <summary>The number of write attempts.</summary>
        [ObservableProperty]
        public partial string TagCountText { get; set; } = "0";

        /// <summary>The number of successful write attempts.</summary>
        [ObservableProperty]
        public partial string SuccessTagCountText { get; set; } = "0";

        [ObservableProperty]
        public partial string Automatic1ButtonText { get; set; } = Automatic1DefaultText;

        [ObservableProperty]
        public partial string Automatic2ButtonText { get; set; } = Automatic2DefaultText;

        [ObservableProperty]
        public partial bool IsAutomatic1Enabled { get; set; } = true;

        [ObservableProperty]
        public partial bool IsAutomatic2Enabled { get; set; } = true;

        #endregion

        public ViewModelRegisterTag(IMauiDialogService dialogService, IAudioManager audioManager)
        {
            _dialogService = dialogService ?? new MauiDialogService();
            _audioManager = audioManager ?? AudioManager.Current;
        }

        #region Lifecycle

        public void OnAppearing()
        {
            SetConfigPower();
            SetEvent(true);
        }

        public void OnDisappearing()
        {
            StopScanBarcode();

            try
            {
                GlobalVariable._reader.rfid.StopOperation();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the reader operation error: {ex.Message}");
            }

            SetEvent(false);
        }

        #endregion

        #region Event handling

        /// <summary>
        /// Applies the power configuration of the reader, the same way the legacy page did when
        /// it was created.
        /// </summary>
        private void SetConfigPower()
        {
            var config = GlobalVariable._config;

            if (config == null)
                return;

            var rfid = GlobalVariable._reader.rfid;

            if (rfid.GetAntennaPort() == 1)
            {
                if (config.RFID_PowerSequencing_NumberofPower == 0)
                {
                    rfid.SetPowerSequencing(0);
                    rfid.SetPowerLevel(config.RFID_Antenna_Power[0]);
                }
                else
                {
                    rfid.SetPowerSequencing(
                        config.RFID_PowerSequencing_NumberofPower,
                        config.RFID_PowerSequencing_Level,
                        config.RFID_PowerSequencing_DWell);
                }
            }
            else
            {
                for (int cnt = (int)rfid.GetAntennaPort() - 1; cnt >= 0; cnt--)
                {
                    rfid.SetPowerLevel(config.RFID_Antenna_Power[cnt], cnt);
                }
            }

            rfid.SetCurrentLinkProfile((uint)config.RFID_Profile);
        }

        private void SetEvent(bool onoff)
        {
            GlobalVariable._reader.rfid.ClearEventHandler();

            if (onoff)
            {
                GlobalVariable._reader.rfid.OnAccessCompleted += new EventHandler<CSLibrary.Events.OnAccessCompletedEventArgs>(TagCompletedEvent);
            }
        }

        /// <summary>
        /// Called by the reader when a barcode has been decoded.
        /// </summary>
        private void BarcodeCapturedEvent(object sender, CSLibrary.Barcode.BarcodeEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                switch (e.MessageType)
                {
                    case CSLibrary.Barcode.Constants.MessageType.DEC_MSG:
                        if (e.Message is not CSLibrary.Barcode.Structures.DecodeMessage decodeMessage)
                            return;

                        BarcodeValue = decodeMessage.pchMessage;

                        StopScanBarcode();

                        if (_automatic == 1)
                            _ = WriteButtonAsync();
                        else
                            _ = SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEPHIGH);
                        break;

                    case CSLibrary.Barcode.Constants.MessageType.ERR_MSG:
                        break;
                }
            });
        }

        /// <summary>
        /// Called by the reader when a read or a write command has finished.
        /// </summary>
        private void TagCompletedEvent(object sender, CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() => _ = HandleAccessCompletedAsync(e));
        }

        private async Task HandleAccessCompletedAsync(CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            if (e.access != CSLibrary.Constants.TagAccess.WRITE)
                return;

            if (e.success)
            {
                LastWriteResult = "Write Success";
                _successTagCount++;
            }
            else
            {
                LastWriteResult = "Write Fail";
            }

            GlobalVariable._reader.rfid.OnAccessCompleted -= TagCompletedEvent;

            await SoundPlayer.PlaySound(_audioManager, SoundSelect.BEEPHIGH);

            _tagCount++;
            TagCountText = _tagCount.ToString();
            SuccessTagCountText = _successTagCount.ToString();

            switch (_automatic)
            {
                case 1:
                    await StartAutomaticRegisterTagAsync();
                    break;

                case 2:
                    await StartAutomatic1RegisterTagAsync();
                    break;
            }
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Starts the barcode scanner of step 1.
        /// </summary>
        [RelayCommand]
        private async Task BarcodeReadButtonAsync()
        {
            await StartBarcodeScanAsync();
        }

        /// <summary>
        /// Selects the bank of the selection mask.
        /// </summary>
        [RelayCommand]
        private async Task SelectBankButtonAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, SelectMaskBankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            SelectBankText = answer;
        }

        /// <summary>
        /// Selects the tag that is written: the mask of step 2 and the Q value of step 1 are
        /// applied to the reader.
        /// </summary>
        [RelayCommand]
        private async Task SelectButtonAsync()
        {
            try
            {
                var rfid = GlobalVariable._reader.rfid;

                QValueColor = "Blue";

                rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
                rfid.Options.TagSelected.bank = SelectBankText == SelectMaskBankSelectionItems[0]
                    ? CSLibrary.Constants.MemoryBank.EPC
                    : CSLibrary.Constants.MemoryBank.TID;

                var mask = MaskValue ?? "";

                if (rfid.Options.TagSelected.bank == CSLibrary.Constants.MemoryBank.EPC)
                {
                    rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(mask);
                    rfid.Options.TagSelected.epcMaskOffset = uint.Parse(SelectOffsetText);
                    rfid.Options.TagSelected.epcMaskLength = (uint)mask.Length * 4;
                }
                else
                {
                    rfid.Options.TagSelected.Mask = CSLibrary.Tools.Hex.ToBytes(mask);
                    rfid.Options.TagSelected.MaskOffset = uint.Parse(SelectOffsetText);
                    rfid.Options.TagSelected.MaskLength = (uint)mask.Length * 4;
                }

                var qValue = (uint)(Math.Log(uint.Parse(TagPopulationValue) * 2, 2)) + 1;

                if (_algorithm == "D")
                {
                    var parms = new CSLibrary.Structures.DynamicQParms
                    {
                        startQValue = qValue
                    };

                    rfid.SetDynamicQParms(parms);
                    rfid.SetCurrentSingulationAlgorithm(CSLibrary.Constants.SingulationAlgorithm.DYNAMICQ);
                }
                else
                {
                    var parms = new CSLibrary.Structures.FixedQParms
                    {
                        qValue = qValue
                    };

                    rfid.SetFixedQParms(parms);
                    rfid.SetCurrentSingulationAlgorithm(CSLibrary.Constants.SingulationAlgorithm.FIXEDQ);
                }

                rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

                MaskTextColor = "Black";
                _alreadySelect = true;
            }
            catch (Exception)
            {
                await _dialogService.ShowAlertAsync("Something error, please verify value", "Alert", "OK");
            }
        }

        /// <summary>
        /// Selects the bank that is written.
        /// </summary>
        [RelayCommand]
        private async Task WriteBankButtonAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("", "Cancel", null, WriteBankSelectionItems);

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            WriteBankText = answer;
        }

        /// <summary>
        /// Writes the barcode of step 1 into the bank that is selected in step 3.
        /// </summary>
        [RelayCommand]
        private async Task WriteButtonAsync()
        {
            if (!_alreadySelect)
            {
                await _dialogService.ShowAlertAsync("Please Press 'Select' button!!!", "Warring", "OK");
                return;
            }

            if (!ushort.TryParse(WriteOffsetText, out var offset))
            {
                await _dialogService.ShowAlertAsync("Something error, please verify value", "Alert", "OK");
                return;
            }

            // The access completed handler only listens while a write is running, exactly like
            // the legacy page did. It removes itself again when the write has finished.
            var rfid = GlobalVariable._reader.rfid;

            rfid.OnAccessCompleted -= TagCompletedEvent;
            rfid.OnAccessCompleted += TagCompletedEvent;

            if (WriteBankText == WriteBankSelectionItems[0])
                WriteUser(offset);
            else
                WriteEpc(offset);
        }

        /// <summary>
        /// Runs the first automatic cycle: read a barcode, write it, then read the next one
        /// until the user stops the cycle. The selection of step 2 is kept.
        /// </summary>
        [RelayCommand]
        private async Task Automatic1ButtonAsync()
        {
            if (_automatic != 0)
            {
                StopAutomatic();
                return;
            }

            if (!_alreadySelect)
            {
                await _dialogService.ShowAlertAsync("Please Press 'Select' button!!!", "Warring", "OK");
                return;
            }

            ResetCounters();

            _automatic = 1;
            Automatic1ButtonText = "Stop";
            IsAutomatic2Enabled = false;

            if (!await StartBarcodeScanAsync())
                StopAutomatic();
        }

        /// <summary>
        /// Runs the second automatic cycle: writes the barcode of step 1 again with the bank of
        /// step 3 until the user stops the cycle.
        /// </summary>
        [RelayCommand]
        private async Task Automatic2ButtonAsync()
        {
            if (_automatic != 0)
            {
                StopAutomatic();
                return;
            }

            if (!_alreadySelect)
            {
                await _dialogService.ShowAlertAsync("Please Press 'Select' button!!!", "Warring", "OK");
                return;
            }

            ResetCounters();

            _automatic = 2;
            Automatic2ButtonText = "Stop";
            IsAutomatic1Enabled = false;

            await WriteButtonAsync();
        }

        /// <summary>
        /// Edits the offset of the selection mask.
        /// </summary>
        [RelayCommand]
        private async Task SelectOffsetTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync(
                "Select tag mask",
                "Enter a read length value (word)",
                SelectOffsetText,
                SelectOffsetText,
                numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (int.TryParse(text, out var value))
                _selecttagOffset = value;

            OnPropertyChanged(nameof(SelectOffsetText));
        }

        /// <summary>
        /// Edits the offset of the write operation.
        /// </summary>
        [RelayCommand]
        private async Task WriteOffsetTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync(
                "Write to bank",
                "Enter a read length value (word)",
                WriteOffsetText,
                WriteOffsetText,
                numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (int.TryParse(text, out var value))
                _writeOffset = value;

            OnPropertyChanged(nameof(WriteOffsetText));
        }

        /// <summary>
        /// Edits the tag population that the Q value is calculated from.
        /// </summary>
        [RelayCommand]
        private async Task TagPopulationTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync(
                "Tag population",
                "Enter a Tag Population value",
                TagPopulationValue,
                TagPopulationValue,
                numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (int.TryParse(text, out var value))
                _tagPopulation = value;

            TagPopulationValue = _tagPopulation.ToString();
            QValueColor = "Red";
            OnPropertyChanged(nameof(AlgorithmText));
        }

        /// <summary>
        /// Switches the singulation algorithm between the dynamic and the fixed Q value.
        /// </summary>
        [RelayCommand]
        private Task AlgorithmTappedAsync()
        {
            _algorithm = _algorithm == "F" ? "D" : "F";
            QValueColor = "Red";

            OnPropertyChanged(nameof(AlgorithmText));

            return Task.CompletedTask;
        }

        #endregion

        #region Entry validation

        /// <summary>
        /// Marks the mask entry as not selected when the user changes it. It is called by the
        /// code behind of the page, because MAUI has no command equivalent for the text changed
        /// event of an entry.
        /// </summary>
        public void OnMaskTextChanged()
        {
            MaskTextColor = "Red";
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Starts the barcode scanner. Returns false when the reader has no barcode module or is
        /// still busy.
        /// </summary>
        private async Task<bool> StartBarcodeScanAsync()
        {
            if (GlobalVariable._reader.BLEBusy)
            {
                await _dialogService.ShowToastAsync("Configuring Reader, Please Wait", ToastLevel.Info, 1000);
                return false;
            }

            if (!GlobalVariable.HasBarcodeModule)
            {
                await _dialogService.ShowAlertAsync("Barcode module not exists", "", "OK");
                return false;
            }

            var barcode = GlobalVariable._reader.barcode;

            barcode.OnCapturedNotify -= BarcodeCapturedEvent;
            barcode.OnCapturedNotify += BarcodeCapturedEvent;

            _barcodeScanning = true;
            barcode.Start();

            return true;
        }

        /// <summary>
        /// Stops the barcode scanner.
        /// </summary>
        private void StopScanBarcode()
        {
            try
            {
                if (_barcodeScanning)
                {
                    _barcodeScanning = false;
                    GlobalVariable._reader.barcode.Stop();
                }

                GlobalVariable._reader.barcode.OnCapturedNotify -= BarcodeCapturedEvent;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the barcode scanner error: {ex.Message}");
            }
        }

        private void WriteEpc(ushort offset)
        {
            var barcode = BarcodeValue ?? "";
            var rfid = GlobalVariable._reader.rfid;

            rfid.Options.TagWriteEPC.accessPassword = 0;
            rfid.Options.TagWriteEPC.offset = offset;
            rfid.Options.TagWriteEPC.count = CSLibrary.Tools.Hex.GetWordCount(barcode);
            rfid.Options.TagWriteEPC.epc = new CSLibrary.Structures.S_EPC(barcode);

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_EPC);
        }

        private void WriteUser(ushort offset)
        {
            var barcode = BarcodeValue ?? "";
            var rfid = GlobalVariable._reader.rfid;

            rfid.Options.TagWriteUser.accessPassword = 0;
            rfid.Options.TagWriteUser.offset = offset;
            rfid.Options.TagWriteUser.count = CSLibrary.Tools.Hex.GetWordCount(barcode);
            rfid.Options.TagWriteUser.pData = CSLibrary.Tools.Hex.ToUshorts(barcode);

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_USER);
        }

        /// <summary>
        /// Stops both automatic cycles and restores the state of their buttons.
        /// </summary>
        private void StopAutomatic()
        {
            _automatic = 0;

            Automatic1ButtonText = Automatic1DefaultText;
            Automatic2ButtonText = Automatic2DefaultText;
            IsAutomatic1Enabled = true;
            IsAutomatic2Enabled = true;

            StopScanBarcode();
        }

        private void ResetCounters()
        {
            _tagCount = 0;
            _successTagCount = 0;

            TagCountText = _tagCount.ToString();
            SuccessTagCountText = _successTagCount.ToString();
        }

        /// <summary>
        /// Continues the first automatic cycle: reads the next barcode.
        /// </summary>
        private async Task StartAutomaticRegisterTagAsync()
        {
            if (!await StartBarcodeScanAsync())
                StopAutomatic();
        }

        /// <summary>
        /// Continues the second automatic cycle: writes the same barcode again after the delay
        /// of the legacy page.
        /// </summary>
        private async Task StartAutomatic1RegisterTagAsync()
        {
            await Task.Delay(1500);

            if (_automatic != 2)
                return;

            await WriteButtonAsync();
        }

        #endregion
    }
}
