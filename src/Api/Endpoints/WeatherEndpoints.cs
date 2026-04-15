using Api.Services;

namespace Api.Endpoints;

/// <summary>
/// Sample Minimal API endpoints demonstrating structured logging through the service layer.
/// </summary>
public static class WeatherEndpoints
{
    /// <summary>
    /// Maps all weather-related endpoints under <c>/api/weather</c>.
    /// </summary>
    public static void MapWeatherEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/weather")
            .WithTags("Weather");

        group.MapGet("/forecast/{city}", (string city, int? days, WeatherService service) =>
        {
            var count = Math.Clamp(days ?? 5, 1, 14);
            var forecasts = service.GetForecasts(city, count);
            return Results.Ok(forecasts);
        })
        .WithName("GetForecast")
        .WithSummary("Get weather forecast for a city (default 5 days, max 14)")
        .WithOpenApi();

        group.MapGet("/forecast/{city}/{date}", (string city, DateOnly date, WeatherService service) =>
        {
            var forecast = service.GetByDate(city, date);
            return forecast is not null
                ? Results.Ok(forecast)
                : Results.NotFound(new { message = $"No forecast available for {city} on {date}" });
        })
        .WithName("GetForecastByDate")
        .WithSummary("Get weather forecast for a specific city and date")
        .WithOpenApi();

        group.MapGet("/health", () => Results.Ok(new
        {
            status = "healthy",
            timestamp = DateTime.UtcNow,
            message = "Dual logging pipeline is active"
        }))
        .WithName("HealthCheck")
        .WithSummary("Health check endpoint")
        .WithOpenApi();
    }
}
