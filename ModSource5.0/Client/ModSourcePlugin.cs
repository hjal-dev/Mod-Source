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
        }
    }
}
