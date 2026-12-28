using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace DaCard.Client;

internal static class CardJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true,
    };

    internal static CardStamp ParseStamp(string json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        using var document = JsonDocument.Parse(json);
        return ReadStamp(document.RootElement);
    }

    internal static CardStamp ReadStamp(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("c", out var id) ||
            id.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(id.GetString()))
            return null;
        var layers = new List<string>();
        if (data.TryGetProperty("l", out var array) && array.ValueKind == JsonValueKind.Array)
            foreach (var layer in array.EnumerateArray())
                if (layer.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(layer.GetString()))
                    layers.Add(layer.GetString());

        var stamp = new CardStamp
        {
            Card = id.GetString(),
            Layers = layers,
            Rolled = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase)
        };
        if (data.TryGetProperty("f", out var foils) && foils.ValueKind == JsonValueKind.Object)
            foreach (var foil in foils.EnumerateObject())
                if (foil.Value.ValueKind == JsonValueKind.String && FoilTypes.All.Contains(foil.Value.GetString()))
                    stamp.Foils[foil.Name] = foil.Value.GetString();
        return stamp;
    }

    internal static T DeserializeObject<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
    internal static string SerializeObject<T>(T value) => JsonSerializer.Serialize(value, Options);
}
