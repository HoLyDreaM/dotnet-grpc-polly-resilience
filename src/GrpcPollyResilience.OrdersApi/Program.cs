using Grpc.Core;
using GrpcPollyResilience.Contracts;
using GrpcPollyResilience.OrdersApi.Resilience;
using GrpcPollyResilience.OrdersApi.Services;
using Polly.CircuitBreaker;
using Polly.Timeout;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5102");

var catalogAddress = builder.Configuration["Catalog:Address"] ?? "http://127.0.0.1:5101";

builder.Services.AddGrpcClient<CatalogService.CatalogServiceClient>(o =>
{
    o.Address = new Uri(catalogAddress);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    EnableMultipleHttp2Connections = true,
    PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
    KeepAlivePingDelay = TimeSpan.FromSeconds(60),
    KeepAlivePingTimeout = TimeSpan.FromSeconds(30)
});

builder.Services.AddGrpcResiliencePipelines();
builder.Services.AddSingleton<CatalogClientService>();

var app = builder.Build();

app.MapGet("/", () => Results.Text("GrpcPollyResilience.OrdersApi — HTTP :5102 → Catalog gRPC"));

app.MapGet("/products", async (CatalogClientService catalog, HttpRequest request, CancellationToken ct) =>
{
    var fault = ReadFault(request);
    try
    {
        var result = await catalog.ListProductsAsync(fault, ct).ConfigureAwait(false);
        return Results.Json(result.Products.Select(p => new
        {
            p.ProductId,
            p.Name,
            p.Stock,
            p.UnitPrice
        }));
    }
    catch (Exception ex)
    {
        return MapError(ex);
    }
});

app.MapGet("/products/{id}", async (string id, CatalogClientService catalog, HttpRequest request, CancellationToken ct) =>
{
    var fault = ReadFault(request);
    try
    {
        var p = await catalog.GetProductAsync(id, fault, ct).ConfigureAwait(false);
        return Results.Json(new { p.ProductId, p.Name, p.Stock, p.UnitPrice });
    }
    catch (Exception ex)
    {
        return MapError(ex);
    }
});

app.MapPost("/reserve", async (ReserveHttpRequest body, CatalogClientService catalog, HttpRequest request, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(body.ProductId))
        return Results.BadRequest(new { error = "productId zorunludur." });
    if (body.Quantity <= 0)
        return Results.BadRequest(new { error = "quantity pozitif olmalıdır." });

    var requestId = body.RequestId
        ?? request.Headers[MetadataKeys.RequestId].FirstOrDefault()
        ?? Guid.NewGuid().ToString("N");

    var fault = ReadFault(request) with { RequestId = requestId };

    try
    {
        var result = await catalog.ReserveStockAsync(body.ProductId, body.Quantity, requestId, fault, ct)
            .ConfigureAwait(false);
        return Results.Json(new
        {
            result.Success,
            result.ReservationId,
            result.Message,
            result.Replayed,
            requestId
        });
    }
    catch (Exception ex)
    {
        return MapError(ex);
    }
});

app.MapGet("/metrics/resilience", (ResilienceMetrics metrics) => Results.Json(metrics.Snapshot()));
app.MapPost("/metrics/resilience/reset", (ResilienceMetrics metrics) =>
{
    metrics.Reset();
    return Results.Json(metrics.Snapshot());
});

app.Run();

static FaultHeaders ReadFault(HttpRequest request)
{
    static string? H(HttpRequest r, string key) =>
        r.Headers.TryGetValue(key, out var v) ? v.FirstOrDefault() : r.Query[key].FirstOrDefault();

    int? Parse(string? s) => int.TryParse(s, out var n) ? n : null;

    return new FaultHeaders(
        RequestId: H(request, MetadataKeys.RequestId),
        CorrelationId: H(request, MetadataKeys.CorrelationId),
        FaultMode: H(request, MetadataKeys.FaultMode),
        FaultDelayMs: Parse(H(request, MetadataKeys.FaultDelayMs)),
        FaultFailCount: Parse(H(request, MetadataKeys.FaultFailCount)));
}

static IResult MapError(Exception ex)
{
    return ex switch
    {
        BrokenCircuitException => Results.Json(
            new { error = "circuit_open", detail = "Devre açık; hızlı başarısızlık." },
            statusCode: StatusCodes.Status503ServiceUnavailable),
        TimeoutRejectedException => Results.Json(
            new { error = "timeout", detail = ex.Message },
            statusCode: StatusCodes.Status504GatewayTimeout),
        RpcException rpc => Results.Json(
            new { error = rpc.StatusCode.ToString(), detail = rpc.Status.Detail },
            statusCode: MapGrpcStatus(rpc.StatusCode)),
        OperationCanceledException => Results.Json(
            new { error = "cancelled", detail = "İstek iptal edildi." },
            statusCode: 499),
        _ => Results.Json(
            new { error = "internal", detail = ex.Message },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

static int MapGrpcStatus(StatusCode code) => code switch
{
    StatusCode.NotFound => StatusCodes.Status404NotFound,
    StatusCode.InvalidArgument => StatusCodes.Status400BadRequest,
    StatusCode.AlreadyExists => StatusCodes.Status409Conflict,
    StatusCode.FailedPrecondition => StatusCodes.Status409Conflict,
    StatusCode.Unavailable => StatusCodes.Status503ServiceUnavailable,
    StatusCode.ResourceExhausted => StatusCodes.Status429TooManyRequests,
    StatusCode.DeadlineExceeded => StatusCodes.Status504GatewayTimeout,
    StatusCode.Cancelled => 499,
    _ => StatusCodes.Status502BadGateway
};

public sealed record ReserveHttpRequest(string ProductId, int Quantity, string? RequestId);

public partial class Program;
