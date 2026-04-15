using Api.Models;

namespace Api.Services;

/// <summary>
/// Sample service demonstrating structured logging best practices with <c>ILogger&lt;T&gt;</c>.
/// </summary>
/// <remarks>
/// <para><b>Structured logging rules:</b></para>
/// <list type="bullet">
///   <item>
///     <b>DO</b> use named placeholders:
///     <c>logger.LogInformation("Fetching {Days}-day forecast for {City}", days, city)</c>
///   </item>
///   <item>
///     <b>DO NOT</b> use string interpolation:
///     <c>logger.LogInformation($"Fetching {days}-day forecast for {city}")</c>
///   </item>
/// </list>
/// <para>
/// String interpolation destroys structured logging -- parameters become part of the message
/// string instead of being indexed as separate, queryable dimensions in your telemetry backend.
/// </para>
/// </remarks>
public sealed class WeatherService(ILogger<WeatherService> logger)
{
    private static readonly string[] Summaries =
        ["Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"];

    /// <summary>
    /// Generates a weather forecast for the specified city and number of days.
    /// </summary>
    /// <param name="city">The city to generate a forecast for.</param>
    /// <param name="days">Number of days to forecast (1-14).</param>
    /// <returns>An array of <see cref="WeatherForecast"/> entries.</returns>
    public WeatherForecast[] GetForecasts(string city, int days)
    {
        // GOOD: Named placeholders -- each becomes a queryable dimension in Application Insights.
        //
        // In KQL:  traces | where customDimensions["City"] == "Seattle"
        //          traces | where toint(customDimensions["Days"]) > 7
        logger.LogInformation("Fetching {Days}-day forecast for {City}", days, city);

        var forecasts = Enumerable.Range(1, days)
            .Select(i => new WeatherForecast(
                DateOnly.FromDateTime(DateTime.Now.AddDays(i)),
                Random.Shared.Next(-20, 55),
                Summaries[Random.Shared.Next(Summaries.Length)]))
            .ToArray();

        // GOOD: Multiple structured parameters -- avg temp is a separate indexed field.
        logger.LogDebug(
            "Generated {Count} forecasts for {City}, avg temp {AvgTemp:F1}C",
            forecasts.Length,
            city,
            forecasts.Average(f => f.TemperatureC));

        return forecasts;
    }

    /// <summary>
    /// Looks up a single day's forecast by date.
    /// </summary>
    /// <param name="city">The city to look up.</param>
    /// <param name="date">The date to retrieve a forecast for.</param>
    /// <returns>A <see cref="WeatherForecast"/> if the date is valid; otherwise <c>null</c>.</returns>
    public WeatherForecast? GetByDate(string city, DateOnly date)
    {
        logger.LogInformation("Looking up forecast for {City} on {Date}", city, date);

        if (date < DateOnly.FromDateTime(DateTime.Now))
        {
            // GOOD: Warning with structured context for filtering/alerting.
            logger.LogWarning("Requested forecast for past date {Date} in {City}", date, city);
            return null;
        }

        var forecast = new WeatherForecast(
            date,
            Random.Shared.Next(-20, 55),
            Summaries[Random.Shared.Next(Summaries.Length)]);

        logger.LogDebug("Returning forecast for {City} on {Date}: {TemperatureC}C", city, date, forecast.TemperatureC);

        return forecast;
    }

    // ========================================================================
    // ANTI-PATTERN REFERENCE (DO NOT DO THIS)
    // ========================================================================
    //
    // BAD -- String interpolation:
    //   logger.LogInformation($"Fetching {days}-day forecast for {city}");
    //
    //   The message is evaluated BEFORE the logger sees it. The result is a
    //   flat string. Parameters are NOT indexed as separate dimensions. You lose:
    //     - Queryable dimensions in Application Insights / Grafana / Seq
    //     - Log grouping by message template (all messages look unique)
    //     - Parameter-level filtering and alerting
    //
    // BAD -- String concatenation:
    //   logger.LogWarning("Forecast request " + city + " " + days.ToString());
    //
    //   Same problems as interpolation, plus harder to read.
    //
    // BAD -- No named placeholders:
    //   logger.LogInformation("Fetching forecast for {0} for {1} days", city, days);
    //
    //   Positional placeholders ({0}, {1}) work but produce generic dimension
    //   names instead of meaningful ones like {City} and {Days}.
    // ========================================================================
}
