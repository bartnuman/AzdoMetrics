using System.Text.Json;
using System.Text.Json.Nodes;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: ConfigTransform <base.json> <overlay.json> <output.json>");
    return 1;
}

try
{
    var root = ReadObject(args[0]);
    if (File.Exists(args[1]))
    {
        Merge(root, ReadObject(args[1]));
    }
    else
    {
        Console.WriteLine("No environment overlay found. Using base configuration.");
    }
    var output = Path.GetFullPath(args[2]);
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    File.WriteAllText(output, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Configuration transformation failed: {ex.Message}");
    return 1;
}

static JsonObject ReadObject(string path) =>
    JsonNode.Parse(File.ReadAllText(path),
        new JsonNodeOptions { PropertyNameCaseInsensitive = true },
        new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })
    as JsonObject ?? throw new InvalidDataException($"Expected a JSON object in {path}.");

static void Merge(JsonObject target, JsonObject source)
{
    foreach (var pair in source)
    {
        if (pair.Value is JsonObject sourceObject && target[pair.Key] is JsonObject targetObject)
            Merge(targetObject, sourceObject);
        else
            target[pair.Key] = pair.Value?.DeepClone();
    }
}
