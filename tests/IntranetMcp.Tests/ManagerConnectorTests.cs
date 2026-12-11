using IntranetMcp.Core.Bridge;

namespace IntranetMcp.Tests;

public class ManagerConnectorTests
{
    private readonly ManualTime _time = new();
    private readonly FakeStarter _starter = new();

    [Fact]
    public async Task Running_manager_is_used_without_starting_a_new_one()
    {
        var pipe = new FakePipe(_time, answerOnAttempt: 1);

        await using var stream = await new ManagerConnector(pipe, _starter, _time).ConnectAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(stream);
        Assert.Equal(0, _starter.Starts);
        Assert.Equal(ManagerConnector.FirstAttempt, pipe.Timeouts.Single());
    }

    [Fact]
    public async Task Missing_manager_is_started_and_then_connected()
    {
        var pipe = new FakePipe(_time, answerOnAttempt: 4);

        await using var stream = await new ManagerConnector(pipe, _starter, _time).ConnectAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(stream);
        Assert.Equal(1, _starter.Starts);
        Assert.Equal(4, pipe.Timeouts.Count);
    }

    [Fact]
    public async Task Gives_up_after_fifteen_seconds()
    {
        var pipe = new FakePipe(_time, answerOnAttempt: int.MaxValue);
        var connector = new ManagerConnector(pipe, _starter, _time);

        var error = await Assert.ThrowsAsync<ManagerUnavailableException>(
            () => connector.ConnectAsync(TestContext.Current.CancellationToken));

        Assert.Contains("15 s", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, _starter.Starts);
        var waitedAfterStart = pipe.Timeouts.Skip(1).Aggregate(TimeSpan.Zero, (sum, t) => sum + t);
        Assert.Equal(ManagerConnector.StartTimeout, waitedAfterStart);
    }

    [Fact]
    public async Task Start_failure_is_reported_as_unavailable()
    {
        var pipe = new FakePipe(_time, answerOnAttempt: int.MaxValue);
        _starter.Failure = new FileNotFoundException("IntranetMcpManager.exe missing");

        var error = await Assert.ThrowsAsync<ManagerUnavailableException>(
            () => new ManagerConnector(pipe, _starter, _time).ConnectAsync(TestContext.Current.CancellationToken));

        Assert.IsType<FileNotFoundException>(error.InnerException);
        Assert.Single(pipe.Timeouts);
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var pipe = new FakePipe(_time, answerOnAttempt: 1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ManagerConnector(pipe, _starter, _time).ConnectAsync(cancelled.Token));
    }

    private sealed class FakePipe(ManualTime time, int answerOnAttempt) : IPipeConnector
    {
        public List<TimeSpan> Timeouts { get; } = [];

        public Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Timeouts.Add(timeout);
            if (Timeouts.Count >= answerOnAttempt)
            {
                return Task.FromResult<Stream?>(new MemoryStream());
            }

            time.Advance(timeout);
            return Task.FromResult<Stream?>(null);
        }
    }

    private sealed class FakeStarter : IManagerStarter
    {
        public int Starts { get; private set; }

        public Exception? Failure { get; set; }

        public void Start()
        {
            Starts++;
            if (Failure is not null)
            {
                throw Failure;
            }
        }
    }
}

public sealed class UnavailableResponderTests
{
    [Fact]
    public async Task Every_request_gets_the_error_and_notifications_are_ignored()
    {
        var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}\n" +
            "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n" +
            "not json\n" +
            "{\"jsonrpc\":\"2.0\",\"id\":\"a\",\"method\":\"tools/list\"}\n"));
        var output = new MemoryStream();

        await UnavailableResponder.RunAsync(input, output, TestContext.Current.CancellationToken);

        var lines = System.Text.Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal("{\"jsonrpc\":\"2.0\",\"id\":1,\"error\":{\"code\":-32603,\"message\":\"Intranet MCP Manager could not be started\"}}", lines[0]);
        Assert.Contains("\"id\":\"a\"", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Responses_are_not_answered() =>
        Assert.Null(UnavailableResponder.Answer("{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}"));
}
