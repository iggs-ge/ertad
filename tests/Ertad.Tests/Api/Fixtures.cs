using System.Text.Json;
using Ertad.Config;

namespace Ertad.Tests.Api;

/// <summary>Real answers of the app for the test of types.ts (TECHNICAL.md 17): tests/fixtures/*.json. A file is written again only when
/// its form changes (names, kinds of values), because names of groups and codes are different in each run.</summary>
public static class Fixtures
{
    private static readonly string Folder = Path.Combine(ProjectPaths.Root, "tests", "fixtures");

    public static void Keep(string name, string json)
    {
        Directory.CreateDirectory(Folder);
        var file = Path.Combine(Folder, name + ".json");
        using var document = JsonDocument.Parse(json);
        if (File.Exists(file))
        {
            using var old = JsonDocument.Parse(File.ReadAllText(file));
            if (Form(old.RootElement).SetEquals(Form(document.RootElement)))
                return;
        }
        File.WriteAllText(file, JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
    }

    private static HashSet<string> Form(JsonElement element, string path = "")
    {
        var form = new HashSet<string> { $"{path}:{element.ValueKind}" };
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
                form.UnionWith(Form(property.Value, $"{path}.{property.Name}"));
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                form.UnionWith(Form(item, path + "[]"));
        return form;
    }
}
