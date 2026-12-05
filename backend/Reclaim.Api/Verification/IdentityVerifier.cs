using FuzzySharp;
using Reclaim.Api.Matching;

namespace Reclaim.Api.Verification;

// Checks a claimant's answer against an item's hidden details, and decides when a claimant is locked out.
public static class IdentityVerifier
{
    public const int MaxAnswerLength = 300;
    public const int MaxFailedAttempts = 3;
    public static readonly TimeSpan LockoutWindow = TimeSpan.FromHours(24);

    // Share of a detail's key words the answer must mention for that detail to count.
    public const double KeyWordShare = 0.5;

    // Passes when the answer identifies at least half of the item's details (rounded up).
    // Words the public name or description already gives away don't count toward a detail.
    public static bool Check(IReadOnlyList<string> details, string publicText, string answer)
    {
        if (details.Count == 0)
        {
            return false;
        }
        var identified = details.Count(detail => Identifies(detail, publicText, answer));
        return identified >= (details.Count + 1) / 2;
    }

    public static bool Identifies(string detail, string publicText, string answer)
    {
        var answerWords = Words(answer);
        if (answerWords.Count == 0)
        {
            return false;
        }
        var detailWords = Words(detail);
        var publicWords = Words(publicText).ToHashSet();
        var keyWords = detailWords.Where(word => !publicWords.Contains(word)).ToList();
        if (keyWords.Count == 0)
        {
            keyWords = detailWords;
        }
        var found = keyWords.Count(key => answerWords.Any(word => SameWord(key, word)));
        return keyWords.Count > 0 && (double)found / keyWords.Count >= KeyWordShare;
    }

    // Locked out after MaxFailedAttempts failures inside the window; returns when the lock lifts.
    public static DateTime? LockedUntil(IEnumerable<DateTime> failedAttemptTimes, DateTime now)
    {
        var recent = failedAttemptTimes.Where(time => time > now - LockoutWindow).OrderBy(time => time).ToList();
        if (recent.Count < MaxFailedAttempts)
        {
            return null;
        }
        return recent[^MaxFailedAttempts] + LockoutWindow;
    }

    // Typos, plurals and compound words still count: "zipper"/"ziper", "sticker"/"stickers", "comb"/"haircomb".
    private static bool SameWord(string key, string word) =>
        key == word
        || Fuzz.Ratio(key, word) >= 80
        || (Math.Min(key.Length, word.Length) >= 4 && (key.Contains(word) || word.Contains(key)));

    private static List<string> Words(string? text) =>
        MatchScorer.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Singular).ToList();

    private static string Singular(string word) =>
        word.Length > 3 && word.EndsWith('s') && !word.EndsWith("ss") ? word[..^1] : word;
}
