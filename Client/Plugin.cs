using BepInEx;
using BepInEx.Logging;
using StashSort.Game;
using StashSort.Patches;

namespace StashSort
{
    [BepInPlugin(Guid, Name, PluginInfo.Version)]
    [BepInDependency("com.SPT.core", "4.1.0")]
    [BepInDependency(UiFixesGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(QuickMoveGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.crow.stashsort";
        public const string Name = "StashSort";
        public const string UiFixesGuid = "com.tyfon.uifixes";
        public const string QuickMoveGuid = "xyz.drakia.quickmovetocontainer";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Settings.Init(Config);
            new SortLayoutPatch().Enable();
            new SortButtonPatch().Enable();
            new SearchFieldPatch().Enable();
            new SearchFieldClosePatch().Enable();
            new SearchFieldInputPatch().Enable();
            var compat = Compat.Read();
            // Always installed when Drakia's mod is absent; the prefix checks the setting at runtime.
            if (!compat.QuickMoveModPresent)
                new QuickMovePatch().Enable();
            if (compat.QuickMoveModPresent)
            {
                Log.LogWarning("QuickMoveToContainer detected: StashSort's quick move is disabled. Remove QuickMoveToContainer so Ctrl-click can equip.");
                new QuickMoveNoticePatch().Enable();
            }
            Log.LogInfo($"StashSort {PluginInfo.Version} loaded. UI Fixes: {compat.UiFixesPresent} (stack before sort: {compat.UiFixesStackBeforeSort}), QuickMoveToContainer: {compat.QuickMoveModPresent}");
        }
    }
}
