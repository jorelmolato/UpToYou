using Microsoft.AspNetCore.Mvc;
using UpToYou.Application;
using UpToYou.Domain;

namespace UpToYou.Api.Controllers;

[ApiController]
[Route("api/suggestions")]
public sealed class SuggestionsController(PlaceSearchService places) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SuggestionResponse>> Create(SuggestionRequest request, CancellationToken cancellationToken)
    {
        if (request.Latitude is not >= -90 or not <= 90 ||
            request.Longitude is not >= -180 or not <= 180 ||
            request.RadiusMeters is not >= 100 or not <= 50000)
        {
            return BadRequest(new { error = "Provide valid coordinates and a radius between 100 and 50,000 meters." });
        }

        var suggestion = await places.SuggestAsync(
            request.Latitude.Value, request.Longitude.Value, request.RadiusMeters.Value, request.ExcludePlaceId, cancellationToken);
        if (suggestion is null)
            return NotFound(new { error = "No nearby restaurants with a recent review were found in Google's results. Try a larger search radius." });

        var place = suggestion.Place;
        return Ok(new SuggestionResponse(
            new SuggestedPlace(place.Id, place.DisplayName, place.FormattedAddress, place.GoogleMapsUri,
                place.BusinessStatus, place.PrimaryTypeDisplayName, place.Rating, place.UserRatingCount, place.Attributions),
            suggestion.Count));
    }
}

public record SuggestionRequest(double? Latitude, double? Longitude, double? RadiusMeters, string? ExcludePlaceId);
public record SuggestionResponse(SuggestedPlace Place, int Count);
public record SuggestedPlace(string? Id, LocalizedText? DisplayName, string? FormattedAddress, string? GoogleMapsUri,
    string? BusinessStatus, LocalizedText? PrimaryTypeDisplayName, double? Rating, int? UserRatingCount,
    PlaceAttribution[]? Attributions);
