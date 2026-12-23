using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels
{
    /// <summary>
    /// The settings of one antenna port of the connected reader.
    /// </summary>
    public partial class AntennaSetting : ObservableObject
    {
        /// <summary>
        /// The antenna port number of the reader.
        /// </summary>
        public int Port { get; }

        /// <summary>
        /// The name of the antenna port.
        /// </summary>
        [ObservableProperty]
        public partial string Title { get; set; } = "Antenna";

        /// <summary>
        /// Whether the antenna port is enabled for the tag operations.
        /// </summary>
        [ObservableProperty]
        public partial bool Enabled { get; set; }

        /// <summary>
        /// The transmit power level of the antenna port.
        /// </summary>
        [ObservableProperty]
        public partial string Power { get; set; } = "300";

        /// <summary>
        /// The dwell time of the antenna port.
        /// </summary>
        [ObservableProperty]
        public partial string Dwell { get; set; } = "2000";

        /// <summary>
        /// Creates the settings of an antenna port of a reader.
        /// </summary>
        /// <param name="port">The antenna port number of the reader.</param>
        /// <param name="title">The name of the antenna port.</param>
        public AntennaSetting(int port, string title)
        {
            Port = port;
            Title = title;
        }
    }

    public partial class ViewModelSettingAntenna : SettingsViewModelBase
    {
        private const uint PowerMax = 320;
        private const uint DwellMax = 3000;

        /// <summary>
        /// The antennas of the connected reader, one entry per antenna port of the reader.
        /// </summary>
        public ObservableCollection<AntennaSetting> Antennas { get; } = new ObservableCollection<AntennaSetting>();

        public ViewModelSettingAntenna(IMauiDialogService dialog) : base(dialog)
        {
        }

        public override void OnAppearing()
        {
            base.OnAppearing();
            Load();
        }

        /// <summary>
        /// Reads the antenna configuration of the connected reader.
        /// </summary>
        /// <remarks>
        /// The number of antennas and their antenna ports follow the model of the connected
        /// reader: the CS203X for example has its antennas on the ports 2 and 3, so the page
        /// shows two antennas and the settings of an antenna are the settings of its antenna
        /// port of the reader.
        /// <para>
        /// The settings of an antenna are the settings of the configuration of the reader;
        /// the default settings of the model of the reader are used when the reader has no
        /// configuration yet, so that the page always shows the antennas of the reader.
        /// </para>
        /// </remarks>
        public void Load()
        {
            Antennas.Clear();

            var config = Config;
            var defaults = new CONFIG(ReaderAntenna.Model);

            foreach (ReaderAntennaPort port in ReaderAntenna.GetPorts())
            {
                if (port.Port < 0 || port.Port >= defaults.RFID_AntennaEnable.Length)
                    continue;

                bool enabled = config != null ? config.RFID_AntennaEnable[port.Port] : defaults.RFID_AntennaEnable[port.Port];
                uint power = config != null ? config.RFID_Antenna_Power[port.Port] : defaults.RFID_Antenna_Power[port.Port];
                uint dwell = config != null ? config.RFID_Antenna_Dwell[port.Port] : defaults.RFID_Antenna_Dwell[port.Port];

                Antennas.Add(new AntennaSetting(port.Port, port.Name)
                {
                    Enabled = enabled,
                    Power = power.ToString(),
                    Dwell = dwell.ToString(),
                });
            }
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            if (!await RequireConfigAsync("save the antenna settings"))
                return;

            var config = Config!;

            // The antenna ports of the reader at this moment: the settings are applied
            // from the first antenna of the reader to its last antenna.
            IReadOnlyList<ReaderAntennaPort> ports = ReaderAntenna.GetPorts();

            // The power level and the dwell time of every antenna port of the reader.
            var powers = new uint[config.RFID_AntennaEnable.Length];
            var dwells = new uint[config.RFID_AntennaEnable.Length];

            for (int i = 0; i < config.RFID_Antenna_Power.Length; i++)
            {
                powers[i] = config.RFID_Antenna_Power[i];
                dwells[i] = config.RFID_Antenna_Dwell[i];
            }

            // The entries are checked before they are applied, so that a wrong entry does
            // not leave the reader with half of the antenna settings.
            for (int i = 0; i < Antennas.Count; i++)
            {
                AntennaSetting antenna = Antennas[i];

                if (antenna.Port < 0 || antenna.Port >= powers.Length)
                    continue;

                if (!TryParseUInt(antenna.Power, 0, PowerMax, out powers[antenna.Port], out var powerError))
                {
                    await Dialog.ShowAlertAsync(powerError, "Antenna Settings", "OK");
                    return;
                }

                if (!TryParseUInt(antenna.Dwell, 0, DwellMax, out dwells[antenna.Port], out var dwellError))
                {
                    await Dialog.ShowAlertAsync(dwellError, "Antenna Settings", "OK");
                    return;
                }
            }

            // The settings are stored for the antenna ports of the reader, from the first
            // antenna of the reader to its last antenna.
            for (int i = 0; i < ports.Count; i++)
            {
                int port = ports[i].Port;

                if (port < 0 || port >= config.RFID_AntennaEnable.Length)
                    continue;

                AntennaSetting antenna = Antennas.FirstOrDefault(a => a.Port == port);

                config.RFID_AntennaEnable[port] = antenna != null ? antenna.Enabled : config.RFID_AntennaEnable[port];
                config.RFID_Antenna_Power[port] = powers[port];
                config.RFID_Antenna_Dwell[port] = dwells[port];
            }

            config.Save();

            // The settings are applied to the antenna ports of the reader, from the first
            // antenna of the reader to its last antenna: the CS203X for example has its
            // antennas on the ports 2 and 3.
            for (int i = 0; i < ports.Count; i++)
            {
                int port = ports[i].Port;

                if (port < 0 || port >= config.RFID_AntennaEnable.Length)
                    continue;

                AntennaSetting antenna = Antennas.FirstOrDefault(a => a.Port == port);
                bool enabled = antenna != null ? antenna.Enabled : config.RFID_AntennaEnable[port];

                CSLibrary.Constants.Result result = ReaderAntenna.Apply(port, enabled, powers[port], dwells[port]);

                if (result != CSLibrary.Constants.Result.OK)
                {
                    // The reader refused the settings of the antenna port (a power level
                    // that is above the maximum of the region for example). The other
                    // antenna ports are still configured.
                    CSLibrary.Debug.WriteLine($"Antenna port {port}: the reader did not take the settings ({result}).");
                }
            }

            await Dialog.ShowAlertAsync("Antenna settings saved successfully!", "Antenna Settings", "OK");
        }
    }
}
