using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CSLHandheldReader_C_Sharp_MAUIAPP.Models;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// The result of a cloud server upload.
    /// </summary>
    public class CloudPostResult
    {
        /// <summary>True when the server answered with a success status code.</summary>
        public bool Success { get; init; }

        /// <summary>The message shown to the user: the server answer or the failure reason.</summary>
        public string Message { get; init; } = "";
    }

    /// <summary>
    /// Builds and transports the export payloads of the inventory and the barcode scan pages.
    ///
    /// Notes:
    /// - The payload format is selected by CONFIG.RFID_ShareFormat: 0 = JSON, 1 = CSV and
    ///   2 = Excel CSV, exactly like in the legacy Xamarin.Forms application.
    /// - The cloud upload honours CONFIG.RFID_SavetoCloud, CONFIG.RFID_CloudProtocol
    ///   (0 = the payload is sent in the body, 1 = the payload is sent in the query string)
    ///   and CONFIG.RFID_IPAddress.
    /// </summary>
    public static class InventoryDataService
    {
        /// <summary>The payload is a JSON document.</summary>
        public const int FormatJson = 0;

        /// <summary>The payload is a plain CSV document.</summary>
        public const int FormatCsv = 1;

        /// <summary>The payload is a CSV document that Excel opens without interpreting the values.</summary>
        public const int FormatExcelCsv = 2;

        /// <summary>The path fragment the CSL demo cloud expects for the tag data.</summary>
        private const string CslCloudTagDataPath = "/create-update-delete/update-entity/tagdata";

        /// <summary>The host part of the CSL demo cloud address.</summary>
        private const string CslCloudHost = "democloud.convergence.com.hk";

        /// <summary>
        /// The file extension that belongs to the given payload format.
        /// </summary>
        public static string GetFileExtension(int format) => format switch
        {
            FormatJson => "json",
            FormatCsv => "csv",
            FormatExcelCsv => "csv",
            _ => "txt"
        };

        /// <summary>
        /// The title of the share sheet that belongs to the given payload format.
        /// </summary>
        public static string GetShareTitle(int format, string itemName) => format switch
        {
            FormatJson => itemName,
            FormatCsv => itemName + ".csv",
            FormatExcelCsv => itemName + ".csv",
            _ => itemName
        };

        /// <summary>
        /// The JSON document of the given header.
        /// </summary>
        public static string BuildJson(CloudDataHeader header) => JsonSerializer.Serialize(header);

        /// <summary>
        /// The plain CSV document of the given items.
        /// </summary>
        public static string BuildCsv(IEnumerable<CloudDataDetail> details)
        {
            var sb = new StringBuilder();

            foreach (var detail in details)
            {
                sb.Append(detail.pc).Append(',');
                sb.Append(detail.epc).Append(',');
                sb.Append(detail.timeOfRead).Append(',');
                sb.Append(detail.timeZone);
                sb.Append(Environment.NewLine);
            }

            return sb.ToString();
        }

        /// <summary>
        /// The CSV document of the given items in the Excel safe form: every value is written
        /// as a formula so that Excel does not convert the identifiers into numbers or dates.
        /// </summary>
        public static string BuildExcelCsv(IEnumerable<CloudDataDetail> details)
        {
            var sb = new StringBuilder();

            foreach (var detail in details)
            {
                sb.Append('=').Append('"').Append(detail.pc).Append('"').Append(',');
                sb.Append('=').Append('"').Append(detail.epc).Append('"').Append(',');
                sb.Append('=').Append('"').Append(detail.timeOfRead).Append('"').Append(',');
                sb.Append('=').Append('"').Append(detail.timeZone).Append('"');
                sb.Append(Environment.NewLine);
            }

            return sb.ToString();
        }

        /// <summary>
        /// The part of the cloud payload that does not depend on the scanned items: the reader
        /// identification and the number of items.
        /// </summary>
        public static CloudDataHeader BuildHeader(ushort numberOfTags)
        {
            var reader = GlobalVariable._reader;

            var header = new CloudDataHeader
            {
                sequenceNumber = GlobalVariable._sequenceNumber++,
                rfidReaderName = SafeText(() => reader.ReaderName, ""),
                rfidReaderSerialNumber = GetReaderSerialNumber(),
                rfidReaderInternalSerialNumber = SafeText(() => reader.rfid.GetPCBAssemblyCode(), ""),
                numberOfTags = numberOfTags
            };

            return header;
        }

        /// <summary>
        /// Uploads the payload to the cloud server.
        /// </summary>
        /// <param name="url">The cloud address, as configured in the administration settings.</param>
        /// <param name="json">The JSON payload.</param>
        /// <param name="parametersInQuery">
        /// True when the payload is appended to the query string (the "Params" protocol of the
        /// legacy application), false when the payload is sent as the request body.
        /// </param>
        public static async Task<CloudPostResult> PostToCloudAsync(string url, string json, bool parametersInQuery)
        {
            if (string.IsNullOrWhiteSpace(url))
                return new CloudPostResult { Success = false, Message = "URL Fail !!!!!" };

            try
            {
                if (url.Contains(CslCloudHost, StringComparison.OrdinalIgnoreCase))
                    url += CslCloudTagDataPath;

                using var handler = new HttpClientHandler
                {
                    // The cloud servers of the legacy application use a self signed certificate.
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                };

                using var client = new HttpClient(handler)
                {
                    MaxResponseContentBufferSize = 102400
                };

                HttpResponseMessage response;

                if (parametersInQuery)
                {
                    var uri = new Uri(url + "?" + json);
                    response = await client.PostAsync(uri, new StringContent("", Encoding.UTF8, "application/json"));
                }
                else
                {
                    var uri = new Uri(url);
                    response = await client.PostAsync(uri, new StringContent(json, Encoding.UTF8, "application/json"));
                }

                using (response)
                {
                    var body = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                        return new CloudPostResult { Success = true, Message = "Success Save to Cloud Server : " + body };

                    return new CloudPostResult
                    {
                        Success = false,
                        Message = "Fail to Save to Cloud Server !!!!!" + Environment.NewLine + body
                    };
                }
            }
            catch (Exception ex)
            {
                return new CloudPostResult
                {
                    Success = false,
                    Message = "Fail to Save to Cloud Server !!!!!" + Environment.NewLine + ex.Message
                };
            }
        }

        /// <summary>
        /// Writes the payload to a file and returns the full path of the written file, or null
        /// when the file could not be written.
        ///
        /// Notes:
        /// - On Android the file belongs into the documents folder of the device. Android 9 and
        ///   older write it directly into the public documents folder, there the storage
        ///   permission of the manifest is needed (see Services\PermissionService.cs). From
        ///   Android 10 on the scoped storage of Android protects the public folders of the
        ///   device, so the file dialog of Android asks the user where the file belongs
        ///   (Platforms\Android\DocumentSaveHelper.cs).
        /// - On the other platforms the file is written into the documents folder of the user.
        ///   The caller shows the returned path to the user.
        /// </summary>
        public static async Task<string?> WriteFileAsync(string fileName, string content)
        {
#if ANDROID
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                // Android 10 and newer: the user says where the file belongs.
                try
                {
                    var uri = await DocumentSaveHelper.PickSaveLocationAsync(fileName, GetMimeType(fileName));

                    if (uri == null)
                    {
                        // The user cancelled the dialog: nothing is written.
                        return null;
                    }

                    var resolver = Android.App.Application.Context?.ContentResolver;

                    if (resolver == null)
                        return null;

                    using (var stream = resolver.OpenOutputStream(uri))
                    {
                        if (stream == null)
                            return null;

                        using (var writer = new StreamWriter(stream))
                        {
                            await writer.WriteAsync(content);
                        }
                    }

                    return uri.ToString();
                }
                catch (Exception)
                {
                    // The file dialog is not available, fall through to the next location.
                }
            }
            else
            {
                // Android 9 and older: the public documents folder of the device. The storage
                // permission of the manifest is needed for that.
                try
                {
                    var documents = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDocuments);

                    if (documents != null && !string.IsNullOrEmpty(documents.Path))
                    {
                        Directory.CreateDirectory(documents.Path);

                        var path = Path.Combine(documents.Path, fileName);
                        await File.WriteAllTextAsync(path, content);

                        return path;
                    }
                }
                catch (Exception)
                {
                    // The public documents folder is not available, fall through to the next location.
                }
            }
