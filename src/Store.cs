using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace Comfort.Plumbing;

/// <summary>What the user picked last time in this model.</summary>
internal sealed class GasSettings
{
    public double Percent { get; set; } = 10;
    public bool Labels { get; set; } = true;
    /// <summary>Meter ends the user picked in place of the suggested one.</summary>
    public List<string> Meters { get; set; } = new();
}

/// <summary>Marks what this tool draws, so an update replaces only its own text and lines.</summary>
internal static class Store
{
    public const string Table = "gas-table", TablePart = "gas-table-part", Label = "gas-label";
    private const string Settings = "gas-settings";
    private static readonly Guid Id = new("6f0f3a52-7d0c-4c39-9a35-51b8f4f0c7a1");

    private static Schema GetSchema()
    {
        if (Schema.Lookup(Id) is { } known) return known;
        var builder = new SchemaBuilder(Id);
        builder.SetSchemaName("ComfortPlumbing");
        builder.SetReadAccessLevel(AccessLevel.Public);
        builder.SetWriteAccessLevel(AccessLevel.Public);
        builder.AddSimpleField("Role", typeof(string));
        builder.AddSimpleField("Data", typeof(string));
        return builder.Finish();
    }

    public static void Mark(Element element, string role, string data = "")
    {
        var entity = new Entity(GetSchema());
        entity.Set("Role", role);
        entity.Set("Data", data);
        element.SetEntity(entity);
    }

    public static (string Role, string Data) Read(Element element)
    {
        var entity = element.GetEntity(GetSchema());
        return entity.IsValid() ? (entity.Get<string>("Role"), entity.Get<string>("Data")) : ("", "");
    }

    public static List<Element> Marked(Document doc, string role)
    {
        GetSchema();
        return new FilteredElementCollector(doc).WhereElementIsNotElementType()
            .WherePasses(new ExtensibleStorageFilter(Id)).Where(e => Read(e).Role == role).ToList();
    }

    public static GasSettings LoadSettings(Document doc)
    {
        try
        {
            var saved = Marked(doc, Settings).FirstOrDefault();
            return saved is null ? new() : JsonSerializer.Deserialize<GasSettings>(Read(saved).Data) ?? new();
        }
        catch (JsonException) { return new(); }
    }

    public static void SaveSettings(Document doc, GasSettings settings)
    {
        var data = JsonSerializer.Serialize(settings);
        var saved = Marked(doc, Settings).FirstOrDefault();
        if (saved is not null && Read(saved).Data == data) return;
        Mark(saved ?? DataStorage.Create(doc), Settings, data);
    }
}
