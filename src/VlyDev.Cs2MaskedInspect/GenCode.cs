using System;
using System.Collections.Generic;
using System.Globalization;

namespace VlyDev.Cs2MaskedInspect;

/// <summary>
/// Gen code utilities for CS2 inspect links.
///
/// Gen codes are space-separated command strings used on community servers:
///   !gen {defindex} {paintindex} {paintseed} {paintwear}
///   !gen ... {s0_id} {s0_wear} {s1_id} {s1_wear} ... {s4_id} {s4_wear} [{kc_id} {kc_wear} ...]
///
/// Stickers are always padded to 5 slot pairs. Keychains follow without padding.
/// </summary>
public static class GenCode
{
    /// <summary>Base URL prefix for Steam inspect links.</summary>
    public const string InspectBase = "steam://rungame/730/76561202255233023/+csgo_econ_action_preview%20";

    /// <summary>Format a float value, stripping trailing zeros (max 8 decimal places).</summary>
    private static string FormatFloat(float value)
    {
        string s = value.ToString("F8", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.');
        return string.IsNullOrEmpty(s) ? "0" : s;
    }

    private static List<string> SerializeStickerPairs(IReadOnlyList<Sticker> stickers, int? padTo)
    {
        var result = new List<string>();
        var filtered = new List<Sticker>();
        foreach (var s in stickers)
        {
            if (s.StickerId != 0) filtered.Add(s);
        }

        if (padTo.HasValue)
        {
            var slotMap = new Dictionary<uint, Sticker>();
            foreach (var s in filtered) slotMap[s.Slot] = s;

            for (int slot = 0; slot < padTo.Value; slot++)
            {
                if (slotMap.TryGetValue((uint)slot, out var s))
                {
                    result.Add(s.StickerId.ToString());
                    result.Add(FormatFloat(s.Wear ?? 0f));
                }
                else
                {
                    result.Add("0");
                    result.Add("0");
                }
            }
        }
        else
        {
            filtered.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            foreach (var s in filtered)
            {
                result.Add(s.StickerId.ToString());
                result.Add(FormatFloat(s.Wear ?? 0f));
                if (s.PaintKit.HasValue)
                    result.Add(s.PaintKit.Value.ToString());
            }
        }

        return result;
    }

    private static List<string> SerializePlacementDetails(IReadOnlyList<Sticker> stickers, string marker)
    {
        var filtered = new List<Sticker>();
        foreach (var s in stickers)
        {
            if (s.StickerId != 0) filtered.Add(s);
        }

        if (filtered.Count == 0)
            return new List<string>();

        filtered.Sort((a, b) => a.Slot.CompareTo(b.Slot));

        var result = new List<string> { marker, filtered.Count.ToString(CultureInfo.InvariantCulture) };
        foreach (var s in filtered)
        {
            result.Add(s.Slot.ToString(CultureInfo.InvariantCulture));
            result.Add(s.StickerId.ToString(CultureInfo.InvariantCulture));
            result.Add(FormatFloat(s.Wear ?? 0f));
            result.Add(FormatFloat(s.Scale ?? 0f));
            result.Add(FormatFloat(s.Rotation ?? 0f));
            result.Add(FormatFloat(s.OffsetX ?? 0f));
            result.Add(FormatFloat(s.OffsetY ?? 0f));
            result.Add(FormatFloat(s.OffsetZ ?? 0f));
            result.Add(s.Pattern.ToString(CultureInfo.InvariantCulture));
            result.Add((s.PaintKit ?? 0u).ToString(CultureInfo.InvariantCulture));
        }

        return result;
    }

    private static bool NeedsStickerDetailBlock(IReadOnlyList<Sticker> stickers)
    {
        foreach (var s in stickers)
        {
            if (
                s.StickerId != 0
                && (
                    s.Scale.HasValue
                    || s.Rotation.HasValue
                    || s.OffsetX.HasValue
                    || s.OffsetY.HasValue
                    || s.OffsetZ.HasValue
                    || s.Pattern != 0
                    || s.PaintKit.HasValue
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static (List<Sticker> Parsed, int NextIndex) ParsePlacementDetails(List<string> tokens, int start)
    {
        var parsed = new List<Sticker>();

        if (start + 1 >= tokens.Count)
            throw new ArgumentException("Malformed detail block: missing record count.");

        int records = int.Parse(tokens[start + 1], CultureInfo.InvariantCulture);
        int i = start + 2;

        for (int r = 0; r < records; r++)
        {
            if (i + 9 >= tokens.Count)
                throw new ArgumentException("Malformed detail block: truncated record.");

            parsed.Add(new Sticker
            {
                Slot = uint.Parse(tokens[i], CultureInfo.InvariantCulture),
                StickerId = uint.Parse(tokens[i + 1], CultureInfo.InvariantCulture),
                Wear = float.Parse(tokens[i + 2], CultureInfo.InvariantCulture),
                Scale = float.Parse(tokens[i + 3], CultureInfo.InvariantCulture),
                Rotation = float.Parse(tokens[i + 4], CultureInfo.InvariantCulture),
                OffsetX = float.Parse(tokens[i + 5], CultureInfo.InvariantCulture),
                OffsetY = float.Parse(tokens[i + 6], CultureInfo.InvariantCulture),
                OffsetZ = float.Parse(tokens[i + 7], CultureInfo.InvariantCulture),
                Pattern = uint.Parse(tokens[i + 8], CultureInfo.InvariantCulture),
                PaintKit = uint.Parse(tokens[i + 9], CultureInfo.InvariantCulture),
            });
            i += 10;
        }

        return (parsed, i);
    }

    /// <summary>
    /// Convert an <see cref="ItemPreviewData"/> to a gen code string.
    /// </summary>
    /// <param name="item">The item to convert.</param>
    /// <param name="prefix">The command prefix, e.g. "!gen" or "!g".</param>
    /// <returns>A gen code like <c>"!gen 7 474 306 0.22540508"</c>.</returns>
    public static string ToGenCode(ItemPreviewData item, string prefix = "!gen")
    {
        string wearStr = item.PaintWear.HasValue ? FormatFloat(item.PaintWear.Value) : "0";
        var parts = new List<string>
        {
            item.DefIndex.ToString(),
            item.PaintIndex.ToString(),
            item.PaintSeed.ToString(),
            wearStr,
        };

        parts.AddRange(SerializeStickerPairs(item.Stickers, 5));
        parts.AddRange(SerializeStickerPairs(item.Keychains, null));
        parts.Add(item.KillEaterScoreType.ToString(CultureInfo.InvariantCulture));
        parts.Add(item.KillEaterValue.ToString(CultureInfo.InvariantCulture));

        if (NeedsStickerDetailBlock(item.Stickers))
            parts.AddRange(SerializePlacementDetails(item.Stickers, "sd"));

        if (item.Keychains.Count != 0)
            parts.AddRange(SerializePlacementDetails(item.Keychains, "kd"));

        string payload = string.Join(" ", parts);
        return string.IsNullOrEmpty(prefix) ? payload : $"{prefix} {payload}";
    }

    /// <summary>
    /// Generate a full Steam inspect URL from item parameters.
    /// </summary>
    /// <param name="defIndex">Weapon definition ID (e.g. 7 = AK-47).</param>
    /// <param name="paintIndex">Skin/paint ID.</param>
    /// <param name="paintSeed">Pattern index (0-1000).</param>
    /// <param name="paintWear">Float value (0.0-1.0).</param>
    /// <param name="rarity">Item rarity tier (default 0).</param>
    /// <param name="quality">Item quality, e.g. 9 = StatTrak (default 0).</param>
    /// <param name="stickers">Stickers applied to the item.</param>
    /// <param name="keychains">Keychains applied to the item.</param>
    /// <returns>Full <c>steam://rungame/...</c> inspect URL.</returns>
    public static string Generate(
        int defIndex,
        int paintIndex,
        int paintSeed,
        float paintWear,
        int rarity = 0,
        int quality = 0,
        IReadOnlyList<Sticker>? stickers = null,
        IReadOnlyList<Sticker>? keychains = null)
    {
        var data = new ItemPreviewData
        {
            DefIndex   = (uint)defIndex,
            PaintIndex = (uint)paintIndex,
            PaintSeed  = (uint)paintSeed,
            PaintWear  = paintWear,
            Rarity     = (uint)rarity,
            Quality    = (uint)quality,
            Stickers   = stickers != null ? new List<Sticker>(stickers) : new List<Sticker>(),
            Keychains  = keychains != null ? new List<Sticker>(keychains) : new List<Sticker>(),
        };
        string hex = InspectLink.Serialize(data);
        return $"{InspectBase}{hex}";
    }

    /// <summary>
    /// Generate a gen code string from an existing CS2 inspect link.
    /// </summary>
    /// <param name="hexOrUrl">A hex payload or full steam:// inspect URL.</param>
    /// <param name="prefix">The command prefix (default "!gen").</param>
    /// <returns>Gen code string like "!gen 7 474 306 0.22540508".</returns>
    public static string GenCodeFromLink(string hexOrUrl, string prefix = "!gen")
    {
        var item = InspectLink.Deserialize(hexOrUrl);
        return ToGenCode(item, prefix);
    }

    /// <summary>
    /// Parse a gen code string into an <see cref="ItemPreviewData"/>.
    /// </summary>
    /// <param name="genCode">A gen code like <c>"!gen 7 474 306 0.22540508"</c>.</param>
    /// <returns>Parsed <see cref="ItemPreviewData"/>.</returns>
    /// <exception cref="ArgumentException">Thrown if the code has fewer than 4 tokens.</exception>
    public static ItemPreviewData ParseGenCode(string genCode)
    {
        var tokens = new List<string>(
            genCode.Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));

        if (tokens.Count > 0 && tokens[0].StartsWith("!"))
            tokens.RemoveAt(0);

        if (tokens.Count < 4)
            throw new ArgumentException($"Gen code must have at least 4 tokens, got: \"{genCode}\"");

        uint defIndex   = uint.Parse(tokens[0]);
        uint paintIndex = uint.Parse(tokens[1]);
        uint paintSeed  = uint.Parse(tokens[2]);
        float paintWear = float.Parse(tokens[3], CultureInfo.InvariantCulture);
        var rest = tokens.GetRange(4, tokens.Count - 4);
        uint killEaterScoreType = 0;
        uint killEaterValue = 0;
        List<Sticker>? detailedStickers = null;
        List<Sticker>? detailedKeychains = null;

        int detailStart = -1;
        for (int idx = 0; idx < rest.Count; idx++)
        {
            if (rest[idx] == "sd" || rest[idx] == "kd")
            {
                detailStart = idx;
                break;
            }
        }

        if (detailStart >= 0)
        {
            var detailTokens = rest.GetRange(detailStart, rest.Count - detailStart);
            rest = rest.GetRange(0, detailStart);

            int i = 0;
            while (i < detailTokens.Count)
            {
                var marker = detailTokens[i];
                if (marker != "sd" && marker != "kd")
                    throw new ArgumentException("Malformed detail blocks: unknown marker token.");

                var parsed = ParsePlacementDetails(detailTokens, i);
                if (marker == "sd")
                    detailedStickers = parsed.Parsed;
                else
                    detailedKeychains = parsed.Parsed;

                i = parsed.NextIndex;
            }
        }

        if (rest.Count >= 3)
        {
            int stPos = rest.IndexOf("st");
            if (stPos >= 0 && stPos + 2 < rest.Count)
            {
                killEaterScoreType = uint.Parse(rest[stPos + 1], CultureInfo.InvariantCulture);
                killEaterValue = uint.Parse(rest[stPos + 2], CultureInfo.InvariantCulture);
                rest = rest.GetRange(0, stPos);
            }
        }

        if (rest.Count >= 2)
        {
            int last = rest.Count - 1;
            killEaterScoreType = uint.Parse(rest[last - 1], CultureInfo.InvariantCulture);
            killEaterValue = uint.Parse(rest[last], CultureInfo.InvariantCulture);
            rest = rest.GetRange(0, last - 1);
        }

        var stickers  = new List<Sticker>();
        var keychains = new List<Sticker>();

        if (rest.Count >= 10)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                uint sid   = uint.Parse(rest[slot * 2]);
                float wear = float.Parse(rest[slot * 2 + 1], CultureInfo.InvariantCulture);
                if (sid != 0)
                    stickers.Add(new Sticker { Slot = (uint)slot, StickerId = sid, Wear = wear });
            }
            rest = rest.GetRange(10, rest.Count - 10);
        }

        for (int i = 0; i + 1 < rest.Count; i += 2)
        {
            uint sid   = uint.Parse(rest[i]);
            float wear = float.Parse(rest[i + 1], CultureInfo.InvariantCulture);
            if (sid != 0)
                keychains.Add(new Sticker { Slot = (uint)(i / 2), StickerId = sid, Wear = wear });
        }

        if (detailedStickers != null)
            stickers = detailedStickers;

        if (detailedKeychains != null)
            keychains = detailedKeychains;

        return new ItemPreviewData
        {
            DefIndex   = defIndex,
            PaintIndex = paintIndex,
            PaintSeed  = paintSeed,
            PaintWear  = paintWear,
            KillEaterScoreType = killEaterScoreType,
            KillEaterValue = killEaterValue,
            Stickers   = stickers,
            Keychains  = keychains,
        };
    }
}
