// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AdaptiveOS.Core;
using Microsoft.Win32.SafeHandles;

namespace AdaptiveOS.Platform;

/// <summary>Uses the handle of a process already owned by the caller. The caller owns its lifetime.</summary>
public sealed class ProcessSettingsActuator : IJournalActuator
{
    public const string Module = "process-settings";
    private readonly SafeProcessHandle handle;
    public JournalTarget PriorityClass { get; }
    public JournalTarget MemoryPriority { get; }
    public JournalTarget IoPriority { get; }
    public JournalTarget EcoQos { get; }
    public JournalTarget CpuSets { get; }
    public JournalTarget? WorkerAffinity { get; }

    public ProcessSettingsActuator(SafeProcessHandle process) : this(process, ownedWorker: false) { }

    internal ProcessSettingsActuator(SafeProcessHandle process, bool ownedWorker)
    {
        handle = process;
        uint pid = GetProcessId(handle);
        if (pid == 0 || !GetProcessTimes(handle, out long created, out _, out _, out _))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        string identity = FormattableString.Invariant($"{pid}/{created}");
        PriorityClass = new("process-priority", identity);
        MemoryPriority = new("process-memory-priority", identity);
        IoPriority = new("process-io-priority", identity);
        EcoQos = new("process-eco-qos", identity);
        CpuSets = new("process-default-cpu-sets", identity);
        if (ownedWorker && WindowsTelemetry.GetActiveProcessorGroupCount() == 1)
            WorkerAffinity = new("process-worker-affinity", identity);
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint GetProcessId(SafeProcessHandle process);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited,
        out long kernel, out long user);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint GetPriorityClass(SafeProcessHandle process);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetPriorityClass(SafeProcessHandle process, uint priority);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetProcessAffinityMask(SafeProcessHandle process, out nuint mask, out nuint system);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetProcessAffinityMask(SafeProcessHandle process, nuint mask);

    [StructLayout(LayoutKind.Sequential)]
    private struct Throttling { internal uint Version, ControlMask, StateMask; }
    private const int ProcessMemoryPriority = 0;
    private const int ProcessIoPriority = 33;
    private const int ProcessPowerThrottling = 4;
    private const uint ExecutionSpeed = 1;

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int info, out uint hint, uint size, out uint used);
    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtSetInformationProcess(SafeProcessHandle process, int info, in uint hint, uint size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetProcessInformation(SafeProcessHandle process, int info, out uint memory, uint length);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetProcessInformation(SafeProcessHandle process, int info, in uint memory, uint length);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetProcessInformation(SafeProcessHandle process, int info, ref Throttling power, uint length);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetProcessInformation(SafeProcessHandle process, int info, in Throttling power, uint length);

    private void Validate(JournalTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target != PriorityClass && target != MemoryPriority && target != EcoQos && target != IoPriority &&
            target != CpuSets && target != WorkerAffinity)
            throw new InvalidDataException("Process instance or setting mismatch.");
    }

    private Throttling ReadPower()
    {
        var power = new Throttling { Version = 1 };
        if (!GetProcessInformation(handle, ProcessPowerThrottling, ref power, 12))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return power;
    }

    private bool IsAlive()
    {
        return WaitForSingleObject(handle, 0) switch
        {
            0 => false, 258 => true, _ => throw new Win32Exception(Marshal.GetLastPInvokeError())
        };
    }

    public string? Read(JournalTarget target)
    {
        Validate(target);
        if (!IsAlive()) return null;
        try { return ReadSetting(target); }
        catch (Exception e) when ((e is Win32Exception or IOException) && !IsAlive()) { return null; }
    }

    private string ReadSetting(JournalTarget target)
    {
        if (target == WorkerAffinity)
        {
            if (!GetProcessAffinityMask(handle, out nuint mask, out _) || mask == 0)
                throw new IOException("Unable to read the worker's single-group affinity mask.");
            return mask.ToString("X", System.Globalization.CultureInfo.InvariantCulture);
        }
        if (target == CpuSets) return WindowsCpuSets.ReadDefault(handle);
        if (target == IoPriority)
        {
            int status = NtQueryInformationProcess(handle, ProcessIoPriority, out uint hint, 4, out uint used);
            if (status < 0 || used != 4) throw new IOException($"Read I/O priority failed (NTSTATUS 0x{status:X8}, size {used}).");
            return hint switch { 0 => "very-low", 1 => "low", 2 => "normal",
                _ => throw new IOException("High or reserved I/O priority requires a separate restore capability.") };
        }
        if (target == MemoryPriority)
        {
            if (!GetProcessInformation(handle, ProcessMemoryPriority, out uint memory, 4))
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            if (memory is < 1 or > 5) throw new InvalidDataException("Unknown memory priority.");
            return memory.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (target == EcoQos)
        {
            var power = ReadPower();
            if ((power.ControlMask & ExecutionSpeed) == 0) return "automatic";
            return (power.StateMask & ExecutionSpeed) != 0 ? "eco" : "high";
        }
        uint value = GetPriorityClass(handle);
        if (value == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return Enum.GetName((ProcessPriorityClass)value) ?? throw new InvalidDataException("Unknown priority class.");
    }

    public void Write(JournalTarget target, string value)
    {
        Validate(target);
        if (!IsAlive()) return;
        bool success;
        if (target == IoPriority)
        {
            uint hint = value switch { "very-low" => 0u, "low" => 1u, "normal" => 2u,
                _ => throw new InvalidDataException("Unknown I/O priority.") };
            int status = NtSetInformationProcess(handle, ProcessIoPriority, hint, 4);
            if (status < 0 && IsAlive()) throw new IOException($"Set I/O priority failed (NTSTATUS 0x{status:X8}).");
            return;
        }
        if (target == WorkerAffinity)
        {
            if (!nuint.TryParse(value, System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture, out nuint mask) || mask == 0 ||
                mask.ToString("X", System.Globalization.CultureInfo.InvariantCulture) != value)
                throw new InvalidDataException("Expected a nonzero canonical hexadecimal affinity mask.");
            success = SetProcessAffinityMask(handle, mask);
        }
        else if (target == CpuSets) success = WindowsCpuSets.WriteDefault(handle, value);
        else if (target == EcoQos)
        {
            if (value is not ("automatic" or "eco" or "high")) throw new InvalidDataException("Unknown QoS policy.");
            var power = ReadPower();
            power.ControlMask = value == "automatic" ? power.ControlMask & ~ExecutionSpeed : power.ControlMask | ExecutionSpeed;
            power.StateMask = value == "eco" ? power.StateMask | ExecutionSpeed : power.StateMask & ~ExecutionSpeed;
            success = SetProcessInformation(handle, ProcessPowerThrottling, power, 12);
        }
        else if (target == MemoryPriority)
        {
            if (value.Length != 1 || value[0] is < '1' or > '5') throw new InvalidDataException("Unknown memory priority.");
            uint memory = (uint)(value[0] - '0');
            success = SetProcessInformation(handle, ProcessMemoryPriority, memory, 4);
        }
        else
        {
            if (!Enum.TryParse<ProcessPriorityClass>(value, out var priority) || Enum.GetName(priority) != value)
                throw new InvalidDataException("Unknown priority class.");
            success = SetPriorityClass(handle, (uint)priority);
        }
        if (!success)
        {
            int error = Marshal.GetLastPInvokeError();
            if (IsAlive()) throw new Win32Exception(error);
        }
    }
}
