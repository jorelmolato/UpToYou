using Microsoft.AspNetCore.Mvc;
using UpToYou.Application;
using UpToYou.Domain;

namespace UpToYou.Api.Controllers;

[ApiController]
[Route("api/suggestions")]
public sealed class SuggestionsController(PlaceSearchService places) : ControllerBase
{
    private static readonly HashSet<string> AllowedCategories = new(StringComparer.Ordinal)
    {
        "fast_food_restaurant", "fine_dining_restaurant", "buffet_restaurant", "family_restaurant",
        "seafood_restaurant", "vegetarian_restaurant", "pizza_restaurant", "barbecue_restaurant"
    };

    private static readonly HashSet<string> AllowedServiceOptions = new(StringComparer.Ordinal)
    {
        "dine_in", "takeout", "delivery"
    };

    [HttpPost]
    [ServiceFilter(typeof(SuggestionRateLimitFilter))]
    public async Task<ActionResult<SuggestionResponse>> Create(SuggestionRequest request, CancellationToken cancellationToken)
    {
        if (request.Latitude is not >= -90 or not <= 90 ||
            request.Longitude is not >= -180 or not <= 180 ||
            request.RadiusMeters is not >= 100 or not <= 50000)
        {
            return BadRequest(new { error = "Provide valid coordinates and a radius between 100 and 50,000 meters." });
        }

        if (request.Categories is { Length: > 50 } ||
            (request.Categories?.Any(category => category is null || !AllowedCategories.Contains(category)) ?? false))
            return BadRequest(new { error = "Choose valid restaurant categories." });

        if (request.ServiceOptions is { Length: > 10 } ||
            (request.ServiceOptions?.Any(option => option is null || !AllowedServiceOptions.Contains(option)) ?? false))
            return BadRequest(new { error = "Choose valid service options." });

        var categories = request.Categories?.Distinct(StringComparer.Ordinal).ToArray() ?? [];
        var serviceOptions = request.ServiceOptions?.Distinct(StringComparer.Ordinal).ToArray() ?? [];
        var suggestion = await places.SuggestAsync(
            request.Latitude.Value, request.Longitude.Value, request.RadiusMeters.Value, request.ExcludePlaceId, categories, serviceOptions, cancellationToken);
        if (suggestion is null)
            return NotFound(new { error = "No nearby restaurants confirmed open now with a recent review were found in Google's results. Try a larger search radius or different categories." });

        var place = suggestion.Place;
        return Ok(new SuggestionResponse(
            new SuggestedPlace(place.Id, place.DisplayName, place.FormattedAddress, place.GoogleMapsUri,
                place.BusinessStatus, place.PrimaryTypeDisplayName, place.Rating, place.UserRatingCount, place.Attributions,
                place.DineIn, place.Takeout, place.Delivery),
            suggestion.Count));
    }
}

public record SuggestionRequest(double? Latitude, double? Longitude, double? RadiusMeters, string? ExcludePlaceId, string[]? Categories,
    string[]? ServiceOptions = null);
public record SuggestionResponse(SuggestedPlace Place, int Count);
public record SuggestedPlace(string? Id, LocalizedText? DisplayName, string? FormattedAddress, string? GoogleMapsUri,
    string? BusinessStatus, LocalizedText? PrimaryTypeDisplayName, double? Rating, int? UserRatingCount,
    PlaceAttribution[]? Attributions, bool? DineIn, bool? Takeout, bool? Delivery);
