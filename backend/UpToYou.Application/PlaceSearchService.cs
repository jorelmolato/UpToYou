using UpToYou.Domain;

namespace UpToYou.Application;

public sealed class PlaceSearchService(IPlacesGateway places, TimeProvider timeProvider)
{
    public async Task<Suggestion?> SuggestAsync(
        double latitude, double longitude, double radiusMeters, string? excludePlaceId,
        IReadOnlyList<string> categories, IReadOnlyList<string> serviceOptions, CancellationToken cancellationToken)
    {
        var result = await places.SearchNearbyAsync(latitude, longitude, radiusMeters, categories, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var eligible = result.Where(place => place.IsEligible(now) && place.SupportsAll(serviceOptions)).ToArray();
        if (eligible.Length == 0) return null;

        var alternatives = eligible.Where(place => place.Id != excludePlaceId).ToArray();
        var candidates = alternatives.Length > 0 ? alternatives : eligible;
        return new Suggestion(candidates[Random.Shared.Next(candidates.Length)], eligible.Length);
    }

    public async Task<IReadOnlyList<LocationResult>> SearchLocationsAsync(string query, CancellationToken cancellationToken)
    {
        var locations = await places.SearchLocationsAsync(query, cancellationToken);
        return locations.Where(place => !string.IsNullOrWhiteSpace(place.Id)
            && !string.IsNullOrWhiteSpace(place.DisplayName?.Text)
            && place.Location?.Latitude is >= -90 and <= 90
            && place.Location?.Longitude is >= -180 and <= 180).ToArray();
    }
}

public record Suggestion(Place Place, int Count);
