using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace ModSource
{
    internal sealed class StashSearchModNamePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(StashSearchWindow), nameof(StashSearchWindow.SearchTextChangeHandler));
        }

        [PatchPostfix]
        private static void Postfix(StashSearchWindow __instance, string text)
        {
            try
            {
                var ids = OriginText.MatchingTemplateIds(ModSourceClientDatabase.Groups(), text);
                if (ids.Count == 0)
                {
                    return;
                }

                var list = __instance._textSearchTemplates;
                if (list == null)
                {
                    return;
                }

                var present = new HashSet<string>(StringComparer.Ordinal);
                foreach (var existing in list)
                {
                    present.Add(existing.ToString());
                }

                var added = 0;
                foreach (var id in ids)
                {
                    if (present.Add(id))
                    {
                        list.Add(new MongoID(id));
                        added++;
                    }
                }

                if (ModSourcePlugin.DebugLogging.Value)
                {
                    ModSourcePlugin.Log.LogInfo("[ModSource] Stash search '" + text + "': added " + added + " modded templates.");
                }
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] Stash mod name search failed: " + ex);
            }
        }
    }
}
