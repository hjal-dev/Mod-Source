using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModSource
{
    public sealed class ModSourceEntry
    {
        [JsonPropertyName("modName")]
        public string ModName { get; set; }

        [JsonPropertyName("modAuthor")]
        public string ModAuthor { get; set; }

        [JsonPropertyName("modGuid")]
        public string ModGuid { get; set; }

        [JsonPropertyName("modVersion")]
        public string ModVersion { get; set; }

        [JsonPropertyName("bundleModName")]
        public string BundleModName { get; set; }

        [JsonPropertyName("confidence")]
        public string Confidence { get; set; }

        [JsonPropertyName("source")]
        public string Source { get; set; }
    }

    public sealed class ModSourcePayload
    {
        [JsonPropertyName("items")]
        public Dictionary<string, ModSourceEntry> Items { get; set; }

        [JsonPropertyName("quests")]
        public Dictionary<string, ModSourceEntry> Quests { get; set; }

        [JsonPropertyName("achievements")]
        public Dictionary<string, ModSourceEntry> Achievements { get; set; }

        [JsonPropertyName("customization")]
        public Dictionary<string, ModSourceEntry> Customization { get; set; }

        [JsonPropertyName("assorts")]
        public Dictionary<string, ModSourceEntry> Assorts { get; set; }

        [JsonPropertyName("ready")]
        public bool Ready { get; set; }
    }

    public sealed class ModSourceTables
    {
        private static readonly Dictionary<string, ModSourceEntry> None = new Dictionary<string, ModSourceEntry>();

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        public Dictionary<string, ModSourceEntry> Items { get; private set; } = None;
        public Dictionary<string, ModSourceEntry> Quests { get; private set; } = None;
        public Dictionary<string, ModSourceEntry> Achievements { get; private set; } = None;
        public Dictionary<string, ModSourceEntry> Customization { get; private set; } = None;
        public Dictionary<string, ModSourceEntry> Assorts { get; private set; } = None;

        public static ModSourceTables Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            var payload = JsonSerializer.Deserialize<ModSourcePayload>(json, Options);
            if (payload == null || !payload.Ready || payload.Items == null)
            {
                return null;
            }

            return new ModSourceTables
            {
                Items = payload.Items,
                Quests = payload.Quests ?? None,
                Achievements = payload.Achievements ?? None,
                Customization = payload.Customization ?? None,
                Assorts = payload.Assorts ?? None,
            };
        }

        public static ModSourceEntry Find(Dictionary<string, ModSourceEntry> table, string id)
        {
            if (table == null || string.IsNullOrEmpty(id))
            {
                return null;
            }

            ModSourceEntry entry;
            return table.TryGetValue(id, out entry) ? entry : null;
        }
    }

    public static class OriginText
    {
        public const string NameMatch = "NameMatch";
        public const string Library = "LoadOrderDiffLibrary";

        public static bool IsShown(ModSourceEntry entry, bool showLowConfidence)
        {
            if (entry == null || string.IsNullOrEmpty(entry.ModName) || string.IsNullOrEmpty(entry.ModGuid))
            {
                return false;
            }

            return entry.Source != NameMatch || showLowConfidence;
        }

        public static string Label(ModSourceEntry entry, bool showLowConfidence)
        {
            if (entry == null || string.IsNullOrEmpty(entry.ModName))
            {
                return null;
            }

            switch (entry.Source)
            {
                case NameMatch:
                    return showLowConfidence ? entry.ModName + "?" : null;

                case Library:
                    return "via " + entry.ModName;

                default:
                    return entry.ModName;
            }
        }

        public static string Describe(string what, ModSourceEntry entry, bool showLowConfidence)
        {
            if (entry == null || string.IsNullOrEmpty(entry.ModName))
            {
                return null;
            }

            switch (entry.Source)
            {
                case NameMatch:
                    return showLowConfidence ? what + " possibly added by " + entry.ModName : null;

                case Library:
                    return what + " added via " + entry.ModName;

                default:
                    return what + " added by " + entry.ModName;
            }
        }

        public static string Offer(ModSourceEntry itemEntry, ModSourceEntry offerEntry, bool showLowConfidence)
        {
            var lines = new List<string>();

            var itemLine = Label(itemEntry, showLowConfidence);
            if (itemLine != null)
            {
                lines.Add(itemLine);
            }

            var sameMod = itemEntry != null && offerEntry != null
                && string.Equals(itemEntry.ModGuid, offerEntry.ModGuid, StringComparison.OrdinalIgnoreCase);
            var offerLine = Describe("Offer", offerEntry, showLowConfidence);
            if (offerLine != null && (!sameMod || itemLine == null))
            {
                lines.Add(offerLine);
            }

            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        public static string Compact(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (var c in value)
            {
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }

            return builder.ToString();
        }

        public static List<ModGroup> GroupByMod(IEnumerable<KeyValuePair<string, ModSourceEntry>> items, bool showLowConfidence)
        {
            var byGuid = new Dictionary<string, ModGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in items)
            {
                if (!IsShown(pair.Value, showLowConfidence))
                {
                    continue;
                }

                ModGroup group;
                if (!byGuid.TryGetValue(pair.Value.ModGuid, out group))
                {
                    group = new ModGroup { Guid = pair.Value.ModGuid, Name = pair.Value.ModName, Key = Compact(pair.Value.ModName) };
                    byGuid[pair.Value.ModGuid] = group;
                }

                group.TemplateIds.Add(pair.Key);
            }

            return new List<ModGroup>(byGuid.Values);
        }

        public static List<string> MatchingTemplateIds(IEnumerable<ModGroup> groups, string query)
        {
            var result = new List<string>();
            var compact = Compact(query);
            if (compact.Length == 0)
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in groups)
            {
                if (group.Key.IndexOf(compact, StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                foreach (var id in group.TemplateIds)
                {
                    if (seen.Add(id))
                    {
                        result.Add(id);
                    }
                }
            }

            return result;
        }
    }

    public sealed class ModGroup
    {
        public string Guid;
        public string Name;
        public string Key;
        public readonly List<string> TemplateIds = new List<string>();
    }
}
