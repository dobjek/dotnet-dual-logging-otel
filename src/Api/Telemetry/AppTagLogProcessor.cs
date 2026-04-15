using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Api.Telemetry;

/// <summary>
/// Custom OpenTelemetry log processor that stamps every log record with
/// an <c>app.tag</c> attribute for filtering in Application Insights or any OTLP backend.
/// </summary>
/// <remarks>
/// <para>
/// When multiple services export logs to the same telemetry backend (e.g., a shared
/// Application Insights resource), this processor lets you isolate logs per service
/// using a simple query filter.
/// </para>
/// <para>
/// <b>KQL query example (Azure Application Insights):</b>
/// <code>
/// traces | where customDimensions["app.tag"] == "my-api"
/// </code>
/// </para>
/// <para>
/// <b>Registration:</b> Add inside <c>builder.Logging.AddOpenTelemetry()</c>, not
/// on the service-level <c>.WithLogging()</c> (which won't receive <c>ILogger&lt;T&gt;</c> calls).
/// </para>
/// </remarks>
/// <example>
/// <code>
/// builder.Logging.AddOpenTelemetry(options =>
/// {
///     options.AddProcessor(new AppTagLogProcessor("my-api"));
/// });
/// </code>
/// </example>
public sealed class AppTagLogProcessor : BaseProcessor<LogRecord>
{
    private readonly KeyValuePair<string, object?> _tag;

    /// <summary>
    /// Initializes a new instance of <see cref="AppTagLogProcessor"/> with the specified tag value.
    /// </summary>
    /// <param name="appTag">
    /// The value to stamp on every log record as <c>app.tag</c>.
    /// Typically set via configuration (e.g., <c>Telemetry:AppTag</c>).
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="appTag"/> is null.</exception>
    public AppTagLogProcessor(string appTag)
    {
        ArgumentNullException.ThrowIfNull(appTag);
        _tag = new KeyValuePair<string, object?>("app.tag", appTag);
    }

    /// <summary>
    /// Called when a log record is ending. Appends the <c>app.tag</c> attribute
    /// to the record's attribute collection so it is exported with every log entry.
    /// </summary>
    /// <param name="data">The log record to enrich.</param>
    public override void OnEnd(LogRecord data)
    {
        // The default attribute collection may be read-only, so we copy into
        // a mutable list before appending the tag.
        var existing = data.Attributes as List<KeyValuePair<string, object?>>
                       ?? data.Attributes?.ToList()
                       ?? [];

        existing.Add(_tag);
        data.Attributes = existing;
    }
}
