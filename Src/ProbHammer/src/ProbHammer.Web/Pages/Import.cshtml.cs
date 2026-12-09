using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ProbHammer.Core.Domain.Catalogue;
using ProbHammer.Core.Domain.Import;
using ProbHammer.Core.Domain.Import.Warmind;
using ProbHammer.Web.Services;

namespace ProbHammer.Web.Pages;

/// <summary>
/// Takes a Warmind share link or share code. A link is resolved to its code first; the roster is then
/// built once to validate it, and only a successful build is saved, so a failed import leaves the
/// session's current list in place.
/// </summary>
// Validated in OnPostAsync instead, so a stale form re-renders with its text rather than a blank 400.
[IgnoreAntiforgeryToken]
public class ImportModel(
    IWarmindListLinkClient linkClient,
    IArmyRosterProvider rosterProvider,
    ISessionArmyListStore sessionStore,
    IPhaseTurnStore phaseTurnStore,
    IAntiforgery antiforgery)
    : PageModel
{
    [BindProperty]
    public string ExportText { get; set; } = "";

    public string? ErrorMessage { get; private set; }

    public bool HasCurrentList => sessionStore.Load(HttpContext.Session) is not null;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            ErrorMessage = "This page had expired - press Import again.";
            return Page();
        }

        try
        {
            var input = WarmindShareInput.Recognize(ExportText);
            var shareCode = input.Kind == WarmindShareInputKind.Link
                ? await linkClient.ResolveAsync(input.Value, HttpContext.RequestAborted)
                : input.Value;
            var import = new WarmindArmyImport(shareCode);

            rosterProvider.Build(import); // validate before committing to session
            sessionStore.Save(HttpContext.Session, import);
            phaseTurnStore.Clear(HttpContext.Session);
            return RedirectToPage("/LivePlay");
        }
        catch (Exception ex) when (ex is WarmindImportException or AmbiguousCharacteristicException)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }
}
