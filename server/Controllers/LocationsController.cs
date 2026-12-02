using Microsoft.AspNetCore.Mvc;
using UpToYou.Application;
using UpToYou.Domain;

namespace UpToYou.Api.Controllers;

[ApiController]
[Route("api/locations")]
public sealed class LocationsController(PlaceSearchService places) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<LocationSearchResponse>> Search(LocationSearchRequest request, CancellationToken cancellationToken)
    {
        var query = request.Query?.Trim();
        if (string.IsNullOrWhiteSpace(query) || query.Length > 200)
            return BadRequest(new { error = "Enter a location between 1 and 200 characters." });

        var locations = await places.SearchLocationsAsync(query, cancellationToken);
        return Ok(new LocationSearchResponse(locations));
    }
}

public record LocationSearchRequest(string? Query);
public record LocationSearchResponse(IReadOnlyList<LocationResult> Locations);
