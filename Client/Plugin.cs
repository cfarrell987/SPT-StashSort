using BepInEx;
using BepInEx.Logging;

namespace StashSort
{
    [BepInPlugin(Guid, Name, PluginInfo.Version)]
    [BepInDependency("com.SPT.core", "4.1.0")]
    [BepInDependency(UiFixesGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(QuickMoveGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.stashsort";
        public const string Name = "StashSort";
        public const string UiFixesGuid = "com.tyfon.uifixes";
        public const string QuickMoveGuid = "xyz.drakia.quickmovetocontainer";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Log.LogInfo($"StashSort {PluginInfo.Version} loaded");
        }
    }
}
