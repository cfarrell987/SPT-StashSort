namespace StashSort.Core
{
    /// <summary>
    /// Containers not on the fixed case list (e.g. added by other mods) that "Route into other
    /// containers" may fill, judged by what the game says they accept.
    /// </summary>
    public static class OtherContainers
    {
        public const string CaseType = "other containers";

        /// <summary>
        /// Most item templates a container may accept and still count as a case. Catch-alls like the
        /// Item case (4330) and Weapon case (2590) are above it; the Pistol case (675) is below.
        /// </summary>
        public const int MaxBreadth = 1000;

        /// <param name="containerBase">Template descends from SimpleContainer or LockableContainer.</param>
        /// <param name="questItem">Quest items (hand-in cases) are never filled.</param>
        /// <param name="excluded">Left out on purpose (the Documents case).</param>
        /// <param name="breadth">Item templates its filters cover (<see cref="CaseSpecificity.Breadth"/>).</param>
        public static bool Qualifies(bool containerBase, bool questItem, bool excluded, int breadth)
        {
            return containerBase && !questItem && !excluded && breadth <= MaxBreadth;
        }
    }
}
