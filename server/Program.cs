using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using UpToYou.Application;
using UpToYou.Infrastructure;
using UpToYou.Api;

var builder = WebApplication.CreateBuilder(args);
var key = await GooglePlacesKeyLoader.LoadAsync(
    builder.Configuration["GooglePlaces:ApiKey"],
    builder.Configuration["KeyVault:VaultUrl"],
    builder.Configuration["KeyVault:SecretName"],
    builder.Configuration["KeyVault:AzureCliConfigDirectory"]);

builder.Services.AddSingleton(key);
builder.Services.AddHttpClient();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<SuggestionRateLimiter>();
builder.Services.AddScoped<SuggestionRateLimitFilter>();
builder.Services.AddScoped<IPlacesGateway, GooglePlacesGateway>();
builder.Services.AddScoped<PlaceSearchService>();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PlacesExceptionHandler>();

var app = builder.Build();
var forwardOptions = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor };
forwardOptions.KnownProxies.Clear();
forwardOptions.KnownIPNetworks.Clear();
foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    forwardOptions.KnownProxies.Add(IPAddress.Parse(proxy));
foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    forwardOptions.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
if (forwardOptions.KnownProxies.Count > 0 || forwardOptions.KnownIPNetworks.Count > 0)
    app.UseForwardedHeaders(forwardOptions);
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.Run();

public partial class Program;
