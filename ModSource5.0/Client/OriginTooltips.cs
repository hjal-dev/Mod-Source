using System;
using System.Reflection;
using EFT.Achievements;
using EFT.Customization;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace ModSource
{
    public sealed class OriginTooltipTag : MonoBehaviour
    {
        public OriginTooltipTag(IntPtr pointer) : base(pointer)
        {
        }

        public HoverTooltipArea Area;
    }

    internal static class OriginTooltip
    {
        public static bool Available = true;

        public static void Set(GameObject target, string text)
        {
            if (target == null || !Available)
            {
                return;
            }

            var tag = target.GetComponent<OriginTooltipTag>();

            if (text == null)
            {
                if (tag != null && tag.Area != null)
                {
                    tag.Area.enabled = false;
                }

                return;
            }

            var tooltip = ItemUiContext.Instance != null ? ItemUiContext.Instance.Tooltip : null;
            if (tooltip == null)
            {
                return;
            }

            if (tag == null)
            {
                tag = target.AddComponent<OriginTooltipTag>();
            }

            if (tag.Area == null)
            {
                tag.Area = target.AddComponent<HoverTooltipArea>();
            }

            tag.Area.enabled = true;
            tag.Area.Init(tooltip, text, true);
        }

        public static void Log(string what, string id, string text)
        {
            if (ModSourcePlugin.DebugLogging.Value)
            {
                ModSourcePlugin.Log.LogInfo("[ModSource] " + what + " " + id + " -> " + (text ?? "<vanilla or unknown>"));
            }
        }

        public static void Guard(string where, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ModSourcePlugin.Log.LogError("[ModSource] " + where + " tooltip failed: " + ex);
            }
        }
    }

    internal static class QuestTooltip
    {
        public static void Apply(GameObject target, Quest quest)
        {
            var template = quest != null ? quest.Template : null;
            var id = template != null ? template.Id : null;
            var text = ModSourceClientDatabase.Describe("Task", ModSourceClientDatabase.LookupQuest(id));
            OriginTooltip.Log("Quest", id, text);
            OriginTooltip.Set(target, text);
        }
    }

    internal sealed class NotesTaskTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(NotesTask), nameof(NotesTask.Show));
        }

        [PatchPostfix]
        private static void Postfix(NotesTask __instance, Quest quest)
        {
            OriginTooltip.Guard("Task", () => QuestTooltip.Apply(__instance.gameObject, quest));
        }
    }

    internal sealed class QuestListItemTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(QuestListItemView), nameof(QuestListItemView.Init));
        }

        [PatchPostfix]
        private static void Postfix(QuestListItemView __instance, Quest quest)
        {
            OriginTooltip.Guard("Trader task", () => QuestTooltip.Apply(__instance.gameObject, quest));
        }
    }

    internal sealed class AchievementTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AchievementView), nameof(AchievementView.SetupText));
        }

        [PatchPostfix]
        private static void Postfix(AchievementView __instance)
        {
            OriginTooltip.Guard("Achievement", () =>
            {
                var title = __instance._titleText;
                if (title == null)
                {
                    return;
                }

                var achievement = __instance.Achievement;
                var template = achievement != null ? achievement.Template : null;
                var id = template != null ? template.Id : null;
                var text = ModSourceClientDatabase.Describe("Achievement", ModSourceClientDatabase.LookupAchievement(id));
                OriginTooltip.Log("Achievement", id, text);

                if (text != null)
                {
                    title.raycastTarget = true;
                }

                OriginTooltip.Set(title.gameObject, text);
            });
        }
    }

    internal static class ClothingTooltip
    {
        public static ModSourceEntry Lookup(CustomizationSuite suite, CustomizationClothing clothing)
        {
            var entry = suite != null ? ModSourceClientDatabase.LookupCustomization(suite.Id.ToString()) : null;
            if (entry == null && clothing != null)
            {
                entry = ModSourceClientDatabase.LookupCustomization(clothing.Id.ToString());
            }

            return entry;
        }
    }

    internal sealed class ClothingOfferTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(CustomizationOfferTooltip), nameof(CustomizationOfferTooltip.Show));
        }

        [PatchPostfix]
        private static void Postfix(CustomizationOfferTooltip __instance, ClothingItem.FullOffer offer)
        {
            OriginTooltip.Guard("Clothing", () =>
            {
                var entry = offer != null ? ClothingTooltip.Lookup(offer.Suite, offer.Clothing) : null;
                var text = ModSourceClientDatabase.Describe("Clothing", entry);
                OriginTooltip.Log("Clothing offer", offer != null && offer.Suite != null ? offer.Suite.Id.ToString() : null, text);
                OriginTab.Show(__instance, text);
            });
        }
    }

    internal sealed class OutfitSelectorTooltipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InventoryCustomizationSelectorButton), nameof(InventoryCustomizationSelectorButton.OnPointerEnter));
        }

        [PatchPrefix]
        private static void Prefix(InventoryCustomizationSelectorButton __instance)
        {
            ItemTooltipLine.Begin(() => ModSourceClientDatabase.Describe("Clothing", ClothingTooltip.Lookup(__instance.CustomizationSuite, null)), "Outfit selector");
        }

        [PatchFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            OriginTab.End();
            return __exception;
        }
    }
}
