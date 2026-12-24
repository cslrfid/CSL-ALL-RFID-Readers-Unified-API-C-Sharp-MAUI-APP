using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Models;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// View model of the Barcode Scan page.
    ///
    /// Notes:
    /// - This is the MAUI port of the barcode part of the legacy Xamarin.Forms
    ///   ViewModelInventorynScan class.
    /// - All reader interaction goes through GlobalVariable._reader, the single shared reader
    ///   instance used by the whole application.
    /// - All user facing messages go through <see cref="IMauiDialogService"/>, never through
    ///   Page.DisplayAlert directly.
    /// - The barcode scanner module only exists in some readers. The page is only added to
    ///   the inventory tabs when <see cref="GlobalVariable.HasBarcodeModule"/> is true.
    /// </summary>
    public partial class ViewModelBarcodeScan : ObservableObject
    {
        private readonly IMauiDialogService _dialogService;

        /// <summary>True while the barcode scanner of the reader is running.</summary>
        private bool _scanning;

        /// <summary>The decoded barcodes and how many times each of them has been read.</summary>
        public ObservableCollection<BarcodeInfo> BarcodeData { get; } = new ObservableCollection<BarcodeInfo>();

        /// <summary>The caption of the button that starts and stops the scan.</summary>
        [ObservableProperty]
        public partial string StartScanButtonText { get; set; } = "Start Scan";

        public ViewModelBarcodeScan(IMauiDialogService dialogService)
        {
            _dialogService = dialogService ?? new MauiDialogService();
        }

        #region Lifecycle

        public void OnAppearing()
        {
            try
            {
                var barcode = GlobalVariable._reader.barcode;

                // Cancel the barcode event handler of the page that was shown before this one and
                // subscribe to the decoded barcode notifications of the reader.
                barcode.ClearEventHandler();
                barcode.OnCapturedNotify += OnBarcodeCaptured;

                // The fast barcode mode makes the scanner decode without the aiming delay. It is
                // only useful while the barcode page is the visible page.
                barcode.FastBarcodeMode(true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Barcode page appearing error: {ex.Message}");
            }
        }

        public void OnDisappearing()
        {
            try
            {
                StopScan();

                var barcode = GlobalVariable._reader.barcode;

                barcode.ClearEventHandler();
                barcode.FastBarcodeMode(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Barcode page disappearing error: {ex.Message}");
            }
        }

        #endregion

        #region Event handling

        /// <summary>
        /// Called by the reader when a barcode has been decoded.
        /// </summary>
        private void OnBarcodeCaptured(object? sender, CSLibrary.Barcode.BarcodeEventArgs e)
        {
            if (e.MessageType != CSLibrary.Barcode.Constants.MessageType.DEC_MSG)
                return;

            if (e.Message is not CSLibrary.Barcode.Structures.DecodeMessage decodeMessage)
                return;

            MainThread.BeginInvokeOnMainThread(() => AddOrUpdateBarcodeData(decodeMessage.pchMessage));
        }

        /// <summary>
        /// Adds the decoded barcode to the list, or increases the read counter when the same
        /// barcode has already been read.
        /// </summary>
        private void AddOrUpdateBarcodeData(string code)
        {
            if (string.IsNullOrEmpty(code))
                return;

            foreach (var item in BarcodeData)
            {
                if (item.Code == code)
                {
                    item.Count++;
                    return;
                }
            }

            BarcodeData.Insert(0, new BarcodeInfo
            {
                Code = code,
                Count = 1,
                TimeOfRead = DateTime.Now
            });
        }

        #endregion

        #region Command Implementations

        /// <summary>
        /// Starts the barcode scanner, or stops it when the scan is already running.
        /// </summary>
        [RelayCommand]
        private async Task StartScanButtonAsync()
        {
            if (_scanning)
            {
                StopScan();
                return;
            }

            if (GlobalVariable._reader.BLEBusy)
            {
                await _dialogService.ShowToastAsync("Configuring Reader, Please Wait", ToastLevel.Info, 1000);
                return;
            }

            if (!GlobalVariable.HasBarcodeModule)
            {
                await _dialogService.ShowAlertAsync("Barcode module not exists", "", "OK");
                return;
            }

            var config = GlobalVariable._config;

            if (config != null && config.RFID_Vibration)
                GlobalVariable._reader.barcode.VibratorOn(CSLibrary.BarcodeReader.VIBRATORMODE.BAROCDEGOODREAD, config.RFID_VibrationTime);

            GlobalVariable._reader.barcode.Start();

            _scanning = true;
            StartScanButtonText = "Stop Scan";
        }

        /// <summary>
        /// Removes every barcode from the list.
        /// </summary>
        [RelayCommand]
        private Task ClearButtonAsync()
        {
            BarcodeData.Clear();

            return Task.CompletedTask;
        }

        /// <summary>
        /// Uploads the decoded barcodes to the configured cloud server.
        /// </summary>
        [RelayCommand]
        private async Task SendButtonAsync()
        {
            if (BarcodeData.Count == 0)
            {
                await _dialogService.ShowAlertAsync("No barcode data to send!", "Cloud Server", "OK");
                return;
            }

            var config = GlobalVariable._config;

            if (config == null)
            {
                await _dialogService.ShowAlertAsync("Reader NOT connected\n\nPlease connect to reader first!!!", "Reader Not Connected", "OK");
                return;
            }

            if (!config.RFID_SavetoCloud)
            {
                await _dialogService.ShowAlertAsync("Save to cloud is turned off.", "Cloud Server", "OK");
                return;
            }

            var header = InventoryDataService.BuildHeader((ushort)BarcodeData.Count);

            foreach (var item in BarcodeData)
            {
                header.tags.Add(new CloudDataDetail
                {
                    pc = "",
                    epc = item.Code,
                    timeOfRead = item.TimeOfRead.ToString("yyyy/MM/dd HH:mm:ss.fff"),
                    timeZone = item.TimeOfRead.ToString("zzz")
                });
            }

            var json = InventoryDataService.BuildJson(header);

            // The "Params" protocol sends the payload in the query string, the "Body" protocol
            // sends it as the request body.
            var result = await InventoryDataService.PostToCloudAsync(config.RFID_IPAddress, json, config.RFID_CloudProtocol != 0);

            await _dialogService.ShowAlertAsync(result.Message, "Cloud Server", "OK");
        }

        /// <summary>
        /// Shares the decoded barcodes through the share sheet of the operating system.
        /// </summary>
        [RelayCommand]
        private async Task ShareButtonAsync()
        {
            if (BarcodeData.Count == 0)
            {
                await _dialogService.ShowAlertAsync("No barcode data to share!", "Share", "OK");
                return;
            }

            var format = GlobalVariable._config?.RFID_ShareFormat ?? InventoryDataService.FormatJson;

            var (text, title) = BuildShareContent(format);

            try
            {
                await Share.RequestAsync(text, title);
            }
            catch (Exception ex)
            {
                await _dialogService.ShowAlertAsync("Fail to share the data !!!!!" + Environment.NewLine + ex.Message, "Share", "OK");
            }
        }

        /// <summary>
        /// Writes the decoded barcodes to a file.
        /// </summary>
        [RelayCommand]
        private async Task SaveButtonAsync()
        {
            if (BarcodeData.Count == 0)
            {
                await _dialogService.ShowAlertAsync("No barcode data to save!", "Save", "OK");
                return;
            }

            var format = GlobalVariable._config?.RFID_ShareFormat ?? InventoryDataService.FormatJson;

            var (text, _) = BuildShareContent(format);

            var fileName = "BarcodeData-" + DateTime.Now.ToString("yyyyMMddHHmmss") + "." + InventoryDataService.GetFileExtension(format);

            // Android 9 and older need the storage permission to write the file into the public
            // documents folder of the device.
            if (!await PermissionService.RequestStoragePermissionAsync())
            {
                await _dialogService.ShowAlertAsync("The storage permission is required to save the file.", "Save", "OK");
                return;
            }

            var path = await InventoryDataService.WriteFileAsync(fileName, text);

            if (path == null)
            {
                await _dialogService.ShowAlertAsync("Fail to save the file !!!!!", "Save", "OK");
                return;
            }

            await _dialogService.ShowAlertAsync("File saved : " + path, "Save", "OK");
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Stops the barcode scanner of the reader.
        /// </summary>
        private void StopScan()
        {
            if (!_scanning)
                return;

            _scanning = false;
            StartScanButtonText = "Start Scan";

            try
            {
                GlobalVariable._reader.barcode.Stop();

                var config = GlobalVariable._config;

                if (config != null && config.RFID_Vibration)
                    GlobalVariable._reader.barcode.VibratorOff();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the barcode scanner error: {ex.Message}");
            }
        }

        /// <summary>
        /// The payload of the decoded barcodes in the requested format, together with the title
        /// of the share sheet.
        /// </summary>
        private (string Text, string Title) BuildShareContent(int format)
        {
            var details = new List<CloudDataDetail>();

            foreach (var item in BarcodeData)
            {
                details.Add(new CloudDataDetail
                {
                    pc = "",
                    epc = item.Code,
                    timeOfRead = item.TimeOfRead.ToString("yyyy/MM/dd HH:mm:ss.fff"),
                    timeZone = item.TimeOfRead.ToString("zzz")
                });
            }

            switch (format)
            {
                case InventoryDataService.FormatCsv:
                    return (InventoryDataService.BuildCsv(details), InventoryDataService.GetShareTitle(format, "CS108 barcode list"));

                case InventoryDataService.FormatExcelCsv:
                    return (InventoryDataService.BuildExcelCsv(details), InventoryDataService.GetShareTitle(format, "CS108 barcode list"));

                default:
                    var header = InventoryDataService.BuildHeader((ushort)BarcodeData.Count);
                    header.tags.AddRange(details);

                    return (InventoryDataService.BuildJson(header), InventoryDataService.GetShareTitle(format, "CS108 barcode list"));
            }
        }

        #endregion
    }
}
