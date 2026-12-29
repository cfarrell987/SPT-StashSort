using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using StashSort.Game;
using StashSort.Patches;

namespace StashSort
{
    [BepInPlugin(Guid, Name, PluginInfo.Version)]
    // BepInEx 6 reads this as a semver range: ~5.0.0 accepts any 5.0.x (a bare "5.0.0" means exactly 5.0.0).
    [BepInDependency("com.sptushonka.core", "~5.0.0")]
    [BepInDependency(UiFixesGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(QuickMoveGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.crow.stashsort";
        public const string Name = "StashSort";
        public const string UiFixesGuid = "com.tyfon.uifixes";
        public const string QuickMoveGuid = "xyz.drakia.quickmovetocontainer";

        // BasePlugin already has an instance member named Log, so the static one has a new name.
        internal static ManualLogSource LogSource;
        internal static Plugin Instance;

        public override void Load()
        {
            Instance = this;
            LogSource = Log;
            Settings.Init(Config);
            new SortLayoutPatch().Enable();
            new SortButtonPatch().Enable();
            new ItemsPanelRaidPatch().Enable();
            new SearchFieldPatch().Enable();
            new SearchFieldClosePatch().Enable();
            new SearchFieldInputPatch().Enable();
            var compat = Compat.Read();
            // Always installed when Drakia's mod is absent; the prefix checks the setting at runtime.
            if (!compat.QuickMoveModPresent)
                new QuickMovePatch().Enable();
            if (compat.QuickMoveModPresent)
            {
                LogSource.LogWarning("QuickMoveToContainer detected: StashSort's quick move is disabled. Remove QuickMoveToContainer so Ctrl-click can equip.");
                new QuickMoveNoticePatch().Enable();
            }
            LogSource.LogInfo($"StashSort {PluginInfo.Version} loaded. UI Fixes: {compat.UiFixesPresent} (stack before sort: {compat.UiFixesStackBeforeSort}), QuickMoveToContainer: {compat.QuickMoveModPresent}");
            ModulePatch.Summarise(Name);
        }
    }
}
