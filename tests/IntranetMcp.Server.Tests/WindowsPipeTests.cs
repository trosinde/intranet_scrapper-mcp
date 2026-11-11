using System.IO.Pipes;
using System.Security.AccessControl;
using System.Runtime.Versioning;
using System.Security.Principal;
using IntranetMcp.Core.Ipc;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Server.Tests;

/// <summary>
/// Windows-only checks for task 1.5 (skipped elsewhere): pipe name carries the SID and the pipe
/// created with CurrentUserOnly grants access only to the current user.
/// Run on Windows: dotnet test --project tests/IntranetMcp.Server.Tests
/// </summary>
public class WindowsPipeTests
{
    [Fact]
    public void Pipe_name_contains_the_sid_of_the_current_user()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        if (OperatingSystem.IsWindows())
        {
            Environment.SetEnvironmentVariable(AdapterOptions.PipeNameVariable, null);
            using WindowsIdentity me = WindowsIdentity.GetCurrent();
            Assert.Equal("IntranetMcp-" + me.User!.Value, AdapterOptions.FromEnvironment().PipeName);
        }
    }

    [Fact]
    public async Task Pipe_acl_allows_only_the_current_user()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await AssertAclAsync();
    }

    [SupportedOSPlatform("windows")]
    private static async Task AssertAclAsync()
    {
        var factory = new CapturingFactory();
        await using var server = new IpcPipeServer(TestUtil.UniquePipeName(), new NullHandler(), factory: factory);
        server.Start();

        using WindowsIdentity me = WindowsIdentity.GetCurrent();
        SecurityIdentifier? user = me.User;
        SecurityIdentifier? owner = me.Owner;
        PipeSecurity security = factory.First!.GetAccessControl();
        var allowed = new List<SecurityIdentifier>();
        foreach (PipeAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType == AccessControlType.Allow)
            {
                allowed.Add((SecurityIdentifier)rule.IdentityReference);
            }
        }

        Assert.NotEmpty(allowed);
        foreach (SecurityIdentifier sid in allowed)
        {
            Assert.True(sid == user || sid == owner, $"Unexpected ACE for {sid}");
        }

        Assert.DoesNotContain(new SecurityIdentifier(WellKnownSidType.WorldSid, null), allowed);
        Assert.DoesNotContain(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), allowed);
    }

    private sealed class CapturingFactory : IPipeServerStreamFactory
    {
        public NamedPipeServerStream? First { get; private set; }

        public NamedPipeServerStream Create(string pipeName, PipeOptions options)
        {
            NamedPipeServerStream s = DefaultPipeServerStreamFactory.Instance.Create(pipeName, options);
            First ??= s;
            return s;
        }
    }

    private sealed class NullHandler : IIpcToolHandler
    {
        public Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, System.Text.Json.Nodes.JsonObject arguments, CancellationToken cancellationToken) =>
            Task.FromResult(new CallToolResult());
    }
}
