using IntranetMcp.Core.Ipc;

namespace IntranetMcp.Server;

internal sealed record AdapterOptions
{
    /// <summary>Environment variable to use another pipe name (tests). Must still start with "IntranetMcp-".</summary>
    public const string PipeNameVariable = "INTRANETMCP_PIPE_NAME";

    public required string PipeName { get; init; }

    /// <summary>How long a single connect attempt waits before the manager is considered absent.</summary>
    public TimeSpan ProbeTimeout { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>How long to wait for the pipe after starting the manager (spec: 30 s).</summary>
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public static AdapterOptions FromEnvironment()
    {
        string? overrideName = Environment.GetEnvironmentVariable(PipeNameVariable);
        if (!string.IsNullOrEmpty(overrideName))
        {
            if (!PipeNames.IsValid(overrideName))
            {
                throw new InvalidOperationException($"{PipeNameVariable} is not a valid IntranetMcp pipe name.");
            }

            return new AdapterOptions { PipeName = overrideName };
        }

        return new AdapterOptions { PipeName = PipeNames.ForUser(CurrentUser.Id()) };
    }
}
