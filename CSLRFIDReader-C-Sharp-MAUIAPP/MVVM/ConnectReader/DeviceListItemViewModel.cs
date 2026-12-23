using CommunityToolkit.Mvvm.ComponentModel;
using CSLibrary.NetFinder;
using CSLibrary.Tools;
using Plugin.BLE.Abstractions.Contracts;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    public class DeviceListItemViewModel : ObservableObject
    {
        /// <summary>
        /// The reader that the unified reader search of CSLibrary2026 has found. The search
        /// reports every reader of every interface - a Bluetooth LE reader and a TCP/IP
        /// reader - together with the protocol that the reader is driven with.
        /// </summary>
        public RFIDReaderInfo Reader { get; private set; }

        /// <summary>
        /// The Bluetooth LE device of the reader - null when the reader has been found
        /// over TCP/IP.
        /// </summary>
        public IDevice? Device => Reader.NativeHandle as IDevice;

        /// <summary>
        /// The address of the reader: the IP address of a TCP/IP reader and the identifier
        /// of the Bluetooth LE stack of a Bluetooth LE reader.
        /// </summary>
        public string IP => Reader.IPAddress ?? Reader.DeviceId ?? string.Empty;

        public string IdString
        {
            get
            {
                if (Reader.Interface == READERINTERFACE.NETWORK)
                    return IP;

                string idString = (Reader.DeviceId ?? string.Empty).ToUpper();

                if (idString.Length < 12)
                    return idString;

                string macString = idString.Substring(idString.Length - 12, 2) + ":";
                macString += idString.Substring(idString.Length - 10, 2) + ":";
                macString += idString.Substring(idString.Length - 8, 2) + ":";
                macString += idString.Substring(idString.Length - 6, 2) + ":";
                macString += idString.Substring(idString.Length - 4, 2) + ":";
                macString += idString.Substring(idString.Length - 2, 2);
                return macString;
            }
        }

        /// <summary>
        /// The type of the reader: the CSL reader model number when the protocol
        /// of the reader identifies a single reader model, the reader models that
        /// can speak the protocol when the protocol is shared, and the command set
        /// family of the protocol when no reader model is known.
        /// </summary>
        /// <remarks>
        /// The library resolves the type, so every application of the reader family
        /// names a reader the same way. The reader itself does not report its
        /// model before the connection has been established, so the protocol of
        /// the search result is what the type is resolved from.
        /// </remarks>
        public string ReaderType => RFIDReaderTypeMap.GetReaderType(Reader.Protocol);

        /// <summary>
        /// The protocol of the reader. The protocol decides how the reader is connected,
        /// so it is the value that the connect method of the library takes.
        /// </summary>
        public string Protocol => Reader.Protocol.ToString();

        /// <summary>
        /// The interface the reader has been found on.
        /// </summary>
        public string ReaderInterface => Reader.Interface.ToString();

        public bool IsConnected { get; private set; }

        /// <summary>
        /// The signal strength of the reader. It is empty for the readers that have been
        /// found over TCP/IP.
        /// </summary>
        public string Rssi => Reader.Interface == READERINTERFACE.BLUETOOTH ? $"{Reader.Rssi} dBm" : string.Empty;

        public string Name => Reader.DeviceName ?? string.Empty;

        public DeviceListItemViewModel(RFIDReaderInfo reader, bool isConnected = false)
        {
            this.Reader = reader;
            this.IsConnected = isConnected;
        }

        public void Update()
        {
            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(Rssi));
        }
    }
}
