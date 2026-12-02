using System.Net.Http.Json;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();

app.MapPost("/api/suggestions", async (
    SuggestionRequest request, IConfiguration configuration, IHttpClientFactory clients,
    ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    if (request.Latitude is not >= -90 or not <= 90 ||
        request.Longitude is not >= -180 or not <= 180 ||
        request.RadiusMeters is not >= 100 or not <= 50000)
    {
        return Results.BadRequest(new { error = "Provide valid coordinates and a radius between 100 and 50,000 meters." });
    }

    var apiKey = configuration["GooglePlaces:ApiKey"];
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        logger.LogError("Google Places API key is not configured.");
        return Results.Problem("Google Places is not configured. Add an API key on the server.", statusCode: 503);
    }

    using var message = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchNearby");
    message.Headers.Add("X-Goog-Api-Key", apiKey);
    message.Headers.Add("X-Goog-FieldMask", "places.id,places.displayName,places.formattedAddress,places.googleMapsUri,places.businessStatus,places.primaryTypeDisplayName,places.rating,places.userRatingCount,places.attributions");
    message.Content = JsonContent.Create(new
    {
        includedTypes = new[] { "restaurant" },
        maxResultCount = 20,
        locationRestriction = new
        {
            circle = new
            {
                center = new { latitude = request.Latitude, longitude = request.Longitude },
                radius = request.RadiusMeters
            }
        }
    });

    try
    {
        using var response = await clients.CreateClient().SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Google Places returned HTTP {StatusCode}.", (int)response.StatusCode);
            return Results.Problem("Google Places couldn't complete the search. Check the server configuration and try again.", statusCode: 502);
        }

        var result = await response.Content.ReadFromJsonAsync<PlacesResponse>(cancellationToken);
        var places = (result?.Places ?? [])
            .Where(p => p.BusinessStatus == "OPERATIONAL" && !string.IsNullOrWhiteSpace(p.Id)
                && !string.IsNullOrWhiteSpace(p.DisplayName?.Text) && !string.IsNullOrWhiteSpace(p.GoogleMapsUri))
            .ToArray();
        if (places.Length == 0)
            return Results.NotFound(new { error = "No restaurants found nearby. Try a larger search radius." });

        var alternatives = places.Where(p => p.Id != request.ExcludePlaceId).ToArray();
        var candidates = alternatives.Length > 0 ? alternatives : places;
        var place = candidates[Random.Shared.Next(candidates.Length)];
        return Results.Ok(new { place, count = places.Length });
    }
    catch (HttpRequestException ex)
    {
        logger.LogError(ex, "Unable to reach Google Places.");
        return Results.Problem("Couldn't reach Google Places. Please try again.", statusCode: 502);
    }
    catch (JsonException ex)
    {
        logger.LogError(ex, "Invalid response from Google Places.");
        return Results.Problem("Google Places returned an unexpected response.", statusCode: 502);
    }
    catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        logger.LogError("Google Places request timed out.");
        return Results.Problem("Google Places took too long to respond. Please try again.", statusCode: 504);
    }
});

app.Run();

record SuggestionRequest(double? Latitude, double? Longitude, double? RadiusMeters, string? ExcludePlaceId);
record PlacesResponse(Place[]? Places);
record Place(string? Id, LocalizedText? DisplayName, string? FormattedAddress, string? GoogleMapsUri,
    string? BusinessStatus, LocalizedText? PrimaryTypeDisplayName, double? Rating, int? UserRatingCount,
    PlaceAttribution[]? Attributions);
record LocalizedText(string? Text);
record PlaceAttribution(string? Provider, string? ProviderUri);
