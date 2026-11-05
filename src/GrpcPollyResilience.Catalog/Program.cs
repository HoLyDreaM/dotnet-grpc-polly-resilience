using GrpcPollyResilience.Catalog.Faults;
using GrpcPollyResilience.Catalog.Services;
using GrpcPollyResilience.Catalog.Store;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5101");

builder.Services.AddSingleton<ProductStore>();
builder.Services.AddSingleton<FaultState>();
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<FaultInterceptor>();
});
builder.Services.AddSingleton<FaultInterceptor>();

var app = builder.Build();

app.MapGrpcService<CatalogGrpcService>();
app.MapGet("/", () => Results.Text("GrpcPollyResilience.Catalog — gRPC :5101"));

// Lab-only admin endpoints
app.MapGet("/admin/faults", (FaultState state) => Results.Json(state.Snapshot()));

app.MapPost("/admin/faults", (FaultState state, FaultAdminRequest body) =>
{
    if (!string.IsNullOrWhiteSpace(body.Mode))
        state.Mode = body.Mode.Trim();
    if (body.DelayMs is int d)
        state.DelayMs = Math.Clamp(d, 0, 5000);
    if (body.FailCount is int f)
        state.FailCount = Math.Max(0, f);
    if (body.ResetCounters == true)
        state.ResetCounters();

    return Results.Json(state.Snapshot());
});

app.MapDelete("/admin/faults", (FaultState state) =>
{
    state.Reset();
    return Results.Json(state.Snapshot());
});

app.Run();

public sealed record FaultAdminRequest(string? Mode, int? DelayMs, int? FailCount, bool? ResetCounters);

public partial class Program;
