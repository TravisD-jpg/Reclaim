using FuzzySharp;

namespace Reclaim.Api.Matching;

// The fields Smart Search compares. A lost report and a found item both reduce to this shape.
public record MatchInput(string Name, string? Description, int? CategoryId, int? LocationId, DateOnly? Date);

public record MatchScore(decimal Total, double Text, double Category, double Location, double Date);

// Scores how likely a found item is the one a lost report describes, from 0 to 100.
public static class MatchScorer
{
    public const double TextWeight = 60;
    public const double CategoryWeight = 15;
    public const double LocationWeight = 15;
    public const double DateWeight = 10;

    // Days from "lost" to "found" that still earn full date points, and the gap where they reach zero.
    public const int FullDateDays = 2;
    public const int MaxDateDays = 14;

    // A candidate needs at least this much text similarity (0–1), so a same-building,
    // same-category item can't make the list on location and date alone.
    public const double MinTextSimilarity = 0.4;

    // Common words that say nothing about the item itself.
    private static readonly HashSet<string> StopWords =
    [
        "a", "an", "and", "are", "at", "by", "for", "from", "has", "have", "i", "in", "inside", "is", "it",
        "its", "left", "lost", "me", "my", "of", "on", "one", "ones", "or", "some", "that", "the", "them",
        "there", "think", "to", "was", "with",
    ];

    public static MatchScore Score(MatchInput report, MatchInput item)
    {
        var text = TextSimilarity(report, item) * TextWeight;
        var category = SameOrUnknown(report.CategoryId, item.CategoryId) * CategoryWeight;
        var location = SameOrUnknown(report.LocationId, item.LocationId) * LocationWeight;
        var date = DateCloseness(report.Date, item.Date) * DateWeight;
        var total = Math.Round((decimal)(text + category + location + date), 2);
        return new MatchScore(total, text, category, location, date);
    }

    // The best-scoring items for a report, highest first, skipping weak text matches and any below minScore.
    public static List<(int ItemId, MatchScore Score)> Rank(
        MatchInput report, IEnumerable<(int ItemId, MatchInput Item)> items, int count, decimal minScore) =>
        items.Select(candidate => (candidate.ItemId, Score: Score(report, candidate.Item)))
            .Where(match => match.Score.Text >= MinTextSimilarity * TextWeight && match.Score.Total >= minScore)
            .OrderByDescending(match => match.Score.Total)
            .ThenBy(match => match.ItemId)
            .Take(count)
            .ToList();

    // 0–1. The best of a name-to-name and a full-text comparison, so a short report name
    // can match on its own and a detailed description can make up for a vague name.
    public static double TextSimilarity(MatchInput report, MatchInput item)
    {
        var reportName = Normalize(report.Name);
        var itemName = Normalize(item.Name);
        var reportText = Normalize($"{report.Name} {report.Description}");
        var itemText = Normalize($"{item.Name} {item.Description}");
        if (reportText.Length == 0 || itemText.Length == 0)
        {
            return 0;
        }

        var nameScore = Fuzz.TokenSortRatio(reportName, itemName);
        var fullScore = Fuzz.TokenSetRatio(reportText, itemText);
        var overlapScore = Fuzz.TokenSortRatio(reportText, itemText);
        return Math.Max(nameScore, (fullScore + overlapScore) / 2.0) / 100.0;
    }

    // 1 for a match, 0 for a mismatch, and half credit when the report left the field blank.
    public static double SameOrUnknown(int? reportValue, int? itemValue) =>
        reportValue == null || itemValue == null ? 0.5
        : reportValue == itemValue ? 1
        : 0;

    // 1 when the item was found within a couple of days of the loss, falling to 0 by two weeks.
    // An item found more than a day before the owner lost it can't be theirs.
    public static double DateCloseness(DateOnly? lost, DateOnly? found)
    {
        if (lost == null || found == null)
        {
            return 0.5;
        }
        var days = found.Value.DayNumber - lost.Value.DayNumber;
        if (days < -1 || days > MaxDateDays)
        {
            return 0;
        }
        if (days <= FullDateDays)
        {
            return 1;
        }
        return (double)(MaxDateDays - days) / (MaxDateDays - FullDateDays);
    }

    // Lowercase words with punctuation and stop words removed, e.g. "My Navy JanSport!" -> "navy jansport".
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }
        var words = text.ToLowerInvariant()
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new string(word.Where(char.IsLetterOrDigit).ToArray()))
            .Where(word => word.Length > 0 && !StopWords.Contains(word));
        return string.Join(' ', words);
    }

    private static readonly char[] Separators = [' ', ',', '.', '!', '?', ';', ':', '/', '-', '(', ')', '"', '\n', '\r', '\t'];
}
