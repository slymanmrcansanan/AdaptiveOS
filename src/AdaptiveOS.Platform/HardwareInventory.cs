// SPDX-License-Identifier: GPL-3.0-or-later
using Microsoft.Win32;

namespace AdaptiveOS.Platform;

public static class HardwareInventory
{
    public static object Read()
    {
        using var bios = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        using var display = Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        var drivers = new List<object>();
        foreach (string name in display?.GetSubKeyNames() ?? [])
        {
            if (name.Length != 4 || !name.All(char.IsAsciiDigit)) continue;
            using var key = display!.OpenSubKey(name);
            if (key?.GetValue("DriverDesc") is string description)
                drivers.Add(new { description, matchingId = key.GetValue("MatchingDeviceId"),
                    version = key.GetValue("DriverVersion") });
        }
        return new { schemaVersion = 1, utc = DateTimeOffset.UtcNow,
            manufacturer = bios?.GetValue("SystemManufacturer"), model = bios?.GetValue("SystemProductName"),
            biosVersion = bios?.GetValue("BIOSVersion"), cpu = (cpu?.GetValue("ProcessorNameString") as string)?.Trim(),
            osBuild = Environment.OSVersion.Version.ToString(), registeredDisplayDrivers = drivers,
            gpuPowerState = "unmeasured", fanRpmStatus = "unverified", cpuTemperatureStatus = "unverified" };
    }
}
