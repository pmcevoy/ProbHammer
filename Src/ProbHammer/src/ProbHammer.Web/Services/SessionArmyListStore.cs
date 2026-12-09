using System.Text.Json;
using ProbHammer.Core.Domain.Import;

namespace ProbHammer.Web.Services;

/// <summary>Stores a session's imported list as JSON in ASP.NET Core Session: the
/// <see cref="StoredArmyImport"/>, never a built roster.</summary>
public interface ISessionArmyListStore
{
    void Save(ISession session, StoredArmyImport import);
    StoredArmyImport? Load(ISession session);

    /// <summary>Identifies the stored import, so browser state recorded for one import is never
    /// applied to the next. A session saved before ids existed is assigned one here.</summary>
    string GetOrAssignImportId(ISession session);
}

public sealed class SessionArmyListStore : ISessionArmyListStore
{
    private const string SessionKey = "ArmyImport";
    private const string ImportIdKey = "ArmyImportId";

    public void Save(ISession session, StoredArmyImport import)
    {
        session.SetString(SessionKey, JsonSerializer.Serialize(import));
        session.SetString(ImportIdKey, NewImportId());
    }

    public StoredArmyImport? Load(ISession session)
    {
        var json = session.GetString(SessionKey);
        if (json is null)
            return null;

        // A list stored by a since-removed import format has no matching discriminator: treat it as no list.
        try
        {
            return JsonSerializer.Deserialize<StoredArmyImport>(json);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    public string GetOrAssignImportId(ISession session)
    {
        if (session.GetString(ImportIdKey) is { } id)
            return id;

        id = NewImportId();
        session.SetString(ImportIdKey, id);
        return id;
    }

    private static string NewImportId() => Guid.NewGuid().ToString("N");
}
