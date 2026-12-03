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
}

public sealed record ServiceResponse(string? Error, ServiceState? State = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SessionState? Session = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<HistorySlot>? History = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HistoryWindow? Window = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HistoryDelayed = false);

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
