// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

public enum ServiceCommand : byte { Status = 1, ValidationApply, ValidationRestore, ResetSafeMode }

public sealed record ServiceResponse(string? Error, ServiceState? State = null);

public sealed record ServiceState(int ProcessId, bool SafeMode, int ConsecutiveCrashes,
    int ActiveEntries, int Conflicts, bool? ValidationApplied, TelemetrySample? Sample);
