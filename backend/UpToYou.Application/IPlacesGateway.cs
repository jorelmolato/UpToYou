using UpToYou.Domain;

namespace UpToYou.Application;

public interface IPlacesGateway
{
    Task<IReadOnlyList<Place>> SearchNearbyAsync(double latitude, double longitude, double radiusMeters, IReadOnlyList<string> categories, CancellationToken cancellationToken);
    Task<IReadOnlyList<LocationResult>> SearchLocationsAsync(string query, CancellationToken cancellationToken);
}

public enum PlacesFailure
{
    NotConfigured,
    ServiceError,
    Unreachable,
    InvalidResponse,
    Timeout
}

public sealed class PlacesException(PlacesFailure failure, Exception? innerException = null)
    : Exception($"Places service failure: {failure}.", innerException)
{
    public PlacesFailure Failure { get; } = failure;
}
