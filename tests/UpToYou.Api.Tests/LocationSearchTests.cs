using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UpToYou.Infrastructure;

namespace UpToYou.Api.Tests;

public class LocationSearchTests
{
    [Fact]
    public async Task SuggestionLimitReturns429WithoutCallingGoogleAndDoesNotLimitLocations()
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();
        var request = new { latitude = 14.55, longitude = 121.02, radiusMeters = 3000 };

        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/suggestions", request)).StatusCode);

        var limited = await client.PostAsJsonAsync("/api/suggestions", request);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.NotNull(limited.Headers.RetryAfter?.Delta);
        using var body = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        Assert.Contains("limit", body.RootElement.GetProperty("error").GetString());
        Assert.Equal(30, handler.RequestCount);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/locations", new { query = "Tokyo" })).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForwardedAddressesAreUsedOnlyFromConfiguredProxies(bool trusted)
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler, simulateProxy: true, trustProxy: trusted);
        using var client = factory.CreateClient();

        async Task<HttpStatusCode> Send(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/suggestions");
            request.Content = JsonContent.Create(new { latitude = 14.55, longitude = 121.02, radiusMeters = 3000 });
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NotFound, await Send(trusted ? "192.0.2.1" : $"192.0.2.{i + 1}"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await Send(trusted ? "192.0.2.200, 192.0.2.1" : "192.0.2.200"));
        if (trusted)
            Assert.Equal(HttpStatusCode.NotFound, await Send("192.0.2.2"));
    }

    [Fact]
    public async Task ServesFrontendWithoutMaskingUnknownApiRoutes()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), $"UpToYou-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(webRoot);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), "<html>UpToYou</html>");
            var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
            using var factory = new ApiFactory(handler, webRoot: webRoot);
            using var client = factory.CreateClient();

            var home = await client.GetAsync("/");
            Assert.Equal(HttpStatusCode.OK, home.StatusCode);
            Assert.Contains("UpToYou", await home.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/unknown")).StatusCode);
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ReturnsOnlyValidLocationsAndSendsTextSearch()
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, """
            {"places":[
              {"id":"one","displayName":{"text":"Makati"},"formattedAddress":"Makati, Philippines","location":{"latitude":14.55,"longitude":121.02}},
              {"id":"missing-coordinate","displayName":{"text":"Incomplete"},"location":{"latitude":14}},
              {"id":"bad-coordinate","displayName":{"text":"Invalid"},"location":{"latitude":100,"longitude":0}}
            ]}
            """);
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/locations", new { query = "  Makati  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var locations = result.RootElement.GetProperty("locations");
        Assert.Equal(1, locations.GetArrayLength());
        Assert.Equal("one", locations[0].GetProperty("id").GetString());
        Assert.Equal(14.55, locations[0].GetProperty("location").GetProperty("latitude").GetDouble());
        Assert.EndsWith("/places:searchText", handler.RequestUri);
        Assert.Contains("places.location", handler.FieldMask);
        using var request = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal("Makati", request.RootElement.GetProperty("textQuery").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectsEmptySearches(string query)
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/locations", new { query });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(handler.RequestUri);
    }

    [Fact]
    public async Task ReturnsEmptyResultsAndSurfacesGoogleErrors()
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var empty = await client.PostAsJsonAsync("/api/locations", new { query = "somewhere" });
        using var result = JsonDocument.Parse(await empty.Content.ReadAsStringAsync());
        Assert.Empty(result.RootElement.GetProperty("locations").EnumerateArray());

        handler.StatusCode = HttpStatusCode.Forbidden;
        var failed = await client.PostAsJsonAsync("/api/locations", new { query = "somewhere" });
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
    }

    [Fact]
    public async Task NearbySearchStillFiltersAndExcludesPreviousPick()
    {
        var recent = DateTimeOffset.UtcNow.AddDays(-1).ToString("O");
        var handler = new PlacesHandler(HttpStatusCode.OK, $$"""
            {"places":[
              {"id":"previous","displayName":{"text":"First"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{"openNow":true},"reviews":[{"publishTime":"{{recent}}"}]},
              {"id":"next","displayName":{"text":"Second"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{"openNow":true},"reviews":[{"publishTime":"{{recent}}"}]},
              {"id":"old","displayName":{"text":"Old"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{"openNow":true},"reviews":[{"publishTime":"2020-01-01T00:00:00Z"}]},
              {"id":"closed","displayName":{"text":"Closed"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{"openNow":false},"reviews":[{"publishTime":"{{recent}}"}]},
              {"id":"unknown","displayName":{"text":"Unknown"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","reviews":[{"publishTime":"{{recent}}"}]}
            ]}
            """);
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/suggestions", new { latitude = 14.55, longitude = 121.02, radiusMeters = 3000, excludePlaceId = "previous" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, result.RootElement.GetProperty("count").GetInt32());
        Assert.Equal("next", result.RootElement.GetProperty("place").GetProperty("id").GetString());
        Assert.False(result.RootElement.GetProperty("place").TryGetProperty("reviews", out _));
        Assert.EndsWith("/places:searchNearby", handler.RequestUri);
        Assert.Contains("places.currentOpeningHours.openNow", handler.FieldMask);
        using var request = JsonDocument.Parse(handler.RequestBody!);
        var types = request.RootElement.GetProperty("includedPrimaryTypes");
        Assert.Equal(1, types.GetArrayLength());
        Assert.Equal("restaurant", types[0].GetString());
        Assert.False(request.RootElement.TryGetProperty("includedTypes", out _));
    }

    [Fact]
    public async Task ReturnsNotFoundWhenNoPlacesAreConfirmedOpen()
    {
        var recent = DateTimeOffset.UtcNow.AddDays(-1).ToString("O");
        var handler = new PlacesHandler(HttpStatusCode.OK, $$"""
            {"places":[
              {"id":"closed","displayName":{"text":"Closed"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{"openNow":false},"reviews":[{"publishTime":"{{recent}}"}]},
              {"id":"unknown","displayName":{"text":"Unknown"},"googleMapsUri":"https://maps.google.com","businessStatus":"OPERATIONAL","currentOpeningHours":{},"reviews":[{"publishTime":"{{recent}}"}]}
            ]}
            """);
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/suggestions", new { latitude = 35.68, longitude = 139.76, radiusMeters = 3000 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains("open now", result.RootElement.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("[\"fast_food_restaurant\"]", "[\"fast_food_restaurant\"]")]
    [InlineData("[\"buffet_restaurant\",\"fine_dining_restaurant\",\"buffet_restaurant\"]", "[\"buffet_restaurant\",\"fine_dining_restaurant\"]")]
    [InlineData("[]", "[\"restaurant\"]")]
    [InlineData("null", "[\"restaurant\"]")]
    public async Task SuggestionCategoriesAreForwardedOrDefaultToRestaurants(string categories, string expected)
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();
        using var content = new StringContent(
            $$"""{"latitude":14.55,"longitude":121.02,"radiusMeters":3000,"categories":{{categories}}}""",
            Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/suggestions", content);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var request = JsonDocument.Parse(handler.RequestBody!);
        using var expectedTypes = JsonDocument.Parse(expected);
        Assert.Equal(expectedTypes.RootElement.EnumerateArray().Select(value => value.GetString()),
            request.RootElement.GetProperty("includedPrimaryTypes").EnumerateArray().Select(value => value.GetString()));
    }

    [Theory]
    [InlineData("[\"hotel\"]")]
    [InlineData("[\"fast_food_restaurant\",null]")]
    [InlineData("[\"\"]")]
    public async Task InvalidCategoriesAreRejectedBeforeCallingGoogle(string categories)
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();
        using var content = new StringContent(
            $$"""{"latitude":14.55,"longitude":121.02,"radiusMeters":3000,"categories":{{categories}}}""",
            Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/suggestions", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(handler.RequestUri);
    }

    [Fact]
    public async Task SuggestionValidationAndNoEligibleResultsKeepExistingResponses()
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "{}");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();

        var invalid = await client.PostAsJsonAsync("/api/suggestions", new { latitude = 91, longitude = 0, radiusMeters = 3000 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var invalidBody = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Contains("valid coordinates", invalidBody.RootElement.GetProperty("error").GetString());
        Assert.Null(handler.RequestUri);

        var empty = await client.PostAsJsonAsync("/api/suggestions", new { latitude = 0, longitude = 0, radiusMeters = 3000 });
        Assert.Equal(HttpStatusCode.NotFound, empty.StatusCode);
        using var emptyBody = JsonDocument.Parse(await empty.Content.ReadAsStringAsync());
        Assert.Contains("recent review", emptyBody.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task MissingKeyAndInvalidGoogleResponseAreReported()
    {
        var handler = new PlacesHandler(HttpStatusCode.OK, "not json");
        using var factory = new ApiFactory(handler);
        using var client = factory.CreateClient();
        var invalid = await client.PostAsJsonAsync("/api/locations", new { query = "somewhere" });
        Assert.Equal(HttpStatusCode.BadGateway, invalid.StatusCode);
        using var invalidBody = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Contains("unexpected response", invalidBody.RootElement.GetProperty("detail").GetString());

        using var missingKeyFactory = new ApiFactory(handler, null);
        using var missingKeyClient = missingKeyFactory.CreateClient();
        var missingKey = await missingKeyClient.PostAsJsonAsync("/api/locations", new { query = "somewhere" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, missingKey.StatusCode);
        using var missingBody = JsonDocument.Parse(await missingKey.Content.ReadAsStringAsync());
        Assert.Contains("not configured", missingBody.RootElement.GetProperty("detail").GetString());
    }

    private sealed class ApiFactory(PlacesHandler handler, string? apiKey = "test-key", string? webRoot = null,
        bool simulateProxy = false, bool trustProxy = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            if (webRoot is not null) builder.UseWebRoot(webRoot);
            if (trustProxy) builder.UseSetting("ForwardedHeaders:KnownProxies:0", "198.51.100.10");
            builder.ConfigureServices(services =>
            {
                if (simulateProxy) services.AddSingleton<IStartupFilter, SimulatedConnectionFilter>();
                services.RemoveAll<GooglePlacesKey>();
                services.AddSingleton(new GooglePlacesKey(apiKey));
                services.RemoveAll<IHttpClientFactory>();
                services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(handler));
            });
        }
    }

    private sealed class SimulatedConnectionFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.10");
                await nextMiddleware();
            });
            next(app);
        };
    }

    private sealed class FakeClientFactory(PlacesHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class PlacesHandler(HttpStatusCode statusCode, string body) : HttpMessageHandler
    {
        public HttpStatusCode StatusCode { get; set; } = statusCode;
        public string? RequestUri { get; private set; }
        public string? FieldMask { get; private set; }
        public string? RequestBody { get; private set; }
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            RequestUri = request.RequestUri?.AbsoluteUri;
            FieldMask = request.Headers.GetValues("X-Goog-FieldMask").Single();
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(StatusCode) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
