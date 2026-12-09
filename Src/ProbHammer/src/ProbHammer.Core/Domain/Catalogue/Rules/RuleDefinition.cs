namespace ProbHammer.Core.Domain.Catalogue.Rules;

/// <summary>A named rule's text, shown as-is in a popover.</summary>
public sealed record RuleDefinition(string Name, IReadOnlyList<string> Aliases, string Text);
