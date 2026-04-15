namespace Api.Models;

/// <summary>
/// A weather forecast for a single day.
/// </summary>
public sealed record WeatherForecast(DateOnly Date, int TemperatureC, string Summary)
{
    /// <summary>Temperature converted to Fahrenheit.</summary>
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
