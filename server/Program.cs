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
builder.Services.AddScoped<IPlacesGateway, GooglePlacesGateway>();
builder.Services.AddScoped<PlaceSearchService>();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PlacesExceptionHandler>();

var app = builder.Build();
app.UseExceptionHandler();
app.MapControllers();
app.Run();

public partial class Program;
