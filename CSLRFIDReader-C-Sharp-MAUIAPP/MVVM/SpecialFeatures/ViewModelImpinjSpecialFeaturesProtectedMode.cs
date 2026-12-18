using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using CSLibrary.Structures;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Impinj Special Features protected mode page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelImpinjSpecialFeaturesProtectedMode class.
    /// - The page reads and writes the config word of an Impinj tag, it can do it in the normal
    ///   mode and in the protected mode.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is ported
    ///   one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelImpinjSpecialFeaturesProtectedMode : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        /// <summary>
        /// The access that is running, it tells the messages of the reader what the user wanted:
        /// 1 = read in the normal mode, 2 = write in the normal mode, 3 = read in the protected
        /// mode, 4 = write in the protected mode, 5 = resume of an invisible tag.
        /// </summary>
        private int _accessMode = 0;

        /// <summary>The model of the tag that the page works with.</summary>
        [ObservableProperty]
        public partial string ButtonTagModelText { get; set; } = "M775";

        /// <summary>The EPC of the tag.</summary>
        [ObservableProperty]
        public partial string EntrySelectedEPC { get; set; } = "";

        /// <summary>The access password of the tag.</summary>
        [ObservableProperty]
        public partial string EntrySelectedPWD { get; set; } = "00000000";

        /// <summary>True when the auto tune of the tag is disabled.</summary>
        [ObservableProperty]
        public partial bool SwitchDisableAutoTuneIsToggled { get; set; }

        /// <summary>True when the tag is protected.</summary>
        [ObservableProperty]
        public partial bool SwitchEnableProtectToggled { get; set; }

        /// <summary>True when the tag has the short range enabled.</summary>
        [ObservableProperty]
        public partial bool SwitchEnableShortRangeIsToggled { get; set; }

        /// <summary>True when the tag is unkillable.</summary>
        [ObservableProperty]
        public partial bool SwitchEnableUnkillableIsToggled { get; set; }

        public ViewModelImpinjSpecialFeaturesProtectedMode(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            EntrySelectedEPC = GlobalVariable._SELECT_EPC;
            EntrySelectedPWD = "00000000";

            SetEvent(true);

            GlobalVariable._reader.rfid.CancelAllSelectCriteria();
        }

        public void OnDisappearing()
        {
            SetEvent(false);
        }

        #endregion

        #region Event handling

        private void SetEvent(bool onoff)
        {
            GlobalVariable._reader.rfid.ClearEventHandler();

            if (onoff)
                GlobalVariable._reader.rfid.OnAccessCompleted += new EventHandler<CSLibrary.Events.OnAccessCompletedEventArgs>(TagCompletedEvent);
        }

        /// <summary>
        /// Called by the reader when the read or the write of the config word is done.
        /// </summary>
        private void TagCompletedEvent(object sender, CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (e.access == CSLibrary.Constants.TagAccess.READ &&
                    e.bank == CSLibrary.Constants.Bank.SPECIFIC)
                {
                    if (e.success)
                    {
                        UInt16 configWord = GlobalVariable._reader.rfid.Options.TagRead.pData.ToUshorts()[0];

                        SetConfigWord(configWord);

                        _ = _dialogService.ShowAlertAsync("Read Config Word SUCCESS! Config word value 0x" + configWord.ToString("X4"), "", "OK");
                    }
                    else
                    {
                        switch (_accessMode)
                        {
                            case 1:
                                _ = _dialogService.ShowAlertAsync("read Config Word in Normal mode FAIL, please try read in protect mode!!!!!!", "", "OK");
                                break;

                            case 3:
                                _ = _dialogService.ShowAlertAsync("read Config Word in protect mode FAIL!!!!!!", "", "OK");
                                break;
                        }
                    }
                }

                if (e.access == CSLibrary.Constants.TagAccess.WRITE &&
                    e.bank == CSLibrary.Constants.Bank.SPECIFIC)
                {
                    if (e.success)
                    {
                        _ = _dialogService.ShowAlertAsync("Write Config Word SUCCESS!", "", "OK");
                    }
                    else
                    {
                        switch (_accessMode)
                        {
                            case 2:
                                _ = _dialogService.ShowAlertAsync("write Config Word in Normal mode FAIL, please try read in protect mode!!!!!!", "", "OK");
                                break;

                            case 4:
                            case 5:
                                _ = _dialogService.ShowAlertAsync("write Config Word in protect mode FAIL!!!!!!", "", "OK");
                                break;
                        }
                    }
                }

                _accessMode = 0;
            });
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Reads the config word of the tag in the normal mode.
        /// </summary>
        [RelayCommand]
        private async Task NormalReadConfigWord()
        {
            if (!await CheckReaderIsIdleAsync())
                return;

            SelectNormalTag(EntrySelectedEPC);

            GlobalVariable._reader.rfid.Options.TagRead.bank = CSLibrary.Constants.MemoryBank.BANK0;
            GlobalVariable._reader.rfid.Options.TagRead.offset = 4;
            GlobalVariable._reader.rfid.Options.TagRead.count = 1;
            GlobalVariable._reader.rfid.Options.TagRead.accessPassword = GetPassword();

            _accessMode = 1;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ);
        }

        /// <summary>
        /// Writes the config word of the tag in the normal mode.
        /// </summary>
        [RelayCommand]
        private async Task NormalWriteConfigWord()
        {
            if (!await CheckReaderIsIdleAsync())
                return;

            var password = GetPassword();

            if (password == 0)
            {
                await _dialogService.ShowAlertAsync("Password can not all zero!!!", "", "OK");

                return;
            }

            SelectNormalTag(EntrySelectedEPC);

            var configWord = GetConfigWord();

            GlobalVariable._reader.rfid.Options.TagWrite.bank = CSLibrary.Constants.MemoryBank.BANK0;
            GlobalVariable._reader.rfid.Options.TagWrite.offset = 4;
            GlobalVariable._reader.rfid.Options.TagWrite.count = 1;
            GlobalVariable._reader.rfid.Options.TagWrite.pData = new UInt16[1] { configWord };
            GlobalVariable._reader.rfid.Options.TagWrite.accessPassword = password;

            _accessMode = 2;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE);
        }

        /// <summary>
        /// Reads the config word of the tag in the protected mode.
        /// </summary>
        [RelayCommand]
        private async Task ProtectReadConfigWord()
        {
            if (!await CheckReaderIsIdleAsync())
                return;

            var password = GetPassword();

            if (password == 0)
            {
                await _dialogService.ShowAlertAsync("Password can not all zero!!!", "", "OK");

                return;
            }

            SelectProtectTag(EntrySelectedEPC, password);

            GlobalVariable._reader.rfid.Options.TagRead.bank = CSLibrary.Constants.MemoryBank.BANK0;
            GlobalVariable._reader.rfid.Options.TagRead.offset = 4;
            GlobalVariable._reader.rfid.Options.TagRead.count = 1;
            GlobalVariable._reader.rfid.Options.TagRead.accessPassword = password;

            _accessMode = 3;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_READ);
        }

        /// <summary>
        /// Writes the config word of the tag in the protected mode.
        /// </summary>
        [RelayCommand]
        private async Task ProtectWriteConfigWord()
        {
            if (!await CheckReaderIsIdleAsync())
                return;

            var password = GetPassword();

            SelectProtectTag(EntrySelectedEPC, password);

            var configWord = GetConfigWord();

            GlobalVariable._reader.rfid.Options.TagWrite.bank = CSLibrary.Constants.MemoryBank.BANK0;
            GlobalVariable._reader.rfid.Options.TagWrite.offset = 4;
            GlobalVariable._reader.rfid.Options.TagWrite.count = 1;
            GlobalVariable._reader.rfid.Options.TagWrite.pData = new UInt16[1] { configWord };
            GlobalVariable._reader.rfid.Options.TagWrite.accessPassword = password;

            _accessMode = 4;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE);
        }

        /// <summary>
        /// Makes an invisible tag visible again, it writes a config word of zero in the protected
        /// mode.
        /// </summary>
        [RelayCommand]
        private async Task ResumeInvisibleTagToNormal()
        {
            if (!await CheckReaderIsIdleAsync())
                return;

            var password = GetPassword();

            if (password == 0)
            {
                await _dialogService.ShowAlertAsync("Password can not all zero!!!", "", "OK");

                return;
            }

            SelectProtectTag(EntrySelectedEPC, password);

            UInt16 configWord = 0x0000;

            GlobalVariable._reader.rfid.Options.TagWrite.bank = CSLibrary.Constants.MemoryBank.BANK0;
            GlobalVariable._reader.rfid.Options.TagWrite.offset = 4;
            GlobalVariable._reader.rfid.Options.TagWrite.count = 1;
            GlobalVariable._reader.rfid.Options.TagWrite.pData = new UInt16[1] { configWord };
            GlobalVariable._reader.rfid.Options.TagWrite.accessPassword = password;

            _accessMode = 5;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_WRITE);
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// The reader can only run one access at a time, the user is told when it is busy.
        /// </summary>
        private async Task<bool> CheckReaderIsIdleAsync()
        {
            if (GlobalVariable._reader.rfid.State != CSLibrary.Constants.RFState.IDLE)
            {
                await _dialogService.ShowAlertAsync("Reader is busy now, please try later.", "", "OK");

                return false;
            }

            return true;
        }

        /// <summary>
        /// Returns the access password of the tag, it is a hexadecimal value.
        /// </summary>
        private uint GetPassword()
        {
            if (!uint.TryParse(EntrySelectedPWD, System.Globalization.NumberStyles.HexNumber, null, out var password))
                return 0;

            return password;
        }

        /// <summary>
        /// Selects the tag of the EPC in the normal mode.
        /// </summary>
        private void SelectNormalTag(string epc)
        {
            GlobalVariable._reader.rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
            GlobalVariable._reader.rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
            GlobalVariable._reader.rfid.Options.TagSelected.epcMask = new S_MASK(epc);
            GlobalVariable._reader.rfid.Options.TagSelected.epcMaskOffset = 0;
            GlobalVariable._reader.rfid.Options.TagSelected.epcMaskLength = (uint)(epc.Length) * 4;

            GlobalVariable._reader.rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);
        }

        /// <summary>
        /// Selects the tag of the EPC in the protected mode, the PIN of the tag is the first
        /// criterion of the selection.
        /// </summary>
        private void SelectProtectTag(string epc, uint password)
        {
            CSLibrary.Structures.SelectCriterion extraSlecetion = new CSLibrary.Structures.SelectCriterion();

            byte[] protectedModePIN = new byte[4];

            protectedModePIN[3] = (byte)(password);
            protectedModePIN[2] = (byte)(password >> 8);
            protectedModePIN[1] = (byte)(password >> 16);
            protectedModePIN[0] = (byte)(password >> 24);

            extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.ASLINVA_DSLINVB, 0, GlobalVariable._xerxes_delay);
            extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.BANK3, 0, 32, protectedModePIN);

            GlobalVariable._reader.rfid.SetSelectCriteria(0, extraSlecetion);

            extraSlecetion.action = new CSLibrary.Structures.SelectAction(CSLibrary.Constants.Target.SELECTED, CSLibrary.Constants.Action.ASLINVA_DSLINVB, 0, GlobalVariable._xerxes_delay);
            extraSlecetion.mask = new CSLibrary.Structures.SelectMask(CSLibrary.Constants.MemoryBank.EPC, 0x20, (uint)(epc.Length) * 4, CSLibrary.Tools.Hex.ToBytes(epc));

            GlobalVariable._reader.rfid.SetSelectCriteria(1, extraSlecetion);
        }

        /// <summary>
        /// Returns the config word of the switches of the page.
        /// </summary>
        private UInt16 GetConfigWord()
        {
            UInt16 value = 0;

            if (SwitchDisableAutoTuneIsToggled)
                value |= 0x01;

            if (SwitchEnableProtectToggled)
                value |= 0x02;

            if (SwitchEnableShortRangeIsToggled)
                value |= 0x04;

            if (SwitchEnableUnkillableIsToggled)
                value |= 0x08;

            return value;
        }

        /// <summary>
        /// Applies the config word of the tag to the switches of the page.
        /// </summary>
        private void SetConfigWord(UInt16 configWord)
        {
            SwitchDisableAutoTuneIsToggled = (configWord & 0x01) != 0x00;
            SwitchEnableProtectToggled = (configWord & 0x02) != 0x00;
            SwitchEnableShortRangeIsToggled = (configWord & 0x04) != 0x00;
            SwitchEnableUnkillableIsToggled = (configWord & 0x08) != 0x00;
        }

        #endregion
    }
}
