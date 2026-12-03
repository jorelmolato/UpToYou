namespace UpToYou.Domain;

public record Place(string? Id, LocalizedText? DisplayName, string? FormattedAddress, string? GoogleMapsUri,
    string? BusinessStatus, LocalizedText? PrimaryTypeDisplayName, double? Rating, int? UserRatingCount,
    PlaceAttribution[]? Attributions, Review[]? Reviews,     OpeningHours? CurrentOpeningHours,
        bool? DineIn = null, bool? Takeout = null, bool? Delivery = null)
{
        public bool SupportsAll(IReadOnlyList<string> serviceOptions) => serviceOptions.All(option => option switch
        {
            "dine_in" => DineIn == true,
            "takeout" => Takeout == true,
            "delivery" => Delivery == true,
            _ => false
        });
    public bool IsEligible(DateTimeOffset now) =>
        BusinessStatus == "OPERATIONAL" && !string.IsNullOrWhiteSpace(Id)
        && !string.IsNullOrWhiteSpace(DisplayName?.Text) && !string.IsNullOrWhiteSpace(GoogleMapsUri)
        && CurrentOpeningHours?.OpenNow == true
        && Reviews?.Any(review => review.PublishTime >= now.AddYears(-2) && review.PublishTime <= now) == true;
}

public record OpeningHours(bool? OpenNow);
public record Review(DateTimeOffset? PublishTime);
public record LocalizedText(string? Text);
public record PlaceAttribution(string? Provider, string? ProviderUri);
public record Coordinates(double? Latitude, double? Longitude);
public record LocationResult(string? Id, LocalizedText? DisplayName, string? FormattedAddress,
    Coordinates? Location, PlaceAttribution[]? Attributions);
