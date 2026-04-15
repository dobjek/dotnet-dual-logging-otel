# .NET Dual Logging Pipeline (Serilog + OpenTelemetry)

A production-tested .NET 10 template demonstrating how to run **Serilog** and **OpenTelemetry** as parallel logging pipelines -- local dev console/file logging alongside cloud telemetry export, without one breaking the other.

## Architecture

```
                        ILogger<T>
                            |
              +-------------+-------------+
              |                           |
    [Pipeline 1: Serilog]      [Pipeline 2: OpenTelemetry]
              |                           |
     +--------+--------+        +--------+--------+
     |                 |        |                 |
  Console           File    AppTagLog         Exporter
  (dev)           (rolling)  Processor     (Azure Monitor,
                             (stamps         OTLP, etc.)
                             app.tag)
```

Both pipelines receive every `ILogger<T>` call. They run independently and do not interfere with each other.

## Critical Pitfalls

These are real-world issues that silently break dual logging. The template avoids both.

### Pitfall 1: `.UseSerilog()` kills OpenTelemetry

```csharp
// BAD -- replaces ALL ILoggerProvider instances (including OpenTelemetry)
builder.Host.UseSerilog();

// GOOD -- adds Serilog as an ADDITIONAL provider alongside OpenTelemetry
builder.Logging.AddSerilog(serilogLogger, dispose: true);
```

**Why it breaks:** `UseSerilog()` calls `ClearProviders()` internally and installs Serilog as the sole logging provider. Any other `ILoggerProvider` (including OpenTelemetry) is silently removed. Logs appear fine in the console, but nothing reaches your cloud backend.

### Pitfall 2: `.WithLogging()` never receives `ILogger<T>` calls

```csharp
// BAD -- registers OTel's own LoggerProvider, NOT an ILoggerProvider
builder.Services.AddOpenTelemetry().WithLogging();

// GOOD -- registers on ILoggingBuilder as a proper ILoggerProvider
builder.Logging.AddOpenTelemetry(options => { ... });
```

**Why it breaks:** `.WithLogging()` registers OpenTelemetry's `LoggerProvider` on the service container, but .NET's `ILogger<T>` dispatches only to `ILoggerProvider` instances registered on `ILoggingBuilder`. The OTel provider exists but never receives any log calls.

## AppTagLogProcessor: Custom Dimension Stamping

The `AppTagLogProcessor` stamps every log record with an `app.tag` attribute before export. This is invaluable when multiple services share a telemetry backend.

```csharp
// Registration (inside builder.Logging.AddOpenTelemetry):
options.AddProcessor(new AppTagLogProcessor("my-api"));
```

**Query in Azure Application Insights (KQL):**

```kql
// Filter logs to a single service
traces | where customDimensions["app.tag"] == "my-api"

// Count errors per service
traces
| where severityLevel >= 3
| summarize count() by tostring(customDimensions["app.tag"])
```

The tag value is configurable via `Telemetry:AppTag` in `appsettings.json`.

## Structured Logging: Do's and Don'ts

### DO: Named placeholders

```csharp
logger.LogInformation("Fetching {Days}-day forecast for {City}", days, city);
```

Each placeholder becomes a queryable dimension:

```kql
traces | where customDimensions["City"] == "Seattle"
traces | where toint(customDimensions["Days"]) > 7
```

### DON'T: String interpolation

```csharp
// BAD -- parameters are baked into the string, not indexed
logger.LogInformation($"Fetching {days}-day forecast for {city}");
```

### DON'T: Positional placeholders

```csharp
// BAD -- works, but dimensions are named {0}, {1} instead of {City}, {Days}
logger.LogInformation("Fetching forecast for {0}, {1} days", city, days);
```

## Project Structure

```
dotnet-dual-logging-otel/
├── src/
│   └── Api/
│       ├── Api.csproj
│       ├── Program.cs                    # The star: dual pipeline setup
│       ├── Telemetry/
│       │   └── AppTagLogProcessor.cs     # Custom OTel processor
│       ├── Endpoints/
│       │   └── WeatherEndpoints.cs       # Minimal API endpoints
│       ├── Models/
│       │   └── WeatherForecast.cs        # Simple record type
│       ├── Services/
│       │   └── WeatherService.cs         # Structured logging showcase
│       ├── appsettings.json
│       └── appsettings.Development.json
├── DualLogging.sln
└── README.md
```

## Quick Start

```bash
# Clone and run
git clone https://github.com/dobjek/dotnet-dual-logging-otel.git
cd dotnet-dual-logging-otel
dotnet run --project src/Api

# Open Scalar API docs
# http://localhost:5000/scalar/v2
```

## Adding Cloud Exporters

### Azure Monitor (Application Insights)

1. Add the NuGet package:

```bash
dotnet add src/Api package Azure.Monitor.OpenTelemetry.Exporter
```

2. Uncomment the exporter lines in `Program.cs`:

```csharp
// In builder.Logging.AddOpenTelemetry():
options.AddAzureMonitorLogExporter(o => o.ConnectionString = aiConnectionString);

// In .WithTracing():
.AddAzureMonitorTraceExporter(o => o.ConnectionString = aiConnectionString)

// In .WithMetrics():
.AddAzureMonitorMetricExporter(o => o.ConnectionString = aiConnectionString)
```

3. Set the connection string:

```json
{
  "ConnectionStrings": {
    "ApplicationInsights": "InstrumentationKey=...;IngestionEndpoint=..."
  }
}
```

### Generic OTLP (Jaeger, Grafana, Aspire Dashboard, etc.)

1. Add the NuGet package:

```bash
dotnet add src/Api package OpenTelemetry.Exporter.OpenTelemetryProtocol
```

2. Uncomment in `Program.cs`:

```csharp
options.AddOtlpExporter();
```

3. Set the endpoint via environment variable or config:

```bash
export OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
```

## Configuration Reference

| Config Key | Default | Description |
|---|---|---|
| `Telemetry:AppTag` | `my-api` | Value stamped on every log as `app.tag` |
| `ConnectionStrings:ApplicationInsights` | *(empty)* | Enables OTel traces/metrics when set |
| `Serilog:WriteTo` | File sink | Serilog file sink config (rolling daily) |

## Dependencies

| Package | Purpose |
|---|---|
| `Serilog.AspNetCore` | Serilog integration + request logging middleware |
| `Serilog.Settings.Configuration` | Read Serilog config from appsettings.json |
| `OpenTelemetry.Extensions.Hosting` | OpenTelemetry host integration |
| `OpenTelemetry.Instrumentation.AspNetCore` | Auto-instrument HTTP requests |
| `OpenTelemetry.Instrumentation.Http` | Auto-instrument outbound HttpClient |
| `OpenTelemetry.Instrumentation.Runtime` | .NET runtime metrics (GC, threads) |
| `Scalar.AspNetCore` | API documentation UI |

## License

MIT

---

Built by [Eugene Dobrenko](https://github.com/dobjek)
