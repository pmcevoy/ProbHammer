using System.Runtime.CompilerServices;

namespace ProbHammer.Tools.AbilityPipeline.Extractor;

/// <summary>Stage 1 of the ability-classification pipeline. Walks the Warmind catalogue snapshot once
/// (via <see cref="CorpusWalker"/>) and writes <c>ability-corpus.json</c>: one deduplicated, hash-keyed
/// record per distinct rule/ability/Enhancement/Detachment-rule text. An offline tool only.</summary>
public static class Program
{
    /// <summary>The snapshot the app ships; overridable via the first command-line argument.</summary>
    private static string DefaultSnapshotPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "src", "ProbHammer.Web", "Warmind");

    private static string DefaultOutputPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "data", "ability-corpus.json");

    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var snapshotPath = args.Length > 0 ? args[0] : DefaultSnapshotPath();
        var outputPath = args.Length > 1 ? args[1] : DefaultOutputPath();

        if (!Directory.Exists(snapshotPath))
        {
            Console.WriteLine($"Warmind snapshot not found at '{snapshotPath}'.");
            return 1;
        }

        var previous = AbilityCorpusFile.Load(outputPath);
        var vocabulary = new CorpusVocabulary();
        var occurrences = CorpusWalker.Walk(snapshotPath, Console.Out, vocabulary).ToList();
        var aggregation = AbilityCorpusAggregator.Aggregate(occurrences, DateOnly.FromDateTime(DateTime.UtcNow));
        var merged = AbilityCorpusFile.Merge(previous, aggregation.FreshRecords);
        AbilityCorpusFile.Save(outputPath, merged);
        var vocabularyPath = Path.Combine(Path.GetDirectoryName(outputPath)!, "vocabulary.json");
        vocabulary.Save(vocabularyPath);
        Console.WriteLine($"Wrote corpus vocabulary to '{vocabularyPath}'.");

        PrintSummary(snapshotPath, outputPath, previous, aggregation, merged);
        return 0;
    }

    private static void PrintSummary(string snapshotPath, string outputPath,
        IReadOnlyDictionary<string, AbilityCorpusRecord> previous, AggregationResult aggregation,
        IReadOnlyList<AbilityCorpusRecord> merged)
    {
        var stale = merged.Count - aggregation.FreshRecords.Count;
        var newCount = aggregation.FreshRecords.Keys.Count(h => !previous.ContainsKey(h));

        Console.WriteLine();
        Console.WriteLine($"Scanned '{snapshotPath}'.");
        Console.WriteLine(
            $"{aggregation.TotalRawOccurrences} raw Name+Text occurrences -> {aggregation.FreshRecords.Count} " +
            $"distinct texts this run ({(double)aggregation.TotalRawOccurrences / Math.Max(1, aggregation.FreshRecords.Count):F2}x repetition).");
        Console.WriteLine($"{newCount} newly seen, {aggregation.FreshRecords.Count - newCount} previously known, " +
                          $"{stale} present in the previous file but absent this run (kept, not dropped).");

        Console.WriteLine();
        Console.WriteLine("=== Distinct records per source kind (this run) ===");
        foreach (var group in aggregation.FreshRecords.Values
                     .GroupBy(r => r.SourceKind)
                     .OrderByDescending(g => g.Count()))
            Console.WriteLine($"    {group.Key}: {group.Count()}");

        // Ranked by distinct names sharing one text: raw counts mostly reflect datasheets repeating one text.
        const int topN = 10;
        Console.WriteLine();
        Console.WriteLine($"=== Top {topN} texts by distinct ability-name count (one text, many names) ===");
        foreach (var record in aggregation.FreshRecords.Values
                     .OrderByDescending(r => r.Names.Count)
                     .Take(topN))
        {
            const int maxNamesShown = 6;
            var namesLabel = record.Names.Count <= maxNamesShown
                ? string.Join(", ", record.Names)
                : $"{string.Join(", ", record.Names.Take(maxNamesShown))}, +{record.Names.Count - maxNamesShown} more";
            Console.WriteLine($"    {record.Names.Count} names ({record.SourceKind})  [{namesLabel}]");
            Console.WriteLine($"        :: \"{Truncate(record.Text)}\"");
        }

        Console.WriteLine();
        Console.WriteLine($"Wrote {merged.Count} records to '{outputPath}'.");
    }

    private static string Truncate(string text)
    {
        const int maxLength = 120;
        var singleLine = text.ReplaceLineEndings(" ");
        return singleLine.Length > maxLength ? singleLine[..maxLength] + "..." : singleLine;
    }
}