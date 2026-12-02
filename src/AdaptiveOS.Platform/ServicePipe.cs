// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using AdaptiveOS.Core;

namespace AdaptiveOS.Platform;

/// <summary>Local, versioned request/reply transport shared by the service and its clients.</summary>
public sealed class ServicePipe : IDisposable
{
    private const string Name = "AdaptiveOS";
    private const byte Version = 1;
    private const int ResponseLimit = 16 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly SecurityIdentifier SystemSid = new(WellKnownSidType.LocalSystemSid, null);
    // Generic write also grants the right to create another instance of the pipe.
    private const PipeAccessRights ClientRights = PipeAccessRights.ReadData | PipeAccessRights.WriteData |
        PipeAccessRights.ReadAttributes | PipeAccessRights.ReadPermissions | PipeAccessRights.Synchronize;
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

    public async Task ServeAsync(Func<ServiceCommand, bool, ServiceResponse> handle, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await server.WaitForConnectionAsync(stop);
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            requestTimeout.CancelAfter(Timeout);
            try { await ReplyAsync(handle, requestTimeout.Token); }
            catch (IOException) { } // Client disconnected during a request.
            catch (OperationCanceledException) when (requestTimeout.IsCancellationRequested) { }
            finally { server.Disconnect(); }
        }
    }

    public static async Task<ServiceResponse> RequestAsync(ServiceCommand command, CancellationToken stop)
    {
        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        requestTimeout.CancelAfter(Timeout);
        var token = requestTimeout.Token;
        using var client = new NamedPipeClientStream(".", Name, ClientRights, PipeOptions.Asynchronous,
            TokenImpersonationLevel.Identification, HandleInheritability.None);
        try
        {
            await client.ConnectAsync(token);
            if (!SystemSid.Equals(client.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                throw new UnauthorizedAccessException("The AdaptiveOS pipe is not owned by LocalSystem.");

            await client.WriteAsync(new byte[] { Version, (byte)command }, token);
            var header = new byte[sizeof(int)];
            await client.ReadExactlyAsync(header, token);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (length is < 1 or > ResponseLimit) throw new InvalidDataException("Invalid service response length.");

            var body = new byte[length];
            await client.ReadExactlyAsync(body, token);
            await client.WriteAsync(new byte[] { Version }, token);
            return JsonSerializer.Deserialize<ServiceResponse>(body, CoreJson.Options)
                ?? throw new InvalidDataException("Missing service response.");
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new IOException("The AdaptiveOS service did not respond within five seconds.");
        }
    }

    private async Task ReplyAsync(Func<ServiceCommand, bool, ServiceResponse> handle, CancellationToken stop)
    {
        var request = new byte[2];
        await server.ReadExactlyAsync(request, stop);
        var command = (ServiceCommand)request[1];
        ServiceResponse response = request[0] != Version || !Enum.IsDefined(command)
            ? new("invalid-request")
            : handle(command, command != ServiceCommand.Status && IsAdministrator());
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(response, CoreJson.Options);
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
        await server.WriteAsync(header, stop);
        await server.WriteAsync(body, stop);
        // Disconnect discards unread data. Wait for the client's acknowledgement within its request budget.
        await server.ReadExactlyAsync(request.AsMemory(0, 1), stop);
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

    public void Dispose() => server.Dispose();
}
