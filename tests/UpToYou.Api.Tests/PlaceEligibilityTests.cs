using UpToYou.Domain;

namespace UpToYou.Api.Tests;

public class PlaceEligibilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AcceptsReviewAtTwoYearBoundary()
    {
        Assert.True(CreatePlace(new Review(Now.AddYears(-2))).IsEligible(Now));
    }

    [Fact]
    public void AcceptsRecentReviewEvenWhenOtherReviewsAreOld()
    {
        Assert.True(CreatePlace(new Review(Now.AddYears(-3)), new Review(Now.AddDays(-1))).IsEligible(Now));
    }

    [Fact]
    public void RejectsOldMissingAndFutureReviewDates()
    {
        Assert.False(CreatePlace(new Review(Now.AddYears(-2).AddTicks(-1))).IsEligible(Now));
        Assert.False(CreatePlace(new Review(null)).IsEligible(Now));
        Assert.False(CreatePlace(new Review(Now.AddTicks(1))).IsEligible(Now));
        Assert.False(CreatePlace().IsEligible(Now));
        Assert.False((CreatePlace() with { Reviews = null }).IsEligible(Now));
    }

    [Fact]
    public void StillRejectsClosedAndIncompletePlaces()
    {
        var place = CreatePlace(new Review(Now.AddDays(-1)));
        Assert.False((place with { BusinessStatus = "CLOSED_PERMANENTLY" }).IsEligible(Now));
        Assert.False((place with { Id = null }).IsEligible(Now));
        Assert.False((place with { DisplayName = null }).IsEligible(Now));
        Assert.False((place with { GoogleMapsUri = null }).IsEligible(Now));
    }

    [Fact]
    public void RequiresKnownOpenStatus()
    {
        var place = CreatePlace(new Review(Now.AddDays(-1)));
        Assert.True(place.IsEligible(Now));
        Assert.False((place with { CurrentOpeningHours = new OpeningHours(false) }).IsEligible(Now));
        Assert.False((place with { CurrentOpeningHours = new OpeningHours(null) }).IsEligible(Now));
        Assert.False((place with { CurrentOpeningHours = null }).IsEligible(Now));
    }

    private static Place CreatePlace(params Review[] reviews) =>
        new("place-id", new LocalizedText("Restaurant"), null, "https://maps.google.com",
            "OPERATIONAL", null, null, null, null, reviews, new OpeningHours(true));
}
