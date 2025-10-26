using MetApi.Models;
using MetApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MetApi.Controllers;

/// <summary>
/// Retrieves weather data from the Swedish Meteorological and Hydrological Institute (SMHI) Open Data API.
/// </summary>
[ApiController]
[Produces("application/json")]
[Route("api/[controller]/[action]")]
public sealed class MetDataController(MetHttpService client) : ControllerBase
{
    /// <summary>
    /// Returns TRUE if endpoint can be reached.
    /// </summary>
    /// <returns>true</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<bool> Ping() => true;

    /// <summary>
    /// Publishes a strongly-typed dataset for parameters Gust wind and Air temperature with observation headers Date and Station name.
    /// </summary>
    /// <param name="period">0 = None, 1 = LatestHour, 2 = LatestDay</param>
    /// <param name="station">The ID of the station</param>
    /// <returns></returns>
    [Route("{period}/{station?}")]
    [HttpGet]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    // ThoBa note: Problem() result produced via exception handler middleware!
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<MetDatasetRow[]>> GetWindDataset(PeriodFilter period, string? station = null)
    {
        List<MetDatasetRow> dataset = await client.GetDatasetAsync(period, station).ConfigureAwait(false);
        if (dataset is null || dataset.Count < 1)
        {
            return NoContent();
        }
        else return Ok(dataset.ToArray());
    }
}
