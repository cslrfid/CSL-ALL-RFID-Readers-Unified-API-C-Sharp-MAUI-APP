using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Impinj Special Features authenticate page.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy Xamarin.Forms/MvvmCross
    ///   ViewModelImpinjSpecialFeaturesConfig class.
    /// - The page authenticates a tag with the TAM1 and with the TAM2 command and it can send the
    ///   result of the authentication to the CSL server for the verification of the tag.
    /// - The legacy application already used CSLibrary2026, therefore every reader call is ported
    ///   one to one.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// </summary>
    public partial class ViewModelImpinjSpecialFeaturesConfig : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        /// <summary>The access password of the tag.</summary>
        private uint _accessPwd;

        /// <summary>True while the verification of the tag runs.</summary>
        private bool _tagVerificationProcess = false;

        /// <summary>The EPC of the tag that is authenticated.</summary>
        [ObservableProperty]
        public partial string EntrySelectedEPC { get; set; } = "";

        /// <summary>The access password of the tag.</summary>
        [ObservableProperty]
        public partial string EntrySelectedPWD { get; set; } = "00000000";

        /// <summary>The result of the authentication of the tag.</summary>
        [ObservableProperty]
        public partial string EntryAuthenticatedResultText { get; set; } = "";

        /// <summary>The address of the CSL server that verifies the tag.</summary>
        [ObservableProperty]
        public partial string EntryAuthServerURLText { get; set; } = "";

        /// <summary>The email of the account of the CSL server.</summary>
        [ObservableProperty]
        public partial string EntryVerificationemailText { get; set; } = "";

        /// <summary>The password of the account of the CSL server.</summary>
        [ObservableProperty]
        public partial string EntryVerificationpasswordText { get; set; } = "";

        /// <summary>The result of the verification of the tag.</summary>
        [ObservableProperty]
        public partial string EntryVerificationResultText { get; set; } = "";

        /// <summary>True when the TAM1 authenticate button can be used.</summary>
        [ObservableProperty]
        public partial bool ButtonTAM1AuthenticateIsEnabled { get; set; } = true;

        /// <summary>True when the TAM2 authenticate button can be used.</summary>
        [ObservableProperty]
        public partial bool ButtonTAM2AuthenticateIsEnabled { get; set; } = true;

        /// <summary>True when the verification button can be used.</summary>
        [ObservableProperty]
        public partial bool ButtonTagVerificationIsEnabled { get; set; } = true;

        public ViewModelImpinjSpecialFeaturesConfig(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();

            EntryAuthServerURLText = GlobalVariable._config.Impinj_AuthenticateServerURL;
            EntryVerificationemailText = GlobalVariable._config.Impinj_AuthenticateEmail;
            EntryVerificationpasswordText = GlobalVariable._config.Impinj_AuthenticatePassword;

            EnableAllButton();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            EntrySelectedEPC = GlobalVariable._SELECT_EPC;
            EntrySelectedPWD = "00000000";

            SetEvent(true);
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
        /// Called by the reader when the authentication of the tag is done.
        /// </summary>
        private void TagCompletedEvent(object sender, CSLibrary.Events.OnAccessCompletedEventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (e.access == CSLibrary.Constants.TagAccess.AUTHENTICATE && e.success)
                {
                    EntryAuthenticatedResultText = GlobalVariable._reader.rfid.Options.TagAuthenticate.pData.ToString();

                    if (_tagVerificationProcess)
                    {
                        _tagVerificationProcess = false;

                        _ = TagVerification();
                    }
                    else
                    {
                        EnableAllButton();
                    }
                }
                else
                {
                    _ = _dialogService.ShowAlertAsync("Authenticated Read ERROR!!!", "", "OK");

                    EnableAllButton();
                }
            });
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Authenticates the tag with the TAM1 command.
        /// </summary>
        [RelayCommand]
        private void AuthenticatedRead()
        {
            if (GlobalVariable._reader.rfid.State != CSLibrary.Constants.RFState.IDLE)
                return;

            DisableAllButton();

            if (!uint.TryParse(EntrySelectedPWD, System.Globalization.NumberStyles.HexNumber, null, out _accessPwd))
            {
                _ = _dialogService.ShowAlertAsync("The PIN is not valid!!!", "", "OK");

                EnableAllButton();

                return;
            }

            var rfid = GlobalVariable._reader.rfid;

            rfid.CancelAllSelectCriteria();

            rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
            rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
            rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(EntrySelectedEPC);
            rfid.Options.TagSelected.epcMaskOffset = 0;
            rfid.Options.TagSelected.epcMaskLength = (uint)rfid.Options.TagSelected.epcMask.Length * 8;
            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

            rfid.SetCurrentLinkProfile(GlobalVariable._config.RFID_Profile);

            rfid.Options.TagAuthenticate.password = _accessPwd;
            rfid.Options.TagAuthenticate.SenRep = CSLibrary.Structures.SENREP.SEND;
            rfid.Options.TagAuthenticate.IncRepLen = CSLibrary.Structures.INCREPLEN.INCLUDE;
            rfid.Options.TagAuthenticate.CSI = 1;
            rfid.Options.TagAuthenticate.Length = 0x30;
            rfid.Options.TagAuthenticate.Message = "009ca53e55ea";
            rfid.Options.TagAuthenticate.ResponseLen = 0x40;

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_AUTHENTICATE);
        }

        /// <summary>
        /// Authenticates the tag with the TAM2 command.
        /// </summary>
        [RelayCommand]
        private void TAM2Authenticate()
        {
            if (GlobalVariable._reader.rfid.State != CSLibrary.Constants.RFState.IDLE)
                return;

            DisableAllButton();

            if (!uint.TryParse(EntrySelectedPWD, System.Globalization.NumberStyles.HexNumber, null, out _accessPwd))
            {
                _ = _dialogService.ShowAlertAsync("The PIN is not valid!!!", "", "OK");

                EnableAllButton();

                return;
            }

            var rfid = GlobalVariable._reader.rfid;

            rfid.CancelAllSelectCriteria();

            rfid.Options.TagSelected.flags = CSLibrary.Constants.SelectMaskFlags.ENABLE_TOGGLE;
            rfid.Options.TagSelected.bank = CSLibrary.Constants.MemoryBank.EPC;
            rfid.Options.TagSelected.epcMask = new CSLibrary.Structures.S_MASK(EntrySelectedEPC);
            rfid.Options.TagSelected.epcMaskOffset = 0;
            rfid.Options.TagSelected.epcMaskLength = (uint)rfid.Options.TagSelected.epcMask.Length * 8;
            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_SELECTED);

            rfid.SetCurrentLinkProfile(GlobalVariable._config.RFID_Profile);

            rfid.Options.TagAuthenticate.password = _accessPwd;
            rfid.Options.TagAuthenticate.SenRep = CSLibrary.Structures.SENREP.SEND;
            rfid.Options.TagAuthenticate.IncRepLen = CSLibrary.Structures.INCREPLEN.INCLUDE;
            rfid.Options.TagAuthenticate.CSI = 1;
            rfid.Options.TagAuthenticate.Length = 0x30;
            rfid.Options.TagAuthenticate.Message = "049ca53e55ea";
            rfid.Options.TagAuthenticate.ResponseLen = 0x80;

            rfid.StartOperation(CSLibrary.Constants.Operation.TAG_AUTHENTICATE);
        }

        /// <summary>
        /// Sends the result of the authentication to the CSL server, the server verifies the tag.
        /// </summary>
        [RelayCommand]
        private void SentToServer()
        {
            DisableAllButton();

            _tagVerificationProcess = true;

            EntryVerificationResultText = "";

            // Tag Verification Only support TAM1 Authenticated
            AuthenticatedRead();
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Disables the buttons of the page while the reader or the server is busy.
        /// </summary>
        private void DisableAllButton()
        {
            ButtonTAM1AuthenticateIsEnabled = false;
            ButtonTAM2AuthenticateIsEnabled = false;
            ButtonTagVerificationIsEnabled = false;
        }

        /// <summary>
        /// Enables the buttons of the page.
        /// </summary>
        private void EnableAllButton()
        {
            ButtonTAM1AuthenticateIsEnabled = true;
            ButtonTAM2AuthenticateIsEnabled = true;
            ButtonTagVerificationIsEnabled = true;
        }

        /// <summary>
        /// Verifies the tag with the CSL server.
        /// </summary>
        private async Task TagVerification()
        {
            try
            {
                if (string.IsNullOrEmpty(EntryAuthenticatedResultText))
                {
                    await _dialogService.ShowAlertAsync("Authenticated Result CANNOT empty!!!", "", "OK");

                    return;
                }

                if (EntryAuthenticatedResultText.Length != 16)
                {
                    await _dialogService.ShowAlertAsync("ONLY SUPPORT TAM1 !!!", "", "OK");

                    return;
                }

                var token = await LoginCSLServer(EntryVerificationemailText, EntryVerificationpasswordText);

                if (token == null)
                {
                    await _dialogService.ShowAlertAsync("User Name and password error, can not get token from server!!!", "", "OK");

                    return;
                }

                var check = await VerifyTag(token, GlobalVariable._SELECT_TID, "009ca53e55ea", EntryAuthenticatedResultText);

                if (check)
                {
                    EntryVerificationResultText = "Valid";

                    await _dialogService.ShowAlertAsync("Authenticate Result Valid !!!", "", "OK");
                }
                else
                {
                    EntryVerificationResultText = "NOT Valid";

                    await _dialogService.ShowAlertAsync("Authenticate Result NOT Valid !!!", "", "OK");
                }
            }
            finally
            {
                EnableAllButton();
            }
        }

        /// <summary>
        /// Logs into the CSL server and returns its token.
        /// </summary>
        private async Task<string?> LoginCSLServer(string email, string password)
        {
            try
            {
                string LoginAddress = EntryAuthServerURLText + "/api/Auth/login";

                RESTfulLoginDetail logindata = new RESTfulLoginDetail();
                logindata.email = email;
                logindata.password = password;

                string JSONdata = JsonSerializer.Serialize(logindata);

                var uri1 = new Uri(string.Format(LoginAddress, string.Empty));
                var content1 = new StringContent(JSONdata, System.Text.Encoding.UTF8, "application/json");

                HttpClient client1 = new HttpClient();
                client1.MaxResponseContentBufferSize = 102400;

                HttpResponseMessage? response1 = null;

                try
                {
                    response1 = await client1.PostAsync(uri1, content1);

                    if (response1.IsSuccessStatusCode)
                    {
                        var a = response1.Content;
                        var b = await a.ReadAsStringAsync();

                        return b;
                    }
                }
                catch (Exception ex1)
                {
                    System.Diagnostics.Debug.WriteLine($"Login error: {ex1.Message}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Login error: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Asks the CSL server to verify the tag.
        /// </summary>
        private async Task<bool> VerifyTag(string token, string tid, string challenge, string tagResponse)
        {
            try
            {
                string LoginAddress = EntryAuthServerURLText + "/api/ImpinjAuthentication/authenticate";

                RESTfulTagVerifyDetail[] tagVerify = new RESTfulTagVerifyDetail[1];
                tagVerify[0] = new RESTfulTagVerifyDetail
                {
                    tid = tid,
                    challenge = challenge,
                    tagResponse = tagResponse,
                };

                RESTfulImpinjAuthenticationCommand authenticationDetail = new RESTfulImpinjAuthenticationCommand
                {
                    tagVerify = tagVerify,
                };

                string JSONdata = JsonSerializer.Serialize(authenticationDetail);

                var uri1 = new Uri(string.Format(LoginAddress, string.Empty));
                var content1 = new StringContent(JSONdata, System.Text.Encoding.UTF8, "application/json");

                HttpClient client1 = new HttpClient();
                client1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                client1.MaxResponseContentBufferSize = 102400;

                HttpResponseMessage? response1 = null;

                try
                {
                    response1 = await client1.PostAsync(uri1, content1);

                    if (response1.IsSuccessStatusCode)
                    {
                        var a = response1.Content;
                        var b = await a.ReadAsStringAsync();

                        RESTfulTagValidityResponses? responses = JsonSerializer.Deserialize<RESTfulTagValidityResponses>(b);

                        if (responses?.tagValidity != null && responses.tagValidity.Count > 0)
                            return responses.tagValidity[0].tagValid;

                        return false;
                    }
                }
                catch (Exception ex1)
                {
                    System.Diagnostics.Debug.WriteLine($"Verify tag error: {ex1.Message}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Verify tag error: {ex.Message}");
            }

            return false;
        }

        #endregion

        #region RESTful models

        /// <summary>
        /// The login data of the CSL server.
        /// </summary>
        public class RESTfulLoginDetail
        {
            [JsonPropertyName("email")]
            public string? email { get; set; }

            [JsonPropertyName("password")]
            public string? password { get; set; }
        }

        /// <summary>
        /// The data of the tag that is verified by the CSL server.
        /// </summary>
        public class RESTfulTagVerifyDetail
        {
            [JsonPropertyName("tid")]
            public string? tid { get; set; }

            [JsonPropertyName("challenge")]
            public string? challenge { get; set; }

            [JsonPropertyName("tagResponse")]
            public string? tagResponse { get; set; }
        }

        /// <summary>
        /// The command that the CSL server receives.
        /// </summary>
        public class RESTfulImpinjAuthenticationCommand
        {
            [JsonPropertyName("tagVerify")]
            public RESTfulTagVerifyDetail[]? tagVerify { get; set; }

            [JsonPropertyName("sendSignature")]
            public bool sendSignature { get; set; } = true;

            [JsonPropertyName("sendSalt")]
            public bool sendSalt { get; set; } = true;

            [JsonPropertyName("sendTime")]
            public bool sendTime { get; set; } = true;
        }

        /// <summary>
        /// The validity of one tag of the answer of the CSL server.
        /// </summary>
        public class RESTfulTagValidityDetail
        {
            [JsonPropertyName("tid")]
            public string? tid { get; set; }

            [JsonPropertyName("tagValid")]
            public bool tagValid { get; set; }
        }

        /// <summary>
        /// The answer of the CSL server.
        /// </summary>
        public class RESTfulTagValidityResponses
        {
            [JsonPropertyName("tagValidity")]
            public List<RESTfulTagValidityDetail>? tagValidity { get; set; }
        }

        #endregion
    }
}
