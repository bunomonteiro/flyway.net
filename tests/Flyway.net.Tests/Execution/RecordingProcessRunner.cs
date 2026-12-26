using Flyway.net.Execution;

namespace Flyway.net.Tests.Execution;

/// <summary>Records what would have been started and answers with whatever the test chooses.</summary>
internal sealed class RecordingProcessRunner : IProcessRunner
{
    public List<ProcessRequest> Requests { get; } = new();

    public ProcessRequest? Request => Requests.FirstOrDefault();

    public Func<ProcessRequest, FlywayExecutionResult> Answer { get; set; } =
        _ => new FlywayExecutionResult(0, string.Empty, string.Empty);

    public Task<FlywayExecutionResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.FromResult(Answer(request));
    }
}
