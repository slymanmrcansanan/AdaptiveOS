// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

public sealed record WindowsCpuSet(uint Id, ushort Group, byte LogicalProcessor, byte Core,
    byte LastLevelCache, byte NumaNode, byte EfficiencyClass, bool Parked, bool Allocated,
    bool AllocatedToProcess, bool RealTime);

public static class WindowsCpuSets
{
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation([Out] byte[]? buffer, uint length, out uint used,
        SafeProcessHandle process, uint flags);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetProcessDefaultCpuSets(SafeProcessHandle process, [Out] uint[]? ids,
        uint count, out uint required);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetProcessDefaultCpuSets(SafeProcessHandle process, uint[]? ids, uint count);

    public static IReadOnlyList<WindowsCpuSet> ReadTopology(SafeProcessHandle process)
    {
        byte[]? buffer = null;
        uint capacity = 0;
        uint used;
        while (!GetSystemCpuSetInformation(buffer, capacity, out used, process, 0))
        {
            int error = Marshal.GetLastPInvokeError();
            if (error != 122 || used <= capacity || used > 16 * 1024 * 1024) throw new Win32Exception(error);
            capacity = used;
            buffer = new byte[capacity];
        }
        if (used > capacity) throw new InvalidDataException("Invalid CPU set buffer length.");
        var result = new List<WindowsCpuSet>();
        var bytes = buffer.AsSpan(0, (int)used);
        while (!bytes.IsEmpty)
        {
            if (bytes.Length < 8) throw new InvalidDataException("Truncated CPU set header.");
            int size = BinaryPrimitives.ReadInt32LittleEndian(bytes);
            if (size < 8 || size > bytes.Length) throw new InvalidDataException("Invalid CPU set record size.");
            if (BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]) == 0)
            {
                if (size < 20) throw new InvalidDataException("Truncated CPU set record.");
                byte flags = bytes[19];
                result.Add(new(BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]),
                    BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]), bytes[14], bytes[15], bytes[16],
                    bytes[17], bytes[18], (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0));
            }
            bytes = bytes[size..];
        }
        return result;
    }

    internal static string ReadDefault(SafeProcessHandle process)
    {
        uint[]? ids = null;
        uint capacity = 0;
        uint required;
        while (!GetProcessDefaultCpuSets(process, ids, capacity, out required))
        {
            int error = Marshal.GetLastPInvokeError();
            if (error != 122 || required <= capacity || required > 65536) throw new Win32Exception(error);
            capacity = required;
            ids = new uint[capacity];
        }
        if (required > capacity) throw new InvalidDataException("Invalid default CPU set count.");
        return required == 0 ? "default" : Format(ids!.Take((int)required));
    }

    private static string Format(IEnumerable<uint> ids) =>
        string.Join(",", ids.Distinct().Order().Select(id => id.ToString(CultureInfo.InvariantCulture)));

    internal static bool WriteDefault(SafeProcessHandle process, string value)
    {
        if (value == "default") return SetProcessDefaultCpuSets(process, null, 0);
        var ids = new List<uint>();
        foreach (string part in value.Split(','))
        {
            if (!uint.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
                throw new InvalidDataException("Invalid CPU set ID.");
            ids.Add(id);
        }
        if (Format(ids) != value) throw new InvalidDataException("Expected unique, sorted CPU set IDs.");
        return SetProcessDefaultCpuSets(process, ids.ToArray(), (uint)ids.Count);
    }
}
