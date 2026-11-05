namespace GrpcPollyResilience.Contracts;

/// <summary>
/// gRPC metadata anahtarları (istemci ↔ sunucu laboratuvar sözleşmesi).
/// </summary>
public static class MetadataKeys
{
    public const string RequestId = "x-request-id";
    public const string CorrelationId = "x-correlation-id";
    public const string FaultMode = "x-fault-mode";
    public const string FaultDelayMs = "x-fault-delay-ms";
    public const string FaultFailCount = "x-fault-fail-count";
}

/// <summary>
/// Laboratuvar hata enjeksiyonu modları.
/// </summary>
public static class FaultModes
{
    public const string None = "none";
    public const string Delay = "delay";
    public const string Unavailable = "unavailable";
    public const string ResourceExhausted = "resource_exhausted";
    public const string Internal = "internal";
    public const string NotFound = "not_found";
    public const string FailThenSucceed = "fail_then_succeed";
}
