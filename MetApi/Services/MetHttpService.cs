using MetApi.Models;
using System.Globalization;
using System.Text.Json;

namespace MetApi.Services;

public sealed class MetHttpService
{
    const string UNKNOWN_STATION = "Unknown";

    enum MetVariable
    {
        GustWind = 1,
        AirTemperature = 2
    }

    readonly HttpClient _client;

    public MetHttpService(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client, nameof(client));

        _client = client;
        // ThoBa note: BaseAddress must end with a trailing slash to ensure proper merging!
        _client.BaseAddress = new Uri("https://opendata-download-metobs.smhi.se/api/version/latest/");
        _client.DefaultRequestHeaders.Accept.Add(new("application/json"));
    }

    /// <summary>
    /// Determines the route string based on the specified period filter.
    /// </summary>
    /// <param name="period">The period filter indicating the desired time range.</param>
    /// <returns>A string representing the route for the specified period. Returns "latest-hour" if the period is 
    /// not recognized.</returns>
    static string GetPeriodRoute(PeriodFilter period)
    {
        return period switch
        {
            PeriodFilter.LatestHour => "latest-hour",
            PeriodFilter.LatestDay => "latest-day",
            _ => "latest-hour"
        };
    }

    /// <summary>
    /// Deserializes meteorological data from a JSON string and populates the provided dataset with the parsed values.
    /// </summary>
    /// <remarks>The method parses the JSON string to extract values and their associated quality indicators.
    /// Only values marked as 'Good' and not NaN are added to the dataset. The date is converted from UNIX time
    /// milliseconds to a <see cref="DateTime"/> object. If a dataset row for a specific date already exists, the row
    /// value is updated; otherwise, a new row is created and the value added.</remarks>
    /// <param name="json">The JSON string containing meteorological data to be deserialized.</param>
    /// <param name="variable">The type of meteorological variable to extract.</param>
    /// <param name="dataset">The list of <see cref="MetDatasetRow"/> objects to populate with the deserialized data.</param>
    static void DeserializeMetData(string json, bool isStationSet, MetVariable variable, List<MetDatasetRow> dataset)
    {
        static DateTime ConvertUnixTime(long unixTime)
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(unixTime).LocalDateTime;
        }

        static double ConvertToDouble(string? value)
        {
            if (double.TryParse(value, CultureInfo.InvariantCulture, out double result))
                return result;
            return double.NaN;
        }

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (isStationSet)
        {
            if (root.TryGetProperty("station", out JsonElement stationElement)
                && stationElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement stationItem in stationElement.EnumerateArray())
                {
                    string station = stationItem.GetProperty("name").GetString() ?? UNKNOWN_STATION;
                    if (stationItem.TryGetProperty("value", out JsonElement valueElement)
                        && valueElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement item in valueElement.EnumerateArray())
                        {
                            // Value is presented as string by SMHI -> convert to floating point representation.
                            double value = ConvertToDouble(item.GetProperty("value").GetString());
                            char? quality = item.GetProperty("quality").GetString()?[0];
                            // Only add value if Good and not NaN.
                            if (quality == 'G' && !double.IsNaN(value))
                            {
                                // Date is presented in UNIX time milliseconds by SMHI -> convert to DateTime.
                                DateTime date = ConvertUnixTime(item.GetProperty("date").GetInt64());
                                MetDatasetRow? row = dataset.FirstOrDefault(r => r.Date == date && r.Station.Equals(station));
                                if (row is null)
                                {
                                    if (variable == MetVariable.GustWind)
                                    {
                                        row = new MetDatasetRow { Date = date, Station = station, GustWind = value };
                                    }
                                    else row = new MetDatasetRow { Date = date, Station = station, AirTemperature = value };
                                    dataset.Add(row);
                                }
                                else
                                {
                                    if (variable == MetVariable.GustWind)
                                    {
                                        row.GustWind = value;
                                    }
                                    else row.AirTemperature = value;
                                }
                            }
                        }
                    }
                }
            }
        }
        else
        {
            string station = UNKNOWN_STATION;
            if (root.TryGetProperty("station", out JsonElement stationElement)
                && stationElement.ValueKind == JsonValueKind.Object)
            {
                station = stationElement.GetProperty("name").GetString() ?? UNKNOWN_STATION;
            }
            if (root.TryGetProperty("value", out JsonElement valueElement)
                && valueElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in valueElement.EnumerateArray())
                {
                    // Value is presented as string by SMHI -> convert to floating point representation.
                    double value = ConvertToDouble(item.GetProperty("value").GetString());
                    char? quality = item.GetProperty("quality").GetString()?[0];
                    // Only add value if Good and not NaN.
                    if (quality == 'G' && !double.IsNaN(value))
                    {
                        // Date is presented in UNIX time milliseconds by SMHI -> convert to DateTime.
                        DateTime date = ConvertUnixTime(item.GetProperty("date").GetInt64());
                        MetDatasetRow? row = dataset.FirstOrDefault(r => r.Date == date);
                        if (row is null)
                        {
                            if (variable == MetVariable.GustWind)
                            {
                                row = new MetDatasetRow { Date = date, Station = station, GustWind = value };
                            }
                            else row = new MetDatasetRow { Date = date, Station = station, AirTemperature = value };
                            dataset.Add(row);
                        }
                        else
                        {
                            if (variable == MetVariable.GustWind)
                            {
                                row.GustWind = value;
                            }
                            else row.AirTemperature = value;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Asynchronously retrieves meteorological data for gust wind and air temperature for a specified station.
    /// </summary>
    /// <remarks>This method fetches data in parallel for gust wind and air temperature parameters from the
    /// specified station. The data is deserialized and returned as a list of <see cref="MetDatasetRow"/>. Ensure that
    /// the station identifier is valid to avoid unsuccessful data retrieval.</remarks>
    /// <param name="station">The identifier of the station for which to retrieve data. Cannot be null or empty.</param>
    /// <returns>A task representing the asynchronous operation. The task result contains a list of <see cref="MetDatasetRow"/>
    /// objects representing the retrieved data. The list will be empty if no data is available.</returns>
    public async Task<List<MetDatasetRow>> GetDatasetAsync(PeriodFilter period, string? station)
    {
        bool isStationSet = string.IsNullOrWhiteSpace(station);
        string stationRoute;
        if (isStationSet)
        {
            // If all stations are requested, period always defaults to latest hour.
            period = PeriodFilter.LatestHour;
            stationRoute = "station-set/all";
        }
        else
        {
            stationRoute = $"station/{station}";
        }
        string periodRoute = GetPeriodRoute(period);
        // Retrieve gust wind and air temperature data in parallel.
        Task<HttpResponseMessage> gust = _client.GetAsync(new Uri(_client.BaseAddress!,
            $"parameter/21/{stationRoute}/period/{periodRoute}/data.json"));
        Task<HttpResponseMessage> temp = _client.GetAsync(new Uri(_client.BaseAddress!,
            $"parameter/1/{stationRoute}/period/{periodRoute}/data.json"));
        HttpResponseMessage[] results = await Task.WhenAll(gust, temp).ConfigureAwait(false);
        List<MetDatasetRow> dataset = [];
        // ThoBa note: for certain stations, not all parameters may be available so do not use EnsureSuccessStatusCode
        // below, but instead check if any of the two requested parameters returned a result and return at least
        // a partial dataset!
        if (results.Length > 0)
        {
            // Deserialize gust wind results.
            if (results[0].IsSuccessStatusCode)
            {
                DeserializeMetData(await results[0].Content.ReadAsStringAsync().ConfigureAwait(false),
                    isStationSet, MetVariable.GustWind, dataset);
            }
            // Deserialize air temperature results.
            if (results.Length > 1 && results[1].IsSuccessStatusCode)
            {
                DeserializeMetData(await results[1].Content.ReadAsStringAsync().ConfigureAwait(false),
                    isStationSet, MetVariable.AirTemperature, dataset);
            }
            // ThoBa note: sort dataset by date ascending not required -> smhi api already sends data sorted!
        }
        return await Task.FromResult(dataset);
    }
}
