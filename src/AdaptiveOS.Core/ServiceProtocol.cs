// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.Text.Json.Serialization;

namespace AdaptiveOS.Core;

public enum ServiceCommand : byte
{
    Status = 1,
    ValidationApply = 2,
    ValidationRestore = 3,
    ResetSafeMode = 4,
    RestoreAll = 5,
    SessionUpdate = 6,
    SessionStatus = 7,
    ProcessHistory = 8,
    ProcessCandidates = 9,
    LowerWorkerPriority = 10,
    BuildThrottleStatus = 11,
    EnableBuildThrottle = 12,
    DisableBuildThrottle = 13,
}

public sealed record WorkerInstance(int Pid, long CreatedFileTime)
{
    public string JournalIdentity() => FormattableString.Invariant($"{Pid}/{CreatedFileTime}");
    public const int EncodedSize = 12;

    public byte[] Encode()
    {
        var bytes = new byte[EncodedSize];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Pid);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(4), CreatedFileTime);
        return bytes;
    }

    public static WorkerInstance? Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != EncodedSize) return null;
        int pid = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        long created = BinaryPrimitives.ReadInt64LittleEndian(bytes[4..]);
        return pid > 0 && created > 0 ? new(pid, created) : null;
    }
}

public sealed record WorkerPriorityResult(string PriorityClass, Guid? JournalEntryId);
public sealed record BuildThrottleStatus(bool Enabled, int ActiveWorkers, double? SystemCpuPercent, string Decision);

public sealed record ServiceResponse(string? Error, ServiceState? State = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SessionState? Session = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<HistorySlot>? History = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HistoryWindow? Window = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HistoryDelayed = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ProcessCandidatePreview? Candidates = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkerPriorityResult? WorkerPriority = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BuildThrottleStatus? BuildThrottle = null);

public sealed record ServiceState(int ProcessId, bool SafeMode, int ConsecutiveCrashes,
    int ActiveEntries, int Conflicts, bool? ValidationApplied, TelemetrySample? Sample);

public enum SessionPresence : byte { Present, NotPresent, Inactive, Unknown = 255 }

public sealed record SessionState(uint SessionId, int AgentProcessId, DateTimeOffset ObservedUtc,
    SessionObservation Observation);

public sealed record SessionObservation(uint ForegroundProcessId, uint? IdleMs, bool FullScreen,
    SessionPresence Presence, bool HotKeyRegistered)
{
    public const int EncodedSize = 10;

    public void Encode(Span<byte> payload)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(payload, ForegroundProcessId);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[4..], IdleMs ?? uint.MaxValue);
        payload[8] = (byte)((FullScreen ? 1 : 0) | (HotKeyRegistered ? 2 : 0));
        payload[9] = (byte)Presence;
    }

    public static SessionObservation? Decode(ReadOnlySpan<byte> payload)
    {
        if (payload.Length != EncodedSize || payload[8] > 3 || !Enum.IsDefined((SessionPresence)payload[9]))
            return null;

        uint pid = BinaryPrimitives.ReadUInt32LittleEndian(payload);
        uint idle = BinaryPrimitives.ReadUInt32LittleEndian(payload[4..]);
        bool fullScreen = (payload[8] & 1) != 0;
        return fullScreen && pid == 0 ? null : new(pid, idle == uint.MaxValue ? null : idle,
            fullScreen, (SessionPresence)payload[9], (payload[8] & 2) != 0);
    }
}
