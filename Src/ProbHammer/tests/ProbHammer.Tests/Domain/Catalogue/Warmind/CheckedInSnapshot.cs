using System.Runtime.CompilerServices;
using ProbHammer.Core.Domain.Catalogue.Warmind;

namespace ProbHammer.Tests.Domain.Catalogue.Warmind;

/// <summary>The Warmind snapshot the app ships, shared across tests so each faction file is parsed once.</summary>
public static class CheckedInSnapshot
{
    public static string Root { get; } = RootPath();

    public static WarmindCatalogue Catalogue { get; } = new(Root);

    private static string RootPath([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "..", "..", "src",
            "ProbHammer.Web", "Warmind"));
}
