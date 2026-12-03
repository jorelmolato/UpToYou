using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UpToYou.Application;
using UpToYou.Domain;

namespace UpToYou.Infrastructure;

public sealed class GooglePlacesGateway(
    GooglePlacesKey key, IHttpClientFactory clients, ILogger<GooglePlacesGateway> logger) : IPlacesGateway
{
    public async Task<IReadOnlyList<Place>> SearchNearbyAsync(
        double latitude, double longitude, double radiusMeters, IReadOnlyList<string> categories, CancellationToken cancellationToken)
    {
        var result = await SearchAsync<PlacesResponse>(
            "searchNearby",
            "places.id,places.displayName,places.formattedAddress,places.googleMapsUri,places.businessStatus,places.primaryTypeDisplayName,places.rating,places.userRatingCount,places.attributions,places.reviews.publishTime,places.currentOpeningHours.openNow,places.dineIn,places.takeout,places.delivery",
            new
            {
                includedPrimaryTypes = categories.Count == 0 ? new[] { "restaurant" } : categories,
                maxResultCount = 20,
                locationRestriction = new
                {
                    circle = new { center = new { latitude, longitude }, radius = radiusMeters }
                }
            }, cancellationToken);
        return result?.Places ?? [];
    }

    public async Task<IReadOnlyList<LocationResult>> SearchLocationsAsync(string query, CancellationToken cancellationToken)
    {
        var result = await SearchAsync<LocationsResponse>(
            "searchText",
            "places.id,places.displayName,places.formattedAddress,places.location,places.attributions",
            new { textQuery = query, pageSize = 5 }, cancellationToken);
        return result?.Places ?? [];
    }

    private async Task<T?> SearchAsync<T>(string method, string fields, object payload, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key.Value))
        {
            logger.LogError("Google Places API key is not configured.");
            throw new PlacesException(PlacesFailure.NotConfigured);
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, $"https://places.googleapis.com/v1/places:{method}");
        message.Headers.Add("X-Goog-Api-Key", key.Value);
        message.Headers.Add("X-Goog-FieldMask", fields);
        message.Content = JsonContent.Create(payload);
        try
        {
            using var client = clients.CreateClient();
            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Google Places returned HTTP {StatusCode}.", (int)response.StatusCode);
                throw new PlacesException(PlacesFailure.ServiceError);
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Unable to reach Google Places.");
            throw new PlacesException(PlacesFailure.Unreachable, ex);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Invalid response from Google Places.");
            throw new PlacesException(PlacesFailure.InvalidResponse, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Google Places request timed out.");
            throw new PlacesException(PlacesFailure.Timeout, ex);
        }
    }

    private record PlacesResponse(Place[]? Places);
    private record LocationsResponse(LocationResult[]? Places);
}
