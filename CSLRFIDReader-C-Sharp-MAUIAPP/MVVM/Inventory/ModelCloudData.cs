using System.Collections.Generic;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Models
{
    /// <summary>
    /// The header of the payload that is sent to the cloud server.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy RESTfulHeader class of the Xamarin.Forms
    ///   application. The member names are kept identical so that the server sees the same
    ///   JSON document as it did with the legacy application.
    /// </summary>
    public class CloudDataHeader
    {
        public ushort sequenceNumber { get; set; }
        public string rfidReaderName { get; set; } = "";
        public string rfidReaderSerialNumber { get; set; } = "";
        public string rfidReaderInternalSerialNumber { get; set; } = "";
        public ushort numberOfTags { get; set; }
        public List<CloudDataDetail> tags { get; set; } = new List<CloudDataDetail>();
    }

    /// <summary>
    /// One scanned item of the cloud payload. For the barcode scan page the pc is empty and
    /// the epc carries the decoded barcode.
    ///
    /// Notes:
    /// - This is the MAUI port of the legacy RESTfulSDetail class.
    /// </summary>
    public class CloudDataDetail
    {
        public string pc { get; set; } = "";
        public string epc { get; set; } = "";
        public string timeOfRead { get; set; } = "";
        public string timeZone { get; set; } = "";
    }
}
