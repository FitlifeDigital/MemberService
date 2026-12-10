using MemberService.Api.Domain;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace MemberService.Api.Legacy;

public interface IMembershipStatusAdapter
{
    Task<MembershipStatus> GetStatusAsync(Guid memberId, CancellationToken cancellationToken = default);
}

public class LegacyMemberAdapter : IMembershipStatusAdapter
{
    public const string PipelineKey = "legacy-2012";

    private readonly ILegacyMemberSystem _legacySystem;
    private readonly ResiliencePipeline _pipeline;
    private readonly ILogger<LegacyMemberAdapter>? _logger;

    public LegacyMemberAdapter(
        ILegacyMemberSystem legacySystem,
        ResiliencePipeline? pipeline = null,
        ILogger<LegacyMemberAdapter>? logger = null)
    {
        _legacySystem = legacySystem;
        _pipeline = pipeline ?? CreatePipeline();
        _logger = logger;
    }

    public static void ConfigurePipeline(
        ResiliencePipelineBuilder builder,
        TimeSpan? attemptTimeout = null,
        TimeSpan? baseRetryDelay = null,
        int maxRetryAttempts = 2)
    {
        var perAttemptTimeout = attemptTimeout ?? TimeSpan.FromMilliseconds(1500);
        var retryDelay = baseRetryDelay ?? TimeSpan.FromMilliseconds(150);

        if (maxRetryAttempts > 0)
        {
            builder.AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = maxRetryAttempts,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = retryDelay,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
                    ex is not BrokenCircuitException and not OperationCanceledException)
            });
        }

        builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            FailureRatio = 0.5,
            MinimumThroughput = 4,
            SamplingDuration = TimeSpan.FromSeconds(30),
            BreakDuration = TimeSpan.FromSeconds(15),
            ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
                ex is not OperationCanceledException)
        });

        builder.AddTimeout(new TimeoutStrategyOptions
        {
            Timeout = perAttemptTimeout
        });
    }

    public static ResiliencePipeline CreatePipeline(
        TimeSpan? attemptTimeout = null,
        TimeSpan? baseRetryDelay = null,
        int maxRetryAttempts = 2)
    {
        var builder = new ResiliencePipelineBuilder();
        ConfigurePipeline(builder, attemptTimeout, baseRetryDelay, maxRetryAttempts);
        return builder.Build();
    }

    public async Task<MembershipStatus> GetStatusAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var record = await _pipeline.ExecuteAsync(
            async ct =>
            {
                _logger?.LogDebug("Slår medlemsstatus op i 2012-systemet for {MemberId}", memberId);
                return await _legacySystem.GetMemberAsync(memberId).WaitAsync(ct);
            },
            cancellationToken);

        if (record is null)
            return MembershipStatus.Inactive;

        var hasPaid = string.Equals(record.BetalingsStatusKode, "BETALT", StringComparison.OrdinalIgnoreCase);
        var hasActiveAccess = record.BrikAktivFlag == 1;

        return new MembershipStatus(hasPaid, hasActiveAccess);
    }
}
