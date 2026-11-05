using Grpc.Core;
using Grpc.Core.Interceptors;
using GrpcPollyResilience.Contracts;

namespace GrpcPollyResilience.Catalog.Faults;

/// <summary>
/// Metadata veya global lab ayarına göre gecikme / gRPC hata enjekte eder.
/// </summary>
public sealed class FaultInterceptor : Interceptor
{
    private readonly FaultState _state;
    private readonly ILogger<FaultInterceptor> _logger;

    public FaultInterceptor(FaultState state, ILogger<FaultInterceptor> logger)
    {
        _state = state;
        _logger = logger;
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var headers = context.RequestHeaders;
        var mode = First(headers, MetadataKeys.FaultMode) ?? _state.Mode;
        var delayMs = Math.Clamp(
            ParseInt(First(headers, MetadataKeys.FaultDelayMs), _state.DelayMs),
            0,
            5000);
        var failCount = ParseInt(First(headers, MetadataKeys.FaultFailCount), _state.FailCount);
        var method = context.Method;

        if (!string.IsNullOrWhiteSpace(mode) &&
            !string.Equals(mode, FaultModes.None, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation(
                "Fault enjeksiyonu: method={Method} mode={Mode} delayMs={DelayMs} failCount={FailCount}",
                method, mode, delayMs, failCount);

            if (delayMs > 0 || string.Equals(mode, FaultModes.Delay, StringComparison.OrdinalIgnoreCase))
            {
                var wait = delayMs > 0 ? delayMs : 500;
                await Task.Delay(wait, context.CancellationToken).ConfigureAwait(false);
            }

            switch (mode.ToLowerInvariant())
            {
                case FaultModes.Delay:
                    break;

                case FaultModes.Unavailable:
                    throw new RpcException(new Status(StatusCode.Unavailable, "Lab: UNAVAILABLE"));

                case FaultModes.ResourceExhausted:
                    throw new RpcException(new Status(StatusCode.ResourceExhausted, "Lab: RESOURCE_EXHAUSTED"));

                case FaultModes.Internal:
                    throw new RpcException(new Status(StatusCode.Internal, "Lab: INTERNAL"));

                case FaultModes.NotFound:
                    throw new RpcException(new Status(StatusCode.NotFound, "Lab: NOT_FOUND"));

                case FaultModes.FailThenSucceed:
                    var attempt = _state.IncrementFailCounter(method);
                    if (attempt <= Math.Max(1, failCount))
                    {
                        throw new RpcException(new Status(
                            StatusCode.Unavailable,
                            $"Lab: fail_then_succeed attempt={attempt}/{failCount}"));
                    }
                    break;
            }
        }

        return await continuation(request, context).ConfigureAwait(false);
    }

    private static string? First(Metadata metadata, string key)
    {
        var entry = metadata.FirstOrDefault(e =>
            string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(entry?.Value) ? null : entry!.Value;
    }

    private static int ParseInt(string? value, int fallback) =>
        int.TryParse(value, out var n) ? n : fallback;
}
