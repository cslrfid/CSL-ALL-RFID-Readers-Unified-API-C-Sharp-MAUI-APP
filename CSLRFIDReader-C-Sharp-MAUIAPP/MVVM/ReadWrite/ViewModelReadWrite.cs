using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Read/Write page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross ViewModelReadWrite class.
    ///   The legacy application already used CSLibrary2026, therefore every reader call is
    ///   ported one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The reader raises the access completed event on its own callback thread, therefore the
    ///   handler is marshalled to the UI thread before any bound property is changed. WinUI 3
    ///   rejects a binding update from another thread with 0x8001010E.
    /// </summary>
    public partial class ViewModelReadWrite : ObservableObject
    {
        /// <summary>The banks that can be selected as the source of the selection mask.</summary>
        private static readonly string[] BankSelectionItems =
        {
            "Security (Bank 0)",
            "EPC (Bank 1)",
            "TID (Bank 2)",
            "User (Bank 3)"
        };

        /// <summary>The number of times a failed read or write is repeated.</summary>
        private const uint MaxRetryCount = 3;

        private readonly IMauiDialogService _dialogService;

        /// <summary>The access password that is sent with every read and write command.</summary>
        private uint _accessPassword;

        /// <summary>The EPC length in words that was read from the tag.</summary>
        private ushort _updatedEpcLength = 6;

        /// <summary>
        /// The length of the EPC in hexadecimal characters. It is derived from the PC value,
        /// because the PC holds the length of the EPC in its upper bits.
        /// </summary>
        private int _epcLength = 24;

        /// <summary>
        /// Distinguishes the two operations that are reported as "specific" bank by the reader:
        /// 0 is the kill password, 1 is the free selectable bank.
        /// </summary>
        private int _process;

        private uint _readPcRetryCount;
        private uint _readEpcRetryCount;
        private uint _readAccPwdRetryCount;
        private uint _readKillPwdRetryCount;
        private uint _readTidUidRetryCount;
        private uint _readUserRetryCount;
        private uint _readMultiRetryCount;

        private uint _writePcRetryCount;
        private uint _writeEpcRetryCount;
        private uint _writeAccPwdRetryCount;
        private uint _writeKillPwdRetryCount;
        private uint _writeUserRetryCount;
        private uint _writeMultiRetryCount;

        /// <summary>The access password that is written to the tag.</summary>
        private uint _writeAccPwd;

        /// <summary>The kill password that is written to the tag.</summary>
        private uint _writeKillPwd;

        /// <summary>The protocol control value that is written to the tag.</summary>
        private ushort _writePc;

        /// <summary>Guards the PC entry against a re-entrant text changed notification.</summary>
        private bool _inPcTextChanged;

        /// <summary>Guards the EPC entry against a re-entrant text changed notification.</summary>
        private bool _inEpcTextChanged;

        private ushort _tidOffset = 0;
        private ushort _tidWord = 2;
        private ushort _userOffset = 0;
        private ushort _userWord = 1;
        private string _multiBank = "Bank 0";
        private ushort _multiOffset = 0;
        private ushort _multiWord = 2;

        #region Properties

        /// <summary>The bank that the selection mask is taken from.</summary>
        [ObservableProperty]
        public partial string SelectedBankText { get; set; } = "EPC (Bank 1)";

        /// <summary>The mask that selects the tag that is read or written.</summary>
        [ObservableProperty]
        public partial string SelectedMask { get; set; } = "";

        /// <summary>The access password that is sent with the commands.</summary>
        [ObservableProperty]
        public partial string AccessPassword { get; set; } = "00000000";

        /// <summary>The protocol control value of the tag.</summary>
        [ObservableProperty]
        public partial string PcValue { get; set; } = "3000";

        /// <summary>The electronic product code of the tag.</summary>
        [ObservableProperty]
        public partial string EpcValue { get; set; } = "";

        /// <summary>The access password of the tag.</summary>
        [ObservableProperty]
        public partial string AccPwdValue { get; set; } = "";

        /// <summary>The kill password of the tag.</summary>
        [ObservableProperty]
        public partial string KillPwdValue { get; set; } = "";

        /// <summary>The tag identifier of the tag.</summary>
        [ObservableProperty]
        public partial string TidUidValue { get; set; } = "";

        /// <summary>The content of the user memory of the tag.</summary>
        [ObservableProperty]
        public partial string UserValue { get; set; } = "";

        /// <summary>The content of the free selectable memory bank of the tag.</summary>
        [ObservableProperty]
        public partial string MultiValue { get; set; } = "";

        [ObservableProperty]
        public partial string PcStatus { get; set; } = "";

        [ObservableProperty]
        public partial string EpcStatus { get; set; } = "";

        [ObservableProperty]
        public partial string AccPwdStatus { get; set; } = "";

        [ObservableProperty]
        public partial string KillPwdStatus { get; set; } = "";

        [ObservableProperty]
        public partial string TidUidStatus { get; set; } = "";

        [ObservableProperty]
        public partial string UserStatus { get; set; } = "";

        [ObservableProperty]
        public partial string MultiStatus { get; set; } = "";

        [ObservableProperty]
        public partial bool IsPcSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool IsEpcSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool IsAccPwdSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool IsKillPwdSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool IsTidUidSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool IsUserSelected { get; set; } = false;

        [ObservableProperty]
        public partial bool IsMultiSelected { get; set; } = false;

        /// <summary>The EPC length that is derived from the PC value.</summary>
        [ObservableProperty]
        public partial string EpcLengthText { get; set; } = "EPC Length";

        /// <summary>The color of the EPC entry: red while the EPC does not match the PC.</summary>
        [ObservableProperty]
        public partial string EpcTextColor { get; set; } = "Black";

        /// <summary>The offset of the TID bank that is read.</summary>
        public string TidOffsetText => "Offset=" + _tidOffset.ToString();

        /// <summary>The number of words of the TID bank that are read.</summary>
        public string TidWordText => "Word=" + _tidWord.ToString();

        /// <summary>The offset of the user bank that is read and written.</summary>
        public string UserOffsetText => "Offset=" + _userOffset.ToString();

        /// <summary>The number of words of the user bank that are read and written.</summary>
        public string UserWordText => "Word=" + _userWord.ToString();

        /// <summary>The memory bank that is read and written by the free selectable bank.</summary>
        public string MultiBankText => _multiBank;

        /// <summary>The offset of the free selectable bank.</summary>
        public string MultiOffsetText => "Offset=" + _multiOffset.ToString();

        /// <summary>The number of words of the free selectable bank.</summary>
        public string MultiWordText => "Word=" + _multiWord.ToString();

        #endregion

        public ViewModelReadWrite(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            // The page starts on the EPC bank, the same way the legacy page did.
            GlobalVariable._geiger_Bank = 1;
            SelectedBankText = "EPC (Bank 1)";

            SelectedMask = GlobalVariable._SELECT_EPC;
            AccessPassword = "00000000";
            PcValue = GlobalVariable._SELECT_PC.ToString("X4");
            EpcValue = GlobalVariable._SELECT_EPC;

            // The length of the EPC is not calculated here: the PC of the page still holds the
            // value that was selected, not the value of the tag. The length is calculated when
            // the PC is read from the tag or when the user changes it, the same way the legacy
            // page did it.

            SetEvent(true);

            GlobalVariable._reader.rfid.CancelAllSelectCriteria();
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
        /// Called by the reader when a read or a write command has finished.
        /// </summary>
        private void TagCompletedEvent(object sender, CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            // The reader raises the event on its callback thread, the bound properties may only
            // be changed on the UI thread.
            MainThread.BeginInvokeOnMainThread(() => HandleAccessCompleted(e));
        }

        private void HandleAccessCompleted(CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            var rfid = GlobalVariable._reader.rfid;

            if (e.access == CSLibrary.Constants.TagAccess.READ)
            {
                switch (e.bank)
                {
                    case CSLibrary.Constants.Bank.PC:
                        if (e.success)
                        {
                            if (IsPcSelected)
                            {
                                PcValue = rfid.Options.TagReadPC.pc.ToString();
                                PcStatus = "Ok";
                            }

                            _updatedEpcLength = (ushort)(rfid.Options.TagReadPC.pc.ToUshorts()[0] >> 11);

                            if (IsEpcSelected)
                            {
                                _readEpcRetryCount = 2;
                                ReadEpc();
                            }
                        }
                        else
                        {
                            if (--_readPcRetryCount == 0)
                            {
                                if (IsPcSelected)
                                    PcStatus = "Er";
                                else if (IsEpcSelected)
                                    EpcStatus = "Er";
                            }
                            else
                                ReadPc();
                        }
                        break;

                    case CSLibrary.Constants.Bank.EPC:
                        if (e.success)
                        {
                            EpcValue = rfid.Options.TagReadEPC.epc.ToString();
                            EpcStatus = "Ok";
                        }
                        else
                        {
                            if (--_readEpcRetryCount == 0)
                                EpcStatus = "Er";
                            else
                                ReadEpc();
                        }
                        break;

                    case CSLibrary.Constants.Bank.ACC_PWD:
                        if (e.success)
                        {
                            AccPwdValue = rfid.Options.TagReadAccPwd.password.ToString();
                            AccPwdStatus = "Ok";
                        }
                        else
                        {
                            if (--_readAccPwdRetryCount == 0)
                                AccPwdStatus = "Er";
                            else
                                ReadAccPwd();
                        }
                        break;

                    case CSLibrary.Constants.Bank.KILL_PWD:
                        if (e.success)
                        {
                            KillPwdValue = rfid.Options.TagReadKillPwd.password.ToString();
                            KillPwdStatus = "Ok";
                        }
                        else
                        {
                            if (--_readKillPwdRetryCount == 0)
                                KillPwdStatus = "Er";
                            else
                                ReadKillPwd();
                        }
                        break;

                    case CSLibrary.Constants.Bank.TID:
                        if (e.success)
                        {
                            TidUidValue = rfid.Options.TagReadTid.tid.ToString();
                            TidUidStatus = "Ok";
                        }
                        else
                        {
                            if (--_readTidUidRetryCount == 0)
                                TidUidStatus = "Er";
                            else
                                ReadTidUid();
                        }
                        break;

                    case CSLibrary.Constants.Bank.USER:
                        if (e.success)
                        {
                            UserValue = rfid.Options.TagReadUser.pData.ToString();
                            UserStatus = "Ok";
                        }
                        else
                        {
                            if (--_readUserRetryCount == 0)
                                UserStatus = "Er";
                            else
                                ReadUser();
                        }
                        break;

                    case CSLibrary.Constants.Bank.SPECIFIC:
                        switch (_process)
                        {
                            default:
                                if (e.success)
                                {
                                    KillPwdValue = rfid.Options.TagRead.pData.ToString();
                                    KillPwdStatus = "Ok";
                                }
                                else
                                {
                                    if (--_readKillPwdRetryCount == 0)
                                        KillPwdStatus = "Er";
                                    else
                                        ReadKillPwd();
                                }
                                break;

                            case 1:
                                if (e.success)
                                {
                                    MultiValue = rfid.Options.TagRead.pData.ToString();
                                    MultiStatus = "Ok";
                                }
                                else
                                {
                                    if (--_readMultiRetryCount == 0)
                                        MultiStatus = "Er";
                                    else
                                        ReadMulti();
                                }
                                break;
                        }
                        break;
                }
            }

            if (e.access == CSLibrary.Constants.TagAccess.WRITE)
            {
                switch (e.bank)
                {
                    case CSLibrary.Constants.Bank.PC:
                        if (e.success)
                        {
                            PcStatus = "Ok";
                        }
                        else
                        {
                            if (--_writePcRetryCount == 0)
                                PcStatus = "Er";
                            else
                                WritePc();
                        }
                        break;

                    case CSLibrary.Constants.Bank.EPC:
                        if (e.success)
                        {
                            EpcStatus = "Ok";
                        }
                        else
                        {
                            if (--_writeEpcRetryCount == 0)
                                EpcStatus = "Er";
                            else
                                WriteEpc();
                        }
                        break;

                    case CSLibrary.Constants.Bank.ACC_PWD:
                        if (e.success)
                        {
                            AccPwdStatus = "Ok";
                        }
                        else
                        {
                            if (--_writeAccPwdRetryCount == 0)
                                AccPwdStatus = "Er";
                            else
                                WriteAccPwd();
                        }
                        break;

                    case CSLibrary.Constants.Bank.KILL_PWD:
                        if (e.success)
                        {
                            KillPwdStatus = "Ok";
                        }
                        else
                        {
                            if (--_writeKillPwdRetryCount == 0)
                                KillPwdStatus = "Er";
                            else
                                WriteKillPwd();
                        }
                        break;

                    case CSLibrary.Constants.Bank.USER:
                        if (e.success)
                        {
                            UserStatus = "Ok";
                        }
                        else
                        {
                            if (--_writeUserRetryCount == 0)
                                UserStatus = "Er";
                            else
                                WriteUser();
                        }
                        break;

                    case CSLibrary.Constants.Bank.SPECIFIC:
                        switch (_process)
                        {
                            default:
                                if (e.success)
                                {
                                    KillPwdStatus = "Ok";
                                }
                                else
                                {
                                    if (--_writeKillPwdRetryCount == 0)
                                        KillPwdStatus = "Er";
                                    else
                                        WriteKillPwd();
                                }
                                break;

                            case 1:
                                if (e.success)
                                {
                                    MultiStatus = "Ok";
                                }
                                else
                                {
                                    if (--_writeMultiRetryCount == 0)
                                        MultiStatus = "Er";
                                    else
                                        WriteMulti();
                                }
                                break;
                        }
                        break;
                }
            }
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Reads the banks that are checked in the page.
        /// </summary>
        [RelayCommand]
        private void ReadButton()
        {
            PcStatus = "";
            EpcStatus = "";
            AccPwdStatus = "";
            KillPwdStatus = "";
            TidUidStatus = "";
            UserStatus = "";
            MultiStatus = "";

            if (!TryParseAccessPassword())
                return;

            if (IsEpcSelected && !IsPcSelected)
                IsPcSelected = true;

            var rfid = GlobalVariable._reader.rfid;

            if (rfid.State != CSLibrary.Constants.RFState.IDLE)
                return;

            var mask = SelectedMask ?? "";

            rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;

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

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

            var config = GlobalVariable._config;

            if (config != null)
                rfid.SetCurrentLinkProfile(config.RFID_Profile);

            if (IsPcSelected)
            {
                PcStatus = "R";

                if (IsEpcSelected)
                    EpcStatus = "R";

                _readPcRetryCount = MaxRetryCount;
                ReadPc();
            }
            else if (IsEpcSelected)
            {
                EpcStatus = "R";

                _readPcRetryCount = MaxRetryCount;
                ReadPc();
            }

            // if access bank is checked, read it.
            if (IsAccPwdSelected)
            {
                AccPwdStatus = "R";

                _readAccPwdRetryCount = MaxRetryCount;
                ReadAccPwd();
            }

            // if kill bank is checked, read it.
            if (IsKillPwdSelected)
            {
                KillPwdStatus = "R";

                _readKillPwdRetryCount = MaxRetryCount;
                ReadKillPwd();
            }

            // if TID-UID is checked, read it.
            if (IsTidUidSelected)
            {
                TidUidStatus = "R";

                _readTidUidRetryCount = MaxRetryCount;
                ReadTidUid();
            }

            // if user bank is checked, read it.
            if (IsUserSelected)
            {
                UserStatus = "R";

                _readUserRetryCount = MaxRetryCount;
                ReadUser();
            }

            if (IsMultiSelected)
            {
                MultiStatus = "R";

                _readMultiRetryCount = MaxRetryCount;
                ReadMulti();
            }
        }

        /// <summary>
        /// Writes the banks that are checked in the page.
        /// </summary>
        [RelayCommand]
        private void WriteButton()
        {
            // The TID bank is read only, it cannot be written.
            if (IsTidUidSelected)
            {
                _ = _dialogService.ShowAlertAsync("TID only display, cannot write", "Warning", "OK");
                return;
            }

            if (!TryParseAccessPassword())
                return;

            var rfid = GlobalVariable._reader.rfid;

            if (rfid.State != CSLibrary.Constants.RFState.IDLE)
                return;

            if (!(IsPcSelected || IsEpcSelected || IsAccPwdSelected || IsKillPwdSelected || IsUserSelected || IsMultiSelected))
            {
                _ = _dialogService.ShowAlertAsync("Please check at least one item to write", "Warning", "OK");
                return;
            }

            // The values that are written are hexadecimal numbers. They are checked before the
            // tag is selected, otherwise the reader would be left with a pending command.
            if (IsAccPwdSelected && !TryParseHexUInt32(AccPwdValue, out _writeAccPwd))
            {
                _ = _dialogService.ShowAlertAsync("Invalid access password of the tag", "Warning", "OK");
                return;
            }

            if (IsKillPwdSelected && !TryParseHexUInt32(KillPwdValue, out _writeKillPwd))
            {
                _ = _dialogService.ShowAlertAsync("Invalid kill password of the tag", "Warning", "OK");
                return;
            }

            if (IsPcSelected && !TryParseHexUInt16(PcValue, out _writePc))
            {
                _ = _dialogService.ShowAlertAsync("Invalid PC value", "Warning", "OK");
                return;
            }

            var mask = SelectedMask ?? "";
            var epcMask = new CSLibrary.Structures.S_MASK(mask);

            rfid.Options.TagSelected.epcMask = epcMask;
            rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
            rfid.Options.TagSelected.epcMaskOffset = 0;
            rfid.Options.TagSelected.epcMaskLength = (uint)epcMask.Length * 8;

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

            // if access bank is checked, write it.
            if (IsAccPwdSelected)
            {
                AccPwdStatus = "W";

                _writeAccPwdRetryCount = MaxRetryCount;
                WriteAccPwd();
            }

            // if kill bank is checked, write it.
            if (IsKillPwdSelected)
            {
                KillPwdStatus = "W";

                _writeKillPwdRetryCount = MaxRetryCount;
                WriteKillPwd();
            }

            // if user bank is checked, write it.
            if (IsUserSelected)
            {
                UserStatus = "W";

                _writeUserRetryCount = MaxRetryCount;
                WriteUser();
            }

            if (IsMultiSelected)
            {
                MultiStatus = "W";

                _writeMultiRetryCount = MaxRetryCount;
                WriteMulti();
            }

            if (IsPcSelected)
            {
                PcStatus = "W";

                _writePcRetryCount = MaxRetryCount;
                WritePc();
            }

            // Write EPC must put in last order to prevent it get lost
            if (IsEpcSelected)
            {
                EpcStatus = "W";

                _writeEpcRetryCount = MaxRetryCount;
                WriteEpc();
            }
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

            if (SelectedBankText == answer)
                return;

            SelectedBankText = answer;

            GlobalVariable._geiger_Bank = int.Parse(answer.Substring(answer.Length - 2, 1));

            switch (GlobalVariable._geiger_Bank)
            {
                case 1: // EPC
                    SelectedMask = GlobalVariable._SELECT_EPC;
                    break;

                case 2: // TID
                    if (!string.IsNullOrEmpty(GlobalVariable._SELECT_TID))
                        SelectedMask = GlobalVariable._SELECT_TID;
                    break;
            }
        }

        [RelayCommand]
        private async Task TidOffsetTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("TID bank", "Enter a TID bank offset address (decimal)", "Offset", _tidOffset.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
                _tidOffset = value;

            OnPropertyChanged(nameof(TidOffsetText));
        }

        [RelayCommand]
        private async Task TidWordTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("TID bank", "Enter a TID bank length value (word)", "Word", _tidWord.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
            {
                if (value > 32)
                {
                    await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                    return;
                }

                _tidWord = value;
            }
            else
            {
                await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                return;
            }

            OnPropertyChanged(nameof(TidWordText));
        }

        [RelayCommand]
        private async Task UserOffsetTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("USER bank", "Enter a USER bank offset address (decimal)", "Offset", _userOffset.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
                _userOffset = value;

            OnPropertyChanged(nameof(UserOffsetText));
        }

        [RelayCommand]
        private async Task UserWordTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("USER bank", "Enter a read length value (word)", "Word", _userWord.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
            {
                if (value > 32)
                {
                    await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                    return;
                }

                _userWord = value;
            }
            else
            {
                await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                return;
            }

            OnPropertyChanged(nameof(UserWordText));
        }

        [RelayCommand]
        private async Task MultiBankTappedAsync()
        {
            var answer = await _dialogService.ShowActionSheetAsync("Bank", "Cancel", null, "Bank 0", "Bank 1", "Bank 2", "Bank 3");

            if (string.IsNullOrEmpty(answer) || answer == "Cancel")
                return;

            _multiBank = answer;

            OnPropertyChanged(nameof(MultiBankText));
        }

        [RelayCommand]
        private async Task MultiOffsetTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("Bank", "Enter a offset address (decimal)", "Offset", _multiOffset.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
                _multiOffset = value;

            OnPropertyChanged(nameof(MultiOffsetText));
        }

        [RelayCommand]
        private async Task MultiWordTappedAsync()
        {
            var text = await _dialogService.ShowPromptAsync("Bank", "Enter a read length value (word)", "Word", _multiWord.ToString(), numeric: true);

            if (string.IsNullOrEmpty(text))
                return;

            if (ushort.TryParse(text, out var value))
            {
                if (value > 32)
                {
                    await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                    return;
                }

                _multiWord = value;
            }
            else
            {
                await _dialogService.ShowAlertAsync("Invalid value, 0 ~ 32", "Warning", "OK");
                return;
            }

            OnPropertyChanged(nameof(MultiWordText));
        }

        #endregion

        #region Entry validation

        /// <summary>
        /// Validates the PC value that the user has typed. It is called by the code behind of
        /// the page, because MAUI has no command equivalent for the text changed event of an
        /// entry.
        /// </summary>
        public void OnPcTextChanged()
        {
            if (_inPcTextChanged)
                return;

            _inPcTextChanged = true;

            try
            {
                var text = PcValue ?? "";
                var sanitized = SanitizeHex(text);

                if (!string.Equals(sanitized, text, StringComparison.Ordinal))
                    PcValue = sanitized;

                UpdateEpcLength();
            }
            finally
            {
                _inPcTextChanged = false;
            }
        }

        /// <summary>
        /// Completes the PC value when the entry loses the focus: the value is padded with
        /// zeros or cut to four hexadecimal characters and the EPC length is recalculated.
        /// </summary>
        public async Task OnPcUnfocusedAsync()
        {
            var pc = PcValue ?? "";

            if (pc.Length == 0)
                pc = "3000";
            else if (pc.Length > 4)
                pc = pc.Remove(4);
            else if (pc.Length < 4)
                pc += "0000".Remove(4 - pc.Length);

            PcValue = pc;

            UpdateEpcLength();

            await _dialogService.ShowAlertAsync($"Changing EPC Length will automatically modify to {_epcLength * 4} bits", "", "OK");

            var mask = SelectedMask ?? "";

            if (_epcLength > 0 && mask.Length > _epcLength)
                SelectedMask = mask.Substring(0, _epcLength);

            ApplyEpcLength();
        }

        /// <summary>
        /// Validates the EPC value that the user has typed. It is called by the code behind of
        /// the page, because MAUI has no command equivalent for the text changed event of an
        /// entry.
        /// </summary>
        public void OnEpcTextChanged()
        {
            if (_inEpcTextChanged)
                return;

            _inEpcTextChanged = true;

            try
            {
                var text = EpcValue ?? "";
                var sanitized = SanitizeHex(text);

                if (!string.Equals(sanitized, text, StringComparison.Ordinal))
                    EpcValue = sanitized;

                ApplyEpcLength();
            }
            finally
            {
                _inEpcTextChanged = false;
            }
        }

        /// <summary>
        /// Checks the EPC value when the entry loses the focus.
        /// </summary>
        /// <returns>True when the EPC value does not match the length of the PC.</returns>
        public async Task<bool> OnEpcUnfocusedAsync()
        {
            if ((EpcValue ?? "").Length == _epcLength)
                return false;

            await _dialogService.ShowAlertAsync("EPC value invalid", "", "OK");

            return true;
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Calculates the length of the EPC from the PC value and updates the caption that
        /// shows it. The upper bits of the PC hold the length of the EPC in words.
        /// </summary>
        private void UpdateEpcLength()
        {
            var pc = PcValue ?? "";

            _epcLength = 0;

            if (pc.Length < 2)
                return;

            try
            {
                int epcWordLength = HexValue(pc[0]) << 1;
                epcWordLength |= HexValue(pc[1]) >> 3;

                _epcLength = epcWordLength * 4;

                EpcLengthText = "EPC Length " + (epcWordLength * 16).ToString() + " bits";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Reading the EPC length error: {ex.Message}");
            }
        }

        /// <summary>
        /// Marks the EPC entry as invalid while it is shorter than the length that the PC
        /// announces and cuts it when it is longer.
        /// </summary>
        private void ApplyEpcLength()
        {
            // The length is unknown while the PC value is not valid, the EPC is left untouched
            // in that case, otherwise the value that the user has entered would be lost.
            if (_epcLength <= 0)
            {
                EpcTextColor = "Black";
                return;
            }

            var text = EpcValue ?? "";

            if (text.Length > _epcLength)
            {
                EpcValue = text.Remove(_epcLength);
                text = EpcValue ?? "";
            }

            EpcTextColor = text.Length < _epcLength ? "Red" : "Black";
        }

        /// <summary>
        /// Parses the access password. The password is sent to the reader as a hexadecimal
        /// number.
        /// </summary>
        private bool TryParseAccessPassword()
        {
            if (TryParseHexUInt32(AccessPassword, out var value))
            {
                _accessPassword = value;
                return true;
            }

            _ = _dialogService.ShowAlertAsync("Invalid access password", "Warning", "OK");

            return false;
        }

        /// <summary>
        /// Parses a hexadecimal number of 32 bits.
        /// </summary>
        private static bool TryParseHexUInt32(string text, out uint value)
        {
            value = 0;

            if (string.IsNullOrEmpty(text))
                return true;

            return uint.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// Parses a hexadecimal number of 16 bits.
        /// </summary>
        private static bool TryParseHexUInt16(string text, out ushort value)
        {
            value = 0;

            if (string.IsNullOrEmpty(text))
                return true;

            return ushort.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// Removes every character that is not a hexadecimal digit.
        /// </summary>
        private static string SanitizeHex(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            var result = new System.Text.StringBuilder(text.Length);

            foreach (var c in text)
            {
                if (HexValue(c) >= 0)
                    result.Append(c);
            }

            return result.ToString();
        }

        /// <summary>
        /// The value of a hexadecimal digit, or -1 when the character is not a hexadecimal
        /// digit.
        /// </summary>
        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9')
                return c - '0';

            if (c >= 'A' && c <= 'F')
                return c - 'A' + 10;

            if (c >= 'a' && c <= 'f')
                return c - 'a' + 10;

            return -1;
        }

        private void ReadPc()
        {
            GlobalVariable._reader.rfid.Options.TagReadPC.accessPassword = _accessPassword;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_PC);
        }

        private void ReadEpc()
        {
            GlobalVariable._reader.rfid.Options.TagReadEPC.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagReadEPC.count = _updatedEpcLength;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_EPC);
        }

        private void ReadAccPwd()
        {
            GlobalVariable._reader.rfid.Options.TagReadAccPwd.accessPassword = _accessPassword;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_ACC_PWD);
        }

        private void ReadKillPwd()
        {
            _process = 0;
            GlobalVariable._reader.rfid.Options.TagReadKillPwd.accessPassword = _accessPassword;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_KILL_PWD);
        }

        private void ReadTidUid()
        {
            GlobalVariable._reader.rfid.Options.TagReadTid.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagReadTid.offset = _tidOffset;
            GlobalVariable._reader.rfid.Options.TagReadTid.count = _tidWord;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_TID);
        }

        private void ReadUser()
        {
            GlobalVariable._reader.rfid.Options.TagReadUser.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagReadUser.offset = _userOffset;
            GlobalVariable._reader.rfid.Options.TagReadUser.count = _userWord;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ_USER);
        }

        private void ReadMulti()
        {
            _process = 1;
            GlobalVariable._reader.rfid.Options.TagRead.bank = (CSLibrary.Constants.MemoryBank)int.Parse(_multiBank.Substring(5, 1));
            GlobalVariable._reader.rfid.Options.TagRead.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagRead.offset = _multiOffset;
            GlobalVariable._reader.rfid.Options.TagRead.count = _multiWord;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ);
        }

        private void WriteAccPwd()
        {
            GlobalVariable._reader.rfid.Options.TagWriteAccPwd.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWriteAccPwd.password = _writeAccPwd;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_ACC_PWD);
        }

        private void WriteKillPwd()
        {
            _process = 0;
            GlobalVariable._reader.rfid.Options.TagWriteKillPwd.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWriteKillPwd.password = _writeKillPwd;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_KILL_PWD);
        }

        private void WriteUser()
        {
            GlobalVariable._reader.rfid.Options.TagWriteUser.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWriteUser.offset = _userOffset;
            GlobalVariable._reader.rfid.Options.TagWriteUser.count = _userWord;
            GlobalVariable._reader.rfid.Options.TagWriteUser.pData = CSLibrary.Tools.Hex.ToUshorts(UserValue ?? "");

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_USER);
        }

        private void WriteMulti()
        {
            _process = 1;
            GlobalVariable._reader.rfid.Options.TagRead.bank = (CSLibrary.Constants.MemoryBank)int.Parse(_multiBank.Substring(5, 1));
            GlobalVariable._reader.rfid.Options.TagWrite.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWrite.offset = _multiOffset;
            GlobalVariable._reader.rfid.Options.TagWrite.count = _multiWord;
            GlobalVariable._reader.rfid.Options.TagWrite.pData = CSLibrary.Tools.Hex.ToUshorts(MultiValue ?? "");

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE);
        }

        private void WritePc()
        {
            GlobalVariable._reader.rfid.Options.TagWritePC.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWritePC.pc = _writePc;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_PC);
        }

        private void WriteEpc()
        {
            GlobalVariable._reader.rfid.Options.TagWriteEPC.accessPassword = _accessPassword;
            GlobalVariable._reader.rfid.Options.TagWriteEPC.offset = 0;
            GlobalVariable._reader.rfid.Options.TagWriteEPC.count = CSLibrary.Tools.Hex.GetWordCount(EpcValue ?? "");
            GlobalVariable._reader.rfid.Options.TagWriteEPC.epc = new CSLibrary.Structures.S_EPC(EpcValue ?? "");

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE_EPC);
        }

        #endregion
    }
}
