using System;
using System.Reflection;
using EFT.Quests;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UI.Tabs;

namespace ModSource
{
    internal sealed class QuestSearchModNamePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(TasksFilterManager), nameof(TasksFilterManager.ManageTrader));
        }

        [PatchPostfix]
        private static void Postfix(Quest quest, string filter, ref EFilterSource source)
        {
            if (quest == null || string.IsNullOrWhiteSpace(filter))
            {
                return;
            }

            var template = quest.Template;
            var entry = template != null ? ModSourceClientDatabase.LookupQuest(template.Id) : null;
            if (!ModSourceClientDatabase.IsShown(entry) || string.IsNullOrEmpty(entry.ModName))
            {
                return;
            }

            if (entry.ModName.IndexOf(filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                source |= EFilterSource.Trader;
            }
        }
    }
}
