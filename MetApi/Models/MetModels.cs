using System.Runtime.Serialization;

namespace MetApi.Models;

/// <summary>
/// Specifies the time period for filtering data.
/// </summary>
public enum PeriodFilter
{
    None = 0,
    LatestHour = 1,
    LatestDay = 2
}

/// <summary>
/// Represents a row of meteorological data containing information about the date, station, and optional weather measurements.
/// </summary>
public sealed class MetDatasetRow
{
    [DataMember(Name = "Date", IsRequired = true)]
    public DateTime Date { get; set; }

    [DataMember(Name = "Station", IsRequired = true)]
    public string Station { get; set; } = string.Empty;

    [DataMember(Name = "GustWind", IsRequired = false)]
    public double? GustWind { get; set; }

    [DataMember(Name = "AirTemperature", IsRequired = false)]
    public double? AirTemperature { get; set; }
}
