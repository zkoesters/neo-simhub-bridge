// Copyright (c) 2026 proelio57. License: CC BY-NC-SA 4.0 (noncommercial, share alike), see LICENSE.
// Adds "Simagic P700 haptics (via base)" to SimHub: SimHub's own haptic pedals device with another driver.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BA63Driver;
using HidSharp;
using SimHub.Plugins.DataPlugins.ShakeItV3.Device.HapticDevices;
using SimHub.Plugins.Devices;
using SimHub.Plugins.Devices.Regisry;
using SimHub.Plugins.OutputPlugins.GraphicalDash.PSE;

namespace NeoXOverBase
{
    public class P700BaseManager : USBGenericManagerSerial<P700Driver, MotorStates>
    {
        private const int SearchMs = 3000;
        private Task<HidDevice> search;

        public override double ReConnectIntervalSeconds { get { return 2; } }
        // keep looking while the base is plugged in (the pedals may be attached later)
        public override int? ReConnectAttempts { get { return SimagicBaseWheelDriver.IsBaseConnected() ? (int?)null : 6; } }

        // SimHub calls this from its update loop, so the search runs in the background and a later call picks up the result.
        public override P700Driver GetDriver()
        {
            if (search == null) { search = Task.Run(() => P700Driver.FindBase(SearchMs)); return null; }
            if (!search.IsCompleted) return null;
            HidDevice device = search.Status == TaskStatus.RanToCompletion ? search.Result : null;
            search = null;
            return device == null ? null : P700Driver.Open(device);
        }

        protected override bool DisplayCore(P700Driver driver, MotorStates data, bool force)
        {
            driver.SetMotors(data.States);
            return driver.IsConnected;
        }

        public override IEnumerable<string> GetSerialNumbers() { return Enumerable.Empty<string>(); }
    }

    public class P700BaseSettingsProvider : MotorsWithFrequencyChannelsSettingsProvider<SimagicHapticSettings>
    {
        public override bool DisplaySerial { get { return false; } }
        // the driver does not read the pedal position, but SimHub can use the axis of the base
        public override bool CanBlockWithInternalAxis { get { return false; } }
        public override bool CanBlockWithExternalAxis { get { return true; } }
        protected override IUSBGenericManagerSerial<MotorStates> CreateManager() { return new P700BaseManager(); }
    }

    public class P700Registry : IDeviceDescriptorsRegistry
    {
        public IEnumerable<DeviceDescriptor> GetDevices()
        {
            yield return new DeviceDescriptor
            {
                DeviceTypeID = "5E8C1F42-93D7-4B6A-8E15-0905E0B0A5E3",
                MaximumInstances = 1,
                Name = "Simagic P700 haptics (via base)",
                Brand = Brands.BrandSimagic,
                Factory = CreateDevice
            };
        }

        // Same as: new ShakeItV3DeviceInstance<MotorsWithFrequencyOutputManager,
        //     ShakeitSettingsMotorsWithFrequencyOutputManagerBase<MotorsWithFrequencyOutputManager, P700BaseSettingsProvider>>()
        // SimHub keeps some of these types internal, so they have to be looked up by name.
        private static DeviceInstance CreateDevice()
        {
            const string Namespace = "SimHub.Plugins.DataPlugins.ShakeItV3.Device.";
            Assembly simHub = typeof(DeviceInstance).Assembly;
            Type output = simHub.GetType(Namespace + "MotorsWithFrequency.MotorsWithFrequencyOutputManager", true);
            Type settings = simHub.GetType(Namespace + "ShakeitSettingsMotorsWithFrequencyOutputManagerBase`2", true)
                .MakeGenericType(output, typeof(P700BaseSettingsProvider));
            Type device = simHub.GetType(Namespace + "ShakeItV3DeviceInstance`2", true).MakeGenericType(output, settings);
            return (DeviceInstance)Activator.CreateInstance(device);
        }
    }
}