#endif

            foreach (var directory in GetCandidateDirectories())
            {
                try
                {
                    Directory.CreateDirectory(directory);

                    var path = Path.Combine(directory, fileName);
                    await File.WriteAllTextAsync(path, content);

                    return path;
                }
                catch (Exception)
                {
                    // Try the next candidate location.
                }
            }

            return null;
        }

        /// <summary>
        /// The type of an export file, for the file dialog of Android.
        /// </summary>
        private static string GetMimeType(string fileName)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();

            return extension switch
            {
                ".csv" => "text/csv",
                ".json" => "application/json",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };
        }

        /// <summary>
        /// The locations the export file can be written to, in the order they are tried. They
        /// are only used when the file could not be written to the place the user has chosen.
        /// </summary>
        private static IEnumerable<string> GetCandidateDirectories()
        {
            var directories = new List<string>();

#if ANDROID
            try
            {
                // The documents folder of the app in the external storage of the device. It
                // needs no permission, but Android 11 and newer hide it from the file transfer
                // of the device.
                var context = Android.App.Application.Context;
                var documents = context.GetExternalFilesDir(Android.OS.Environment.DirectoryDocuments);

                if (documents != null && !string.IsNullOrEmpty(documents.Path))
                    directories.Add(documents.Path);
            }
            catch (Exception)
            {
                // The folder is not available, fall through to the next location.
            }
#endif

            try
            {
                var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

                if (!string.IsNullOrEmpty(documents))
                    directories.Add(documents);
            }
            catch (Exception)
            {
                // The documents folder is not available, fall through to the next location.
            }

            directories.Add(FileSystem.Current.AppDataDirectory);

            return directories;
        }

        /// <summary>
        /// The serial number of the connected reader. The legacy application used the first 13
        /// characters for the CS108 and the first 16 characters for the CS710S.
        /// </summary>
        private static string GetReaderSerialNumber()
        {
            var serialNumber = SafeText(() => GlobalVariable._reader.siliconlabIC.GetSerialNumberSync(), "");

            if (string.IsNullOrEmpty(serialNumber))
                return "";

            var modelName = SafeText(() => GlobalVariable._reader.rfid.GetModelName(), "");

            var length = modelName switch
            {
                "CS108" => 13,
                "CS710S" => 16,
                _ => serialNumber.Length
            };

            return serialNumber.Length > length ? serialNumber.Substring(0, length) : serialNumber;
        }

        /// <summary>
        /// Reads a value from the reader and falls back to the given default when the reader
        /// does not answer.
        /// </summary>
        private static string SafeText(Func<string> getter, string fallback)
        {
            try
            {
                return getter() ?? fallback;
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
