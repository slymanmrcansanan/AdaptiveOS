// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using AdaptiveOS.Core;
using Microsoft.Win32.SafeHandles;
using static AdaptiveOS.Platform.ServicePipeClient;

namespace AdaptiveOS.Platform;

/// <summary>Local, versioned request/reply transport shared by the service and its clients.</summary>
public sealed class ServicePipe : IDisposable
{
    public sealed record PipeSession(uint SessionId, int ProcessId);

    private readonly NamedPipeServerStream server;

    public ServicePipe()
    {
        var acl = new PipeSecurity();
        acl.SetOwner(SystemSid);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl, AccessControlType.Deny));
        acl.AddAccessRule(new PipeAccessRule(SystemSid, PipeAccessRights.FullControl, AccessControlType.Allow));
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
            ClientRights, AccessControlType.Allow));
        // One instance keeps the name reserved even between requests.
        server = NamedPipeServerStreamAcl.Create(Name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 256, ResponseLimit, acl);
    }

    public delegate ServiceResponse RequestHandler(ServiceCommand command, bool administrator, PipeSession? session,
        SessionObservation? observation, Guid? historyId, WorkerInstance? worker);

    public async Task ServeAsync(RequestHandler handle, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await server.WaitForConnectionAsync(stop);
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            requestTimeout.CancelAfter(RequestTimeout);
            try { await ReplyAsync(handle, requestTimeout.Token); }
            catch (IOException) { } // Client disconnected during a request.
            catch (OperationCanceledException) when (requestTimeout.IsCancellationRequested) { }
            finally { server.Disconnect(); }
        }
    }

    public static Task<ServiceResponse> RequestAsync(ServiceCommand command, CancellationToken stop) =>
        ServicePipeClient.RequestAsync(command, stop);

    private async Task ReplyAsync(RequestHandler handle, CancellationToken stop)
    {
        var request = new byte[2];
        await server.ReadExactlyAsync(request, stop);
        var command = (ServiceCommand)request[1];
        ServiceResponse response = new("invalid-request");
        if (request[0] == ProtocolVersion && Enum.IsDefined(command))
        {
            SessionObservation? observation = null;
            Guid? historyId = null;
            WorkerInstance? worker = null;
            bool forSession = command is ServiceCommand.SessionUpdate or ServiceCommand.SessionStatus or
                ServiceCommand.ProcessCandidates or ServiceCommand.LowerWorkerPriority;
            var session = forSession ? ReadSession() : null;
            if (command == ServiceCommand.SessionUpdate)
            {
                var payload = new byte[SessionObservation.EncodedSize];
                await server.ReadExactlyAsync(payload, stop);
                observation = SessionObservation.Decode(payload);
            }
            if (command == ServiceCommand.ProcessHistory)
            {
                var payload = new byte[16];
                await server.ReadExactlyAsync(payload, stop);
                historyId = new Guid(payload);
            }
            if (command == ServiceCommand.LowerWorkerPriority)
            {
                var payload = new byte[WorkerInstance.EncodedSize];
                await server.ReadExactlyAsync(payload, stop);
                worker = WorkerInstance.Decode(payload);
            }
            if ((command != ServiceCommand.SessionUpdate || observation is not null) &&
                (command != ServiceCommand.LowerWorkerPriority || worker != null))
                response = handle(command, command is not (ServiceCommand.Status or ServiceCommand.SessionStatus) &&
                    IsAdministrator(), session, observation, historyId, worker);
        }
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(response, CoreJson.Options);
        if (body.Length > ResponseLimit)
            body = JsonSerializer.SerializeToUtf8Bytes(new ServiceResponse("response-too-large"), CoreJson.Options);
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
        await server.WriteAsync(header, stop);
        await server.WriteAsync(body, stop);
        // Disconnect discards unread data. Wait for the client's acknowledgement within its request budget.
        await server.ReadExactlyAsync(request.AsMemory(0, 1), stop);
    }

    private PipeSession? ReadSession()
    {
        var pipe = server.SafePipeHandle;
        return GetNamedPipeClientSessionId(pipe, out uint sessionId) && sessionId != 0 &&
            GetNamedPipeClientProcessId(pipe, out uint processId) ? new(sessionId, (int)processId) : null;
    }

    private bool IsAdministrator()
    {
        bool allowed = false;
        try
        {
            server.RunAsClient(() =>
            {
                using var identity = WindowsIdentity.GetCurrent(ifImpersonating: true);
                allowed = identity is not null &&
                    (identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator));
            });
        }
        catch (UnauthorizedAccessException) { }
        return allowed;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out uint sessionId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    public void Dispose() => server.Dispose();
}
