using System;
using System.Buffers.Binary;
using System.Collections.Generic;
#if SPT5
using System.Text.Json;
#else
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
#endif

namespace DaCard.Client;

// A Fika profile is compressed separately. Only the equipment in that profile
// can contribute stamps. Fika may compress the whole backing array, including
// unused bytes from a previous profile, so even an empty block has a length.
internal static class FikaCardData
{
    private static ReadOnlySpan<byte> Magic => "DCD1"u8;
    private const int Header = 8;
    private const int MaxBytes = 1024 * 1024;
    internal static readonly byte[] Empty = [.. Magic, 0, 0, 0, 0];

    internal static byte[] Encode(Dictionary<string, string> items)
    {
        Dictionary<string, object> entries = null;
        foreach (var (id, tpl) in items)
        {
            var stamp = CardCopies.GetById(id);
            if (stamp == null)
                continue;
            entries ??= new();
            entries.Add(id, new { tpl, copy = CardCopies.ToUpd(stamp) });
        }

        if (entries == null)
            return Empty;
#if SPT5
        var payload = JsonSerializer.SerializeToUtf8Bytes(entries);
#else
        var payload = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(entries, Formatting.None));
#endif
        if (payload.Length > MaxBytes)
            throw new InvalidOperationException("Card data exceeds the profile limit.");
        var result = new byte[Header + payload.Length];
        Magic.CopyTo(result);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), payload.Length);
        payload.CopyTo(result, Header);
        return result;
    }

    internal static ReadOnlyMemory<byte> Payload(byte[] buffer, int offset, int available)
    {
        if (buffer == null || offset < 0 || available < Header || available > buffer.Length - offset ||
            !buffer.AsSpan(offset, 4).SequenceEqual(Magic))
            return default;
        var length = BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(offset + 4));
        return length > 0 && length <= MaxBytes && length <= available - Header
            ? buffer.AsMemory(offset + Header, length)
            : default;
    }

    internal static void Decode(ReadOnlyMemory<byte> payload, Dictionary<string, string> items)
    {
        if (payload.IsEmpty || items.Count == 0)
            return;

        try
        {
#if SPT5
            using var json = JsonDocument.Parse(payload);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
                return;
            foreach (var entry in json.RootElement.EnumerateObject())
            {
                var obj = entry.Value;
                if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty("tpl", out var tpl) &&
                    tpl.ValueKind == JsonValueKind.String && Matches(entry.Name, tpl.GetString()) &&
                    obj.TryGetProperty("copy", out var copy))
                    Remember(entry.Name, CardJson.ReadStamp(copy));
            }
#else
            using var text = new StringReader(Encoding.UTF8.GetString(payload.Span));
            using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 };
            var json = JObject.Load(reader);
            if (reader.Read())
                return;
            foreach (var entry in json.Properties())
            {
                if (entry.Value is JObject obj && obj["tpl"]?.Type == JTokenType.String &&
                    Matches(entry.Name, (string)obj["tpl"]))
                    Remember(entry.Name, CardCopies.Parse(obj["copy"]));
            }
#endif
        }
        catch (JsonException)
        {
            // Unrecognized data must not prevent Fika from loading the player.
        }

        bool Matches(string id, string tpl) =>
            items.TryGetValue(id, out var expected) && expected == tpl && CardRegistry.IsCard(tpl);

        static void Remember(string id, CardStamp stamp)
        {
            if (stamp != null && CardRegistry.IsCardId(stamp.Card))
                CardCopies.RememberRemote(id, stamp);
        }
    }
}
