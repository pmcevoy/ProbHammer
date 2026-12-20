using System.Net;
using System.Text;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Catalogue.Rules;
using ProbHammer.Web.Pages;

namespace ProbHammer.Web.Rendering;

/// <summary>
/// Builds one rule sheet trigger/panel pair for an ability, a weapon-keyword chip, a highlighted
/// value or a nested [BRACKET] reference. A trigger names its panel in <c>data-sheet-target</c>; the
/// panel is a hidden <c>.rule-popover</c> whose content live-play.js moves into the one rule sheet
/// while it is shown. Ids are scoped by <paramref name="idScopePrefix"/> ("u3" for unit block 3,
/// "hdr" for the Army Sheet). <paramref name="applySection"/>, given an ability and its panel id,
/// returns that ability's Apply section HTML; only a unit block supplies one.
/// </summary>
public sealed class RulePopoverRenderer(
    RuleGlossary glossary,
    string idScopePrefix,
    Func<Ability, string, string>? applySection = null)
{
    private int _counter;

    private string NextPopoverId() => $"{idScopePrefix}-{_counter++}";

    /// <summary>Builds one trigger/panel pair: <c>Trigger</c> is already-safe inline HTML;
    /// <c>Trailer</c> is the panel plus every panel a nested [BRACKET] reference in the rule text
    /// produced, emitted as siblings so none is nested inside the trigger's emphasis wrapping.
    /// <paramref name="triggerHtml"/> is the panel's title and, unless <paramref name="triggerContentHtml"/>
    /// is given, the trigger's content. <paramref name="shownRuleNames"/> is every RuleDefinition.Name
    /// earlier in this panel's back stack: a reference to one of them is plain text, since real rules
    /// reference themselves ("Sustained Hits", "Anti", "Cleave"). <paramref name="depth"/> is how many
    /// references deep the panel is, rendered as <c>data-depth</c>. <paramref name="ability"/> is the
    /// ability whose text this is, if any, for its Apply section. <paramref name="sourceLabel"/>, if
    /// given, names where the rule comes from, shown above its text.</summary>
    public (string Trigger, string Trailer) BuildRulePopover(
        string triggerHtml, string triggerClass, string ruleText, IReadOnlySet<string> shownRuleNames, int depth = 0,
        Ability? ability = null, string? triggerContentHtml = null, string? sourceLabel = null)
    {
        var popoverId = NextPopoverId();
        var (bodyInline, bodyPopovers) =
            RuleTextEmphasisRenderer.Render(ruleText, raw => RenderNestedReference(raw, shownRuleNames, depth));
        var source = sourceLabel is null ? "" : $"<div class=\"rule-source\">{Encode(sourceLabel)}</div>";
        var panel =
            $"<div id=\"p-{popoverId}\" class=\"rule-popover\" hidden data-depth=\"{depth}\"><div class=\"rule-popover-title\">{triggerHtml}</div>{source}<div class=\"rule-popover-text\">{bodyInline}</div>{ApplySection(ability, popoverId)}</div>";
        return (Trigger(popoverId, triggerClass, triggerContentHtml ?? triggerHtml), panel + bodyPopovers);
    }

    private static string Trigger(string popoverId, string triggerClass, string contentHtml) =>
        $"<button type=\"button\" id=\"t-{popoverId}\" class=\"{triggerClass}\" data-sheet-target=\"p-{popoverId}\">{contentHtml}</button>";

    /// <summary>Builds a highlighted value's trigger and its provenance panel: a title, the original
    /// value, one row per line (an ability line is a nested ability popover at depth 1, its panel
    /// emitted after the provenance panel) and the result. The original and result values carry
    /// <c>data-prov-original</c>/<c>data-prov-total</c> so live-play.js can update them.</summary>
    public (string Trigger, string Trailer) BuildProvenancePopover(
        string triggerHtml, string triggerClass, ValueProvenance provenance)
    {
        var popoverId = NextPopoverId();
        var nestedPanels = new StringBuilder();
        var body = new StringBuilder("<table class=\"provenance-table\">");
        body.Append($"<tr class=\"provenance-original\"><th>{Encode(provenance.OriginalLabel)}</th>" +
                    $"<td><span data-prov-original>{Encode(provenance.OriginalText)}</span></td></tr>");

        foreach (var line in provenance.Lines)
        {
            var labelHtml = Encode(line.Label);
            if (line.Source is { } source && !string.IsNullOrWhiteSpace(source.Text))
            {
                var (abilityTrigger, abilityTrailer) =
                    BuildRulePopover(labelHtml, "ability-name-line", source.Text, new HashSet<string>(), depth: 1,
                        ability: source);
                labelHtml = abilityTrigger;
                nestedPanels.Append(abilityTrailer);
            }

            var rowClass = line.InResult ? "provenance-line" : "provenance-line provenance-not-applied";
            body.Append($"<tr class=\"{rowClass}\"><td>{labelHtml}</td><td>{Encode(line.ChangeText)}</td></tr>");
            foreach (var note in line.Notes)
                body.Append($"<tr class=\"provenance-note\"><td colspan=\"2\">{Encode(note)}</td></tr>");
        }

        if (provenance.ResultLabel is { } resultLabel)
            body.Append($"<tr class=\"provenance-result\"><th>{Encode(resultLabel)}</th>" +
                        $"<td><span data-prov-total>{Encode(provenance.ResultText ?? "")}</span></td></tr>");
        body.Append("</table>");

        var panel =
            $"<div id=\"p-{popoverId}\" class=\"rule-popover provenance-popover\" hidden data-depth=\"0\"><div class=\"rule-popover-title\">{Encode(provenance.Title)}</div><div class=\"provenance-body\">{body}</div></div>";
        return (Trigger(popoverId, triggerClass, triggerHtml), panel + nestedPanels);
    }

    /// <summary>Builds a granted or not-added keyword chip and its panel: each granting ability (a
    /// nested ability panel at depth 1) with its note, above the keyword's rule text when
    /// <paramref name="rule"/> resolved. A trigger even with no rule, so the source stays reachable.
    /// The rule is in the stack beneath each source, so a source's reference to it is plain text.</summary>
    public (string Trigger, string Trailer) BuildKeywordChipPopover(KeywordChip chip, string triggerClass,
        RuleDefinition? rule)
    {
        var popoverId = NextPopoverId();
        var nestedPanels = new StringBuilder();
        IReadOnlySet<string> sourceShownRuleNames = rule is null ? new HashSet<string>() : new HashSet<string> { rule.Name };
        var rowClass = chip.Kind == ChipKind.NotAdded ? "provenance-line provenance-not-applied" : "provenance-line";
        var body = new StringBuilder("<table class=\"provenance-table\">");
        foreach (var (source, note) in chip.Sources)
        {
            var labelHtml = Encode(source.Origin == AbilityOrigin.Enhancement ? $"✦ {source.Name}" : source.Name);
            if (!string.IsNullOrWhiteSpace(source.Text))
            {
                var (abilityTrigger, abilityTrailer) =
                    BuildRulePopover(labelHtml, "ability-name-line", source.Text, sourceShownRuleNames, depth: 1,
                        ability: source);
                labelHtml = abilityTrigger;
                nestedPanels.Append(abilityTrailer);
            }

            body.Append($"<tr class=\"{rowClass}\"><td colspan=\"2\">{labelHtml}</td></tr>");
            if (note.Length > 0)
                body.Append($"<tr class=\"provenance-note\"><td colspan=\"2\">{Encode(note)}</td></tr>");
        }
        body.Append("</table>");

        var ruleHtml = "";
        if (rule is not null)
        {
            var (bodyInline, bodyPopovers) = RuleTextEmphasisRenderer.Render(rule.Text,
                raw => RenderNestedReference(raw, new HashSet<string> { rule.Name }, 0));
            ruleHtml = $"<div class=\"rule-popover-text\">{bodyInline}</div>";
            nestedPanels.Append(bodyPopovers);
        }

        var textHtml = Encode(chip.Text);
        var panel =
            $"<div id=\"p-{popoverId}\" class=\"rule-popover provenance-popover\" hidden data-depth=\"0\"><div class=\"rule-popover-title\">{textHtml}</div><div class=\"provenance-body\">{body}</div>{ruleHtml}</div>";
        return (Trigger(popoverId, triggerClass, textHtml), panel + nestedPanels);
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private string ApplySection(Ability? ability, string popoverId) =>
        ability is null || applySection is null ? "" : applySection(ability, popoverId);

    // Resolves one [BRACKET] token against the glossary; an unresolved token, or one resolving to a
    // rule already in shownRuleNames, degrades to plain emphasis-rendered text with no trigger.
    private (string Inline, string Popovers) RenderNestedReference(string rawInner, IReadOnlySet<string> shownRuleNames,
        int depth)
    {
        var normalized = RuleTextTokenizer.Normalize(rawInner);
        var rule = glossary.TryResolve(normalized);
        var (labelInline, labelPopovers) =
            RuleTextEmphasisRenderer.Render(rawInner, raw => RenderNestedReference(raw, shownRuleNames, depth));
        if (rule == null || shownRuleNames.Contains(rule.Name))
            return (labelInline, labelPopovers);

        var nextShownRuleNames = new HashSet<string>(shownRuleNames) { rule.Name };
        var (trigger, trailer) =
            BuildRulePopover(labelInline, "rule-reference", rule.Text, nextShownRuleNames, depth + 1);
        return (trigger, labelPopovers + trailer);
    }
}