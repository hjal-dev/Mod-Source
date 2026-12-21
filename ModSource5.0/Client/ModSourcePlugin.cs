using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;

namespace ModSource
{
    [BepInPlugin("com.hj.modsource", "Hj's Mod Source", "2.0.0")]
    [BepInDependency("com.sptushonka.core")]
    public class ModSourcePlugin : BasePlugin
    {
        internal static new ManualLogSource Log;

        internal static ConfigEntry<bool> DebugLogging;
        internal static ConfigEntry<bool> ShowLowConfidence;
        internal static ConfigEntry<bool> AlwaysScrollModNames;

        private static readonly Type[] Components =
        {
            typeof(OriginTooltipTag),
            typeof(MarqueeText),
            typeof(HoverHighlight),
            typeof(HandbookModFilter),
        };

        private readonly List<string> failed = new List<string>();
        private int requested;

        public override void Load()
        {
            Log = base.Log;

            DebugLogging = Config.Bind(
                "General",
                "debugLogging",
                false,
                "Log every inspected item's resolved origin to the BepInEx console."
            );

            ShowLowConfidence = Config.Bind(
                "General",
                "showLowConfidence",
                false,
                "Show guesses based only on the item's internal name matching an installed mod's GUID or "
                    + "assembly name. Off by default because that is a convention some mods follow, not a rule, "
                    + "and a cloned item can carry the original mod's name. Shown with a trailing '?'."
            );
            ShowLowConfidence.SettingChanged += (sender, args) => ModSourceClientDatabase.InvalidateGroups();

            AlwaysScrollModNames = Config.Bind(
                "Handbook",
                "alwaysScrollModNames",
                false,
                "Scroll mod names that are too long for the handbook mod filter all the time, "
                    + "instead of only while the mouse is over them."
            );

            ModSourceClientDatabase.BeginLoad();

            var unavailable = new HashSet<Type>();
            foreach (var component in Components)
            {
                try
                {
                    ClassInjector.RegisterTypeInIl2Cpp(component);
                }
                catch (Exception ex)
                {
                    unavailable.Add(component);
                    Log.LogError("[ModSource] Could not register " + component.Name + " with IL2CPP: " + ex.Message);
                }
            }

            HandbookModFilter.Available = !unavailable.Contains(typeof(HandbookModFilter));
            OriginTooltip.Available = !unavailable.Contains(typeof(OriginTooltipTag));

            ApplyPatches();
        }

        private void ApplyPatches()
        {
            Apply(nameof(InspectWindowPatch), () => new InspectWindowPatch().Enable());
            Apply(nameof(SimpleTooltipShowPatch), () => new SimpleTooltipShowPatch().Enable());
            Apply(nameof(GridItemTooltipPatch), () => new GridItemTooltipPatch().Enable());
            Apply(nameof(GridItemHoverPatch), () => new GridItemHoverPatch().Enable());
            Apply(nameof(TradingItemTooltipPatch), () => new TradingItemTooltipPatch().Enable());
            Apply(nameof(NotesTaskTooltipPatch), () => new NotesTaskTooltipPatch().Enable());
            Apply(nameof(QuestListItemTooltipPatch), () => new QuestListItemTooltipPatch().Enable());
            Apply(nameof(AchievementTooltipPatch), () => new AchievementTooltipPatch().Enable());
            Apply(nameof(ClothingOfferTooltipPatch), () => new ClothingOfferTooltipPatch().Enable());
            Apply(nameof(OutfitSelectorTooltipPatch), () => new OutfitSelectorTooltipPatch().Enable());
            Apply(nameof(HandbookScreenShowPatch), () => new HandbookScreenShowPatch().Enable());
            Apply(nameof(HandbookScreenClosePatch), () => new HandbookScreenClosePatch().Enable());
            Apply(nameof(HandbookAllowedPatch), () => new HandbookAllowedPatch().Enable());
            Apply(nameof(HandbookFilterPatch), () => new HandbookFilterPatch().Enable());
            Apply(nameof(StashSearchModNamePatch), () => new StashSearchModNamePatch().Enable());
            Apply(nameof(QuestSearchModNamePatch), () => new QuestSearchModNamePatch().Enable());

            Log.LogInfo(
                "[ModSource] " + (requested - failed.Count) + " of " + requested + " patches applied"
                    + (failed.Count > 0 ? ", failed: " + string.Join(", ", failed) : "")
                    + "."
            );
        }

        private void Apply(string name, Action enable)
        {
            requested++;

            try
            {
                enable();
            }
            catch (Exception ex)
            {
                failed.Add(name);
                Log.LogError("[ModSource] Could not apply " + name + ", that feature is disabled: " + (ex.InnerException ?? ex).Message);
            }
        }
    }
}
