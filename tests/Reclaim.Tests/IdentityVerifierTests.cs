using Reclaim.Api.Verification;

namespace Reclaim.Tests;

// The details and public text below are real seeded items (05_ItemSecretDetails.sql).
public class IdentityVerifierTests
{
    private const string DuffelText = "Black canvas duffel Black canvas duffel bag with a luggage tag.";
    private const string GlassesText = "Black prescription glasses Black rectangular prescription glasses in a soft case.";

    [Theory]
    [InlineData("Broken zipper", "Black wheeled backpack with a telescoping handle.", "the zipper is broken")]
    [InlineData("Initials \"JM\" on tag", DuffelText, "my initials JM are on the tag")]
    [InlineData("Pink haircomb inside", "White and black Nike backpack with a cosmetics pouch inside.", "there's a pink comb in it")]
    [InlineData("Covered in Imagine Dragons stickers", "Metal water bottle covered in stickers, lid has a carry loop.", "imagine dragons stickers")]
    [InlineData("Cracked left arm", GlassesText, "the left arm has a crack")]
    [InlineData("Expires 05/2027", "Capital One Visa credit card.", "it expires in 2027")]
    public void OwnerAnswersPass(string detail, string publicText, string answer)
    {
        Assert.True(IdentityVerifier.Check([detail], publicText, answer));
    }

    [Theory]
    [InlineData("Initials \"JM\" on tag", DuffelText, "there's a luggage tag on it")] // only repeats the public description
    [InlineData("Cracked left arm", GlassesText, "black glasses in a case")]
    [InlineData("Broken zipper", "Black wheeled backpack with a telescoping handle.", "it has a red keychain")]
    [InlineData("Covered in Imagine Dragons stickers", "Metal water bottle covered in stickers, lid has a carry loop.", "covered in stickers")]
    public void WrongOrPublicAnswersFail(string detail, string publicText, string answer)
    {
        Assert.False(IdentityVerifier.Check([detail], publicText, answer));
    }

    [Fact]
    public void EmptyAnswerFails()
    {
        Assert.False(IdentityVerifier.Check(["Broken zipper"], "Black backpack", "   "));
    }

    [Fact]
    public void ItemWithNoDetailsCannotBeVerified()
    {
        Assert.False(IdentityVerifier.Check([], "Black backpack", "broken zipper"));
    }

    [Fact]
    public void AtLeastHalfTheDetailsMustBeIdentified()
    {
        string[] details = ["Broken zipper", "Nike keychain", "Calculus notebook inside"];

        Assert.False(IdentityVerifier.Check(details, "Black backpack", "the zipper is broken"));
        Assert.True(IdentityVerifier.Check(details, "Black backpack", "the zipper is broken and there's a Nike keychain"));
    }

    [Fact]
    public void NotLockedBeforeTheThirdFailure()
    {
        var now = new DateTime(2026, 3, 10, 12, 0, 0);

        Assert.Null(IdentityVerifier.LockedUntil([now.AddMinutes(-10), now.AddMinutes(-5)], now));
    }

    [Fact]
    public void LockedForADayAfterThreeFailures()
    {
        var now = new DateTime(2026, 3, 10, 12, 0, 0);
        DateTime[] failures = [now.AddHours(-3), now.AddHours(-2), now.AddHours(-1)];

        Assert.Equal(now.AddHours(-3) + IdentityVerifier.LockoutWindow, IdentityVerifier.LockedUntil(failures, now));
    }

    [Fact]
    public void OldFailuresStopCounting()
    {
        var now = new DateTime(2026, 3, 10, 12, 0, 0);
        DateTime[] failures = [now.AddDays(-3), now.AddDays(-2), now.AddHours(-1)];

        Assert.Null(IdentityVerifier.LockedUntil(failures, now));
    }
}
