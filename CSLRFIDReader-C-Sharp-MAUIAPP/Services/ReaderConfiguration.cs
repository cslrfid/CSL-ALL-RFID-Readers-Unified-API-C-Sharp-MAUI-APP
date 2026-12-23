using System;
using CSLHandheldReader_C_Sharp_MAUIAPP.Converters;
using static CSLibrary.RFIDDEVICE;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    /// <summary>
    /// The configuration of the connected reader.
    /// </summary>
    /// <remarks>
    /// The configuration of a reader is created when the reader is connected and the
    /// settings that were saved for the reader are applied to it.
    /// <para>
    /// The library raises <see cref="CSLibrary.Constants.RFState.INITIALIZATION_COMPLETE"/>
    /// only for the readers of the CS108 and the CS710S family; the readers that are
    /// connected over TCP/IP (the CS203X for example) are connected without that state,
    /// therefore the configuration of the reader is created here, right after the reader
    /// has been connected.
    /// </para>
    /// </remarks>
    public static class ReaderConfiguration
    {
        /// <summary>
        /// Creates the configuration of the connected reader, loads the settings that were
        /// saved for the reader and applies them to the reader.
        /// </summary>
        /// <returns>The configuration of the connected reader.</returns>
        public static CONFIG Initialize()
        {
            MODEL model = ReaderAntenna.Model;

            CONFIG config = CONFIG.Load(GlobalVariable._readerID, model);
            GlobalVariable._config = config;

            ApplyProfile(config, model);
            ApplyCountryAndRegion(config, model);
            ApplyAntennaSettings(config);
            ApplyPowerSettings(config);

            GlobalVariable._reader.rfid.SetReversePowerThreshold(240);

            return config;
        }

        /// <summary>
        /// The radio profile of the CS710S depends on the firmware version of the reader
        /// and on the country version of the reader.
        /// </summary>
        private static void ApplyProfile(CONFIG config, MODEL model)
        {
            if (model != MODEL.CS710S)
                return;

            try
            {
                if (new Version(GlobalVariable._reader.rfid.GetFirmwareVersionString()) < new Version("2.1.2"))
                {
                    if (config.RFID_Profile == 343)
                        config.RFID_Profile = 244;
                }

                if (new Version(GlobalVariable._reader.rfid.GetFirmwareVersionString()) >= new Version("2.1.2"))
                {
                    if (GlobalVariable._reader.rfid.GetModelCountry().Equals("CS710S-1"))
                    {
                        if (config.RFID_Profile == 343)
                            config.RFID_Profile = 342;
                        else if (config.RFID_Profile == 244)
                            config.RFID_Profile = 241;
                    }
                }
            }
            catch (Exception)
            {
                // The firmware version of the reader is not known: the profile of the
                // configuration is kept as it is.
            }
        }

        /// <summary>
        /// The country and the region of the reader are read from the reader when the
        /// reader is connected for the first time or when another reader model is used.
        /// </summary>
        private static void ApplyCountryAndRegion(CONFIG config, MODEL model)
        {
            try
            {
                if (config.RFID_Region != "" && config.readerModel == model)
                    return;

                config.readerModel = model;
                config.RFID_Region = GlobalVariable._reader.rfid.GetCurrentCountry();

                if (GlobalVariable._reader.rfid.IsFixedChannel())
                {
                    config.RFID_FrequenceSwitch = 1;
                    config.RFID_FixedChannel = GlobalVariable._reader.rfid.GetCurrentFrequencyChannel();
                }
                else
                {
                    config.RFID_FrequenceSwitch = 0; // Hopping
                }
            }
            catch (Exception)
            {
                // The country of the reader cannot be read: the region of the
                // configuration is kept as it is.
            }
        }

        /// <summary>
        /// Applies the antenna settings of the configuration to the antenna ports of the
        /// connected reader.
        /// </summary>
        /// <remarks>
        /// The antenna ports of a reader are the ports of the reader and not the indexes
        /// of the antennas: the CS203X for example has its antennas on the ports 2 and 3.
        /// </remarks>
        private static void ApplyAntennaSettings(CONFIG config)
        {
            foreach (ReaderAntennaPort port in ReaderAntenna.GetPorts())
            {
                if (port.Port < 0 || port.Port >= config.RFID_AntennaEnable.Length)
                    continue;

                try
                {
                    ReaderAntenna.Apply(port.Port,
                        config.RFID_AntennaEnable[port.Port],
                        config.RFID_Antenna_Power[port.Port],
                        config.RFID_Antenna_Dwell[port.Port]);
                }
                catch (Exception)
                {
                    // The antenna port does not answer: the settings of the other antenna
                    // ports are still applied.
                }
            }
        }

        /// <summary>
        /// Applies the power settings of the configuration to the connected reader.
        /// </summary>
        private static void ApplyPowerSettings(CONFIG config)
        {
            try
            {
                if ((GlobalVariable._reader.bluetoothIC.GetFirmwareVersion() & 0x0F0000) != 0x030000) // ignore CS463
                    ClassBattery.SetBatteryMode(ClassBattery.BATTERYMODE.IDLE);

                GlobalVariable._reader.battery.SetPollingTime(config.RFID_BatteryPollingTime);
                GlobalVariable._reader.rfid.SetPowerBoost(config.RFID_PowerBoost);
            }
            catch (Exception)
            {
                // The reader does not answer the power settings: the reader keeps the
                // settings it has.
            }
        }
    }
}
