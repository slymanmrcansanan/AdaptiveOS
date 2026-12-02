// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Core;

/// <summary>One sensor reading. Property order and names are the JSONL contract read by tools/*.ps1.</summary>
public sealed record TelemetrySample(
    int SchemaVersion,
    DateTimeOffset Utc,
    double WindowMs,
    string Wake,
    uint? NotificationError,
    double? CpuBusyPercent,
    string CpuStatus,
    ulong TotalPhysicalBytes,
    ulong AvailablePhysicalBytes,
    string AcLine,
    int? BatteryPercent,
    Guid ActiveScheme,
    int? NextIntervalMs);
