// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using AdaptiveOS.Core;

namespace AdaptiveOS.Platform;

/// <summary>Local IPC client compiled into Platform and the desktop agent.</summary>
public static class ServicePipeClient
{
    internal const string Name = "AdaptiveOS";
    internal const byte ProtocolVersion = 1;
    internal const int ResponseLimit = 16 * 1024;
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    internal static readonly SecurityIdentifier SystemSid = new(WellKnownSidType.LocalSystemSid, null);
    // Generic write also grants the right to create another instance of the pipe.
    internal const PipeAccessRights ClientRights = PipeAccessRights.ReadData | PipeAccessRights.WriteData |
        PipeAccessRights.ReadAttributes | PipeAccessRights.ReadPermissions | PipeAccessRights.Synchronize;

    public static async Task<ServiceResponse> RequestAsync(ServiceCommand command, CancellationToken stop,
        SessionObservation? observation = null, Guid? historyId = null, WorkerInstance? worker = null)
    {
        if ((command == ServiceCommand.SessionUpdate) != (observation is not null))
            throw new ArgumentException("Only a session update accepts an observation.", nameof(observation));
        if ((command == ServiceCommand.ProcessHistory) != historyId.HasValue)
            throw new ArgumentException("History requests require a window identifier.", nameof(historyId));
        if ((command == ServiceCommand.LowerWorkerPriority) != (worker != null))
            throw new ArgumentException("Priority requests require a worker identity.", nameof(worker));

        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        requestTimeout.CancelAfter(RequestTimeout);
        var token = requestTimeout.Token;
        using var client = new NamedPipeClientStream(".", Name, ClientRights, PipeOptions.Asynchronous,
            TokenImpersonationLevel.Identification, HandleInheritability.None);
        try
        {
            await client.ConnectAsync(token).ConfigureAwait(false);
            if (!SystemSid.Equals(client.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                throw new UnauthorizedAccessException("The AdaptiveOS pipe is not owned by LocalSystem.");

            await client.WriteAsync(new byte[] { ProtocolVersion, (byte)command }, token).ConfigureAwait(false);
            if (observation is not null)
            {
                var payload = new byte[SessionObservation.EncodedSize];
                observation.Encode(payload);
                await client.WriteAsync(payload, token).ConfigureAwait(false);
            }
            if (historyId.HasValue) await client.WriteAsync(historyId.Value.ToByteArray(), token).ConfigureAwait(false);
            if (worker != null) await client.WriteAsync(worker.Encode(), token).ConfigureAwait(false);
            var header = new byte[sizeof(int)];
            await client.ReadExactlyAsync(header, token).ConfigureAwait(false);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (length is < 1 or > ResponseLimit) throw new InvalidDataException("Invalid service response length.");

            var body = new byte[length];
            await client.ReadExactlyAsync(body, token).ConfigureAwait(false);
            await client.WriteAsync(new byte[] { ProtocolVersion }, token).ConfigureAwait(false);
            return JsonSerializer.Deserialize<ServiceResponse>(body, CoreJson.Options)
                ?? throw new InvalidDataException("Missing service response.");
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new IOException("The AdaptiveOS service did not respond within five seconds.");
        }
    }
}
