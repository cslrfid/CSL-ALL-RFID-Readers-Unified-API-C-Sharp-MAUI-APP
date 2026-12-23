using System;
using System.Collections.Generic;
using System.Linq;
using CSLibrary;
using CSLibrary.Tools;
using static CSLibrary.RFIDDEVICE;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// One antenna port of the connected reader.
    /// </summary>
    public class ReaderAntennaPort
    {
        /// <summary>
        /// The antenna port number of the reader.
        /// </summary>
        public int Port { get; }

        /// <summary>
        /// The name of the antenna port.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Creates an antenna port of a reader.
        /// </summary>
        /// <param name="port">The antenna port number of the reader.</param>
        /// <param name="name">The name of the antenna port.</param>
        public ReaderAntennaPort(int port, string name)
        {
            Port = port;
            Name = name;
        }
    }

    /// <summary>
    /// The antenna ports of the connected reader.
    /// </summary>
    /// <remarks>
    /// The antenna ports of a reader are not numbered from zero: the CS203X for example has
    /// its antennas on the ports 2 and 3. The ports of a reader model are in the hardware
    /// configuration table of the library (CSL_HARDWARE_TABLE) and the model of the
    /// connected reader is reported by the reader itself, so the settings of an antenna are
    /// always applied to the antenna port of the reader and not to the index of the antenna
    /// in the list.
    /// </remarks>
    public static class ReaderAntenna
    {
        /// <summary>
        /// The model of the connected reader, as the reader reports it.
        /// </summary>
        public static MODEL Model => GetModel();

        /// <summary>
        /// The antenna ports of the connected reader, in the order of the ports.
        /// </summary>
        /// <returns>
        /// The antenna ports of the reader model, or the ports of the antenna list of the
        /// reader when its model is not in the hardware configuration table of the library.
        /// </returns>
        public static IReadOnlyList<ReaderAntennaPort> GetPorts()
        {
            CSL_HARDWARE_TABLE.HardwareConfiguration configuration =
                CSL_HARDWARE_TABLE.GetHardwareConfiguration(GetModel());

            if (configuration != null && configuration.AntennaPorts.Count > 0)
            {
                return configuration.AntennaPorts
                    .OrderBy(antenna => antenna.PortIndex)
                    .Select(antenna => new ReaderAntennaPort(antenna.PortIndex, GetTitle(antenna)))
                    .ToList();
            }

            // The model of the reader is not in the hardware configuration table of the
            // library: the ports of the reader are the ports of its antenna list.
            IReadOnlyList<ReaderAntennaPort> ports = GetAntennaListPorts();
            if (ports.Count > 0)
                return ports;

            // The reader has not reported its antenna list yet: the number of the antenna
            // ports of the reader is the number the reader reports.
            return Enumerable.Range(0, GetAntennaPortCount())
                .Select(port => new ReaderAntennaPort(port, $"Antenna Port {port}"))
                .ToList();
        }

        /// <summary>
        /// The name of an antenna port of a reader model: the name of the port followed by
        /// the kind of the antenna of the port.
        /// </summary>
        private static string GetTitle(CSL_HARDWARE_TABLE.HwAntennaPort antenna)
        {
            switch (antenna.Type)
            {
                case CSL_HARDWARE_TABLE.ANTENNA_TYPE.INTERNAL:
                    return $"{antenna.Name} (Internal)";

                case CSL_HARDWARE_TABLE.ANTENNA_TYPE.EXTERNAL:
                    return $"{antenna.Name} (External)";

                default:
                    return antenna.Name;
            }
        }

        /// <summary>
        /// Applies the settings of one antenna port to the connected reader.
        /// </summary>
        /// <param name="port">The antenna port of the reader.</param>
        /// <param name="enabled">Whether the antenna port is enabled for the tag operations.</param>
        /// <param name="powerLevel">The transmit power level of the antenna port.</param>
        /// <param name="dwellTime">The dwell time of the antenna port.</param>
        /// <returns>
        /// The result of the library: <see cref="Result.OK"/> when the reader has taken the
        /// settings of the antenna port.
        /// </returns>
        /// <remarks>
        /// The settings are applied to the antenna port of the reader and not to the index
        /// of the antenna in the list: the CS203X for example has its antennas on the
        /// ports 2 and 3.
        /// <para>
        /// The power level, the dwell time and the state of the antenna port are applied
        /// with one command each: the antenna configuration command of the library
        /// (<see cref="RFIDReader.SetAntennaPortConfiguration(uint, AntennaPortConfig)"/>)
        /// rejects every power level of the readers that are not of the CS108 or the CS710S
        /// family, because the maximum power of those readers is not known to the unified
        /// API of the library.
        /// </para>
        /// </remarks>
        public static CSLibrary.Constants.Result Apply(int port, bool enabled, uint powerLevel, uint dwellTime)
        {
            var reader = GlobalVariable._reader;

            CSLibrary.Constants.Result result = reader.rfid.SetPowerLevel(powerLevel, port);

            if (result == CSLibrary.Constants.Result.OK)
                result = reader.rfid.SetInventoryDuration(dwellTime, (uint)port);

            if (result == CSLibrary.Constants.Result.OK)
            {
                result = reader.rfid.SetAntennaPortState((uint)port,
                    enabled ? CSLibrary.Constants.AntennaPortState.ENABLED : CSLibrary.Constants.AntennaPortState.DISABLED);
            }

            if (result != CSLibrary.Constants.Result.OK)
                return result;

            UpdateAntennaList(port, enabled, powerLevel, dwellTime);

            return CSLibrary.Constants.Result.OK;
        }

        /// <summary>
        /// Applies the dwell time of the configuration to the antenna ports of the connected
        /// reader.
        /// </summary>
        /// <param name="config">The configuration of the connected reader.</param>
        /// <returns>
        /// The result of the library: <see cref="Result.OK"/> when every antenna port of the
        /// reader has taken the dwell time of the configuration.
        /// </returns>
        /// <remarks>
        /// The dwell time of an antenna port must not be zero when the inventory round count
        /// of the port is zero as well: the reader refuses the inventory with the MAC error
        /// 0x0013 / 0x0309 ("the antenna configuration dwell time and inventory round count
        /// are both zero - which is illegal and ambiguous").
        /// <para>
        /// The reader checks the antenna configuration of <b>every</b> antenna port of the
        /// reader when an inventory starts, not only the ports of the antennas of the reader
        /// model: the dwell time is therefore written to every antenna port of the reader
        /// (the CS203X for example has its antennas on the ports 2 and 3, but the ports 0 and
        /// 1 of the reader have to be configured as well). This is the call of the legacy
        /// application, which writes the dwell time of the configuration to every antenna
        /// port of the reader.
        /// </para>
        /// </remarks>
        public static CSLibrary.Constants.Result ApplyDwellTimes(CONFIG config)
        {
            var reader = GlobalVariable._reader;

            if (config == null)
                return CSLibrary.Constants.Result.OK;

            // The dwell time of the configuration is written to every antenna port of the
            // reader: the value at the index n is the dwell time of the antenna port n.
            return reader.rfid.SetInventoryDuration(config.RFID_Antenna_Dwell);
        }

        /// <summary>
        /// Applies the power level of the configuration to the antenna ports of the connected
        /// reader.
        /// </summary>
        /// <param name="config">The configuration of the connected reader.</param>
        /// <returns>
        /// The result of the library: <see cref="Result.OK"/> when every antenna port of the
        /// reader has taken the power level of the configuration.
        /// </returns>
        /// <remarks>
        /// The power level is written to the antenna ports of the reader (0 .. antenna port
        /// count - 1), the same range the legacy application writes. This avoids leaving any
        /// reader antenna port at an unconfigured power level.
        /// </remarks>
        public static CSLibrary.Constants.Result ApplyPowerLevels(CONFIG config)
        {
            var reader = GlobalVariable._reader;

            if (config == null)
                return CSLibrary.Constants.Result.OK;

            CSLibrary.Constants.Result result = CSLibrary.Constants.Result.OK;
            int portCount = reader.rfid.GetAntennaPort();

            for (int port = 0; port < portCount && port < config.RFID_Antenna_Power.Length; port++)
            {
                CSLibrary.Constants.Result partial = reader.rfid.SetPowerLevel(config.RFID_Antenna_Power[port], port);

                if (partial != CSLibrary.Constants.Result.OK)
                    result = partial;
            }

            return result;
        }

        /// <summary>
        /// Updates the antenna list of the library with the settings that the reader has
        /// taken: the list is the configuration that the software side of the reader runs
        /// with.
        /// </summary>
        private static void UpdateAntennaList(int port, bool enabled, uint powerLevel, uint dwellTime)
        {
            try
            {
                Antenna antenna = GlobalVariable._reader.rfid.AntennaList?.FindByPort((uint)port);

                if (antenna == null)
                    return;

                antenna.State = enabled ? CSLibrary.Constants.AntennaPortState.ENABLED : CSLibrary.Constants.AntennaPortState.DISABLED;
                antenna.PowerLevel = powerLevel;
                antenna.DwellTime = dwellTime;
            }
            catch (Exception)
            {
                // The antenna list of the library is not available: the settings of the
                // reader are applied anyway.
            }
        }

        /// <summary>
        /// The model of the connected reader.
        /// </summary>
        private static MODEL GetModel()
        {
            try
            {
                return GlobalVariable._reader.rfid.GetModel();
            }
            catch (Exception)
            {
                return MODEL.UNKNOWN;
            }
        }

        /// <summary>
        /// The antenna ports of the antenna list of the connected reader.
        /// </summary>
        private static IReadOnlyList<ReaderAntennaPort> GetAntennaListPorts()
        {
            try
            {
                AntennaList antennaList = GlobalVariable._reader.rfid.AntennaList;

                if (antennaList == null || antennaList.Count == 0)
                    return Array.Empty<ReaderAntennaPort>();

                return antennaList
                    .OrderBy(antenna => antenna.Port)
                    .Select(antenna => new ReaderAntennaPort((int)antenna.Port, $"Antenna Port {antenna.Port}"))
                    .ToList();
            }
            catch (Exception)
            {
                return Array.Empty<ReaderAntennaPort>();
            }
        }

        /// <summary>
        /// The number of antenna ports of the connected reader.
        /// </summary>
        private static int GetAntennaPortCount()
        {
            try
            {
                return GlobalVariable._reader.rfid.GetAntennaPort();
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}
