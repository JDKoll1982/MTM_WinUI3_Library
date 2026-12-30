using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public static class FactoryMapJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            NumberHandling = JsonNumberHandling.Strict,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
    }

    public static FactoryMap Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var map = JsonSerializer.Deserialize<FactoryMap>(json, Options);
        return map ?? throw new JsonException("Factory map document was null.");
    }

    public static async Task<FactoryMap> DeserializeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var map = await JsonSerializer
            .DeserializeAsync<FactoryMap>(stream, Options, cancellationToken)
            .ConfigureAwait(false);
        return map ?? throw new JsonException("Factory map document was null.");
    }

    public static string Serialize(FactoryMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return JsonSerializer.Serialize(map, Options);
    }

    public static async Task SerializeAsync(
        Stream stream,
        FactoryMap map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(map);
        await JsonSerializer.SerializeAsync(stream, map, Options, cancellationToken).ConfigureAwait(false);
    }

    public static FactoryMap ReadDemo(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var map = JsonSerializer.Deserialize<FactoryMap>(input, Options);
        if (map is not { SchemaVersion: FactoryMap.CurrentSchemaVersion })
        {
            throw new InvalidDataException("Expected schemaVersion 1.");
        }

        return map;
    }
}
