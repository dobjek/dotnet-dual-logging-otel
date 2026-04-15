using Api.Endpoints;
using Api.Services;
using Api.Telemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// --- Configuration ---
var appTag = builder.Configuration["Telemetry:AppTag"] ?? "my-api";
var aiConnectionString = builder.Configuration["ConnectionStrings:ApplicationInsights"];

// ================================================================
// DUAL LOGGING PIPELINE
// ================================================================
//
// This template runs two independent logging pipelines in parallel:
//
//   ILogger<T>
//       |
//       +---> [Pipeline 1] Serilog        --> Console + File  (local dev)
//       |
//       +---> [Pipeline 2] OpenTelemetry  --> OTLP export     (cloud/prod)
//
// Both pipelines receive every ILogger<T> call. They do NOT
// interfere with each other when registered correctly.
//
// CRITICAL PITFALLS (learned the hard way):
//
//   1. Do NOT use .UseSerilog() on the host builder.
//      It REPLACES all ILoggerProvider instances, which kills the
//      OpenTelemetry exporter. Use .AddSerilog() inside ConfigureLogging()
//      instead -- it ADDS Serilog as an additional provider.
//
//   2. Do NOT use .WithLogging() on services.AddOpenTelemetry().
//      It registers OpenTelemetry's own LoggerProvider, which is NOT an
//      ILoggerProvider. ILogger<T> calls never reach it. Use
//      logging.AddOpenTelemetry() on ILoggingBuilder instead.
//
// ================================================================

// ──────────────────────────────────────────────────────────
// Pipeline 1: SERILOG — Local development (Console + File)
// ──────────────────────────────────────────────────────────
//
// Create the Serilog logger with code-level defaults (console),
// then overlay file sinks from appsettings via ReadFrom.Configuration().
//
// IMPORTANT: Register via builder.Logging.AddSerilog(), NOT
//            builder.Host.UseSerilog(). See pitfall #1 above.
//
var serilogLogger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console(
        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .ReadFrom.Configuration(builder.Configuration) // picks up File sink from appsettings
    .Enrich.FromLogContext()
    .CreateLogger();

// Set the static logger so UseSerilogRequestLogging() middleware works.
Log.Logger = serilogLogger;

// Register as an ADDITIONAL provider alongside OpenTelemetry.
builder.Logging.AddSerilog(serilogLogger, dispose: true);

// ──────────────────────────────────────────────────────────
// Pipeline 2: OPENTELEMETRY — Cloud export (Azure Monitor / OTLP)
// ──────────────────────────────────────────────────────────
//
// Registered on ILoggingBuilder, NOT via .WithLogging() on the
// service-level OpenTelemetry builder. See pitfall #2 above.
//
// The AppTagLogProcessor stamps every log record with an "app.tag"
// custom dimension, enabling per-service filtering in shared backends.
//
// Guarded by connection string — if not configured, OTel logs are
// still processed (and the AppTagLogProcessor still runs) but nothing
// is exported. This lets you verify the processor locally.
//
builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.ParseStateValues = true;

    // Stamp every log record with app.tag for cloud filtering.
    // Query: traces | where customDimensions["app.tag"] == "my-api"
    options.AddProcessor(new AppTagLogProcessor(appTag));

    // ─── UNCOMMENT YOUR EXPORTER ───
    // Azure Monitor:
    // options.AddAzureMonitorLogExporter(o => o.ConnectionString = aiConnectionString);
    //
    // Generic OTLP:
    // options.AddOtlpExporter();
});

// ──────────────────────────────────────────────────────────
// TRACES & METRICS (OpenTelemetry)
// ──────────────────────────────────────────────────────────
//
// Traces and metrics use the service builder pattern
// (.WithTracing / .WithMetrics) because they do NOT have
// the same provider-replacement issue as logging.
//
// Only configured when a connection string is provided.
//
if (!string.IsNullOrEmpty(aiConnectionString))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService("DualLoggingDemo"))
        .WithTracing(tp => tp
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation())
            // .AddAzureMonitorTraceExporter(o => o.ConnectionString = aiConnectionString)
        .WithMetrics(mp => mp
            .AddAspNetCoreInstrumentation()
            .AddRuntimeInstrumentation());
            // .AddAzureMonitorMetricExporter(o => o.ConnectionString = aiConnectionString)
}

// ──────────────────────────────────────────────────────────
// APPLICATION SERVICES
// ──────────────────────────────────────────────────────────
builder.Services.AddSingleton<WeatherService>();
builder.Services.AddOpenApi();

var app = builder.Build();

// Serilog request logging middleware — logs HTTP request summaries
// (method, path, status code, elapsed time) as structured log entries.
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapWeatherEndpoints();

app.Run();
