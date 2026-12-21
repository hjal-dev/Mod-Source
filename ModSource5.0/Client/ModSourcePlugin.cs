using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace ModSource
{
    [BepInPlugin("com.hj.modsource", "Hj's Mod Source", "2.0.0")]
    [BepInDependency("com.sptushonka.core")]
    public class ModSourcePlugin : BasePlugin
    {
        internal static new ManualLogSource Log;

        internal static ConfigEntry<bool> DebugLogging;
        internal static ConfigEntry<bool> ShowLowConfidence;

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

            ModSourceClientDatabase.BeginLoad();

            ApplyPatches();
        }

        private void ApplyPatches()
        {
            Apply(nameof(InspectWindowPatch), () => new InspectWindowPatch().Enable());
            Apply(nameof(SimpleTooltipShowPatch), () => new SimpleTooltipShowPatch().Enable());
            Apply(nameof(GridItemTooltipPatch), () => new GridItemTooltipPatch().Enable());
            Apply(nameof(GridItemHoverPatch), () => new GridItemHoverPatch().Enable());
            Apply(nameof(TradingItemTooltipPatch), () => new TradingItemTooltipPatch().Enable());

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
