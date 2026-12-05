using Reclaim.Api.Matching;

namespace Reclaim.Tests;

public class MatchScorerTests
{
    private const int Electronics = 2;
    private const int Bags = 4;
    private const int WhitbyHall = 10;
    private const int LeighHall = 20;

    private static readonly DateOnly March10 = new(2026, 3, 10);

    private static readonly MatchInput NavyJanSport = new(
        "Navy JanSport backpack", "Navy JanSport SuperBreak backpack holding a laptop charger and two spiral notebooks.",
        Bags, WhitbyHall, March10);

    [Fact]
    public void OwnerDescriptionOfTheRightItemScoresHigh()
    {
        var report = new MatchInput("Dark blue JanSport", "Dark blue JanSport book bag with my laptop charger and notebooks in it.",
            Bags, WhitbyHall, March10.AddDays(-1));

        Assert.True(MatchScorer.Score(report, NavyJanSport).Total >= 80);
    }

    [Fact]
    public void UnrelatedItemScoresLowEvenInTheSamePlaceAndTime()
    {
        var report = new MatchInput("Gold watch", "Gold Michael Kors watch with a metal band.", Bags, WhitbyHall, March10);

        var score = MatchScorer.Score(report, NavyJanSport);

        Assert.True(score.Text < MatchScorer.MinTextSimilarity * MatchScorer.TextWeight);
        Assert.Empty(MatchScorer.Rank(report, [(1, NavyJanSport)], 5, MatchService.MinScore));
    }

    [Fact]
    public void RankPutsTheRightItemFirst()
    {
        var report = new MatchInput("Blue JanSport", "Navy JanSport with notebooks.", Bags, WhitbyHall, March10);
        var earbuds = new MatchInput("White AirPods (3rd gen)", "Apple AirPods in a plain white case.", Electronics, WhitbyHall, March10);
        var otherBag = new MatchInput("Red Nike gym bag", "Red Nike duffel with basketball shoes.", Bags, LeighHall, March10);

        var ranked = MatchScorer.Rank(report, [(1, earbuds), (2, otherBag), (3, NavyJanSport)], 5, 0);

        Assert.Equal(3, ranked[0].ItemId);
    }

    [Fact]
    public void TextSimilarityIgnoresCasePunctuationAndStopWords()
    {
        var report = new MatchInput("MY navy JanSport backpack!!", null, null, null, null);

        Assert.Equal(1.0, MatchScorer.TextSimilarity(report, NavyJanSport));
    }

    [Fact]
    public void TextSimilarityIsZeroWhenThereIsNoText()
    {
        var report = new MatchInput("the", null, null, null, null);

        Assert.Equal(0, MatchScorer.TextSimilarity(report, NavyJanSport));
    }

    [Theory]
    [InlineData(Bags, Bags, 1.0)]
    [InlineData(Electronics, Bags, 0.0)]
    [InlineData(null, Bags, 0.5)]
    public void CategoryAndLocationEarnFullNoneOrHalfCredit(int? reported, int? found, double expected)
    {
        Assert.Equal(expected, MatchScorer.SameOrUnknown(reported, found));
    }

    [Theory]
    [InlineData(0, 1.0)]  // found the day it was lost
    [InlineData(2, 1.0)]  // within the full-credit window
    [InlineData(8, 0.5)]  // halfway between 2 and 14 days
    [InlineData(14, 0.0)] // two weeks later
    [InlineData(20, 0.0)]
    [InlineData(-1, 1.0)] // found the day before; owners often misremember by a day
    [InlineData(-3, 0.0)] // found well before it was lost, so it can't be theirs
    public void DateClosenessFallsOffWithTheGap(int daysUntilFound, double expected)
    {
        Assert.Equal(expected, MatchScorer.DateCloseness(March10, March10.AddDays(daysUntilFound)), 3);
    }

    [Fact]
    public void MissingDateEarnsHalfCredit()
    {
        Assert.Equal(0.5, MatchScorer.DateCloseness(null, March10));
    }

    [Fact]
    public void WeightsAddUpToOneHundred()
    {
        var perfect = MatchScorer.Score(NavyJanSport, NavyJanSport);

        Assert.Equal(100, MatchScorer.TextWeight + MatchScorer.CategoryWeight + MatchScorer.LocationWeight + MatchScorer.DateWeight);
        Assert.Equal(100m, perfect.Total);
    }

    [Fact]
    public void EachFactorAddsItsWeight()
    {
        var wrongEverything = NavyJanSport with { CategoryId = Electronics, LocationId = LeighHall, Date = March10.AddDays(-30) };

        var score = MatchScorer.Score(wrongEverything, NavyJanSport);

        Assert.Equal(MatchScorer.TextWeight, score.Text);
        Assert.Equal(0, score.Category);
        Assert.Equal(0, score.Location);
        Assert.Equal(0, score.Date);
        Assert.Equal((decimal)MatchScorer.TextWeight, score.Total);
    }
}
