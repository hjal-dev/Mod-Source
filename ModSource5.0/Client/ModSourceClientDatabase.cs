using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SPTushonka.Common.Http;

namespace ModSource
{
    public static class ModSourceClientDatabase
    {
        private static volatile ModSourceTables _tables;
        private static bool _loadStarted;
        private static List<ModGroup> _groups;

        public static bool Loaded
        {
            get { return _tables != null; }
        }

        public static void BeginLoad()
        {
            if (_loadStarted)
            {
                return;
            }

            _loadStarted = true;
            Task.Run(Load);
        }

        private static async Task Load()
        {
            try
            {
                var json = await RequestHandler.GetJsonAsync("/modsource/db");
                var tables = ModSourceTables.Parse(json);
                if (tables == null)
                {
                    ModSourcePlugin.Log.LogWarning("[ModSource] Server reported no provenance database; attribution disabled.");
                    return;
                }

                _tables = tables;
                ModSourcePlugin.Log.LogInfo(
                    "[ModSource] Loaded origins for " + tables.Items.Count + " items, " + tables.Quests.Count + " quests, "
                        + tables.Achievements.Count + " achievements, " + tables.Customization.Count + " clothing and "
                        + tables.Assorts.Count + " trader offers."
                );
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogWarning("[ModSource] Could not load origin database: " + ex.Message);
            }
        }

        public static bool ShowLowConfidence
        {
            get { return ModSourcePlugin.ShowLowConfidence != null && ModSourcePlugin.ShowLowConfidence.Value; }
        }

        public static ModSourceEntry Lookup(string templateId)
        {
            var tables = _tables;
            return tables != null ? ModSourceTables.Find(tables.Items, templateId) : null;
        }

        public static ModSourceEntry LookupQuest(string questId)
        {
            var tables = _tables;
            return tables != null ? ModSourceTables.Find(tables.Quests, questId) : null;
        }

        public static ModSourceEntry LookupAchievement(string achievementId)
        {
            var tables = _tables;
            return tables != null ? ModSourceTables.Find(tables.Achievements, achievementId) : null;
        }

        public static ModSourceEntry LookupCustomization(string customizationId)
        {
            var tables = _tables;
            return tables != null ? ModSourceTables.Find(tables.Customization, customizationId) : null;
        }

        public static ModSourceEntry LookupAssort(string offerId)
        {
            var tables = _tables;
            return tables != null ? ModSourceTables.Find(tables.Assorts, offerId) : null;
        }

        public static bool IsShown(ModSourceEntry entry)
        {
            return OriginText.IsShown(entry, ShowLowConfidence);
        }

        public static string Label(ModSourceEntry entry)
        {
            return OriginText.Label(entry, ShowLowConfidence);
        }

        public static string Describe(string what, ModSourceEntry entry)
        {
            return OriginText.Describe(what, entry, ShowLowConfidence);
        }

        public static IReadOnlyList<ModGroup> Groups()
        {
            var tables = _tables;
            if (tables == null)
            {
                return Array.Empty<ModGroup>();
            }

            var groups = _groups;
            if (groups == null)
            {
                groups = OriginText.GroupByMod(tables.Items, ShowLowConfidence);
                _groups = groups;
            }

            return groups;
        }

        public static void InvalidateGroups()
        {
            _groups = null;
        }
    }
}
