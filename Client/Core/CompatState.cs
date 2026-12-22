namespace StashSort.Core
{
    /// <summary>What StashSort should do given detected mods and its own settings.</summary>
    public sealed class CompatState
    {
        public bool UiFixesPresent { get; set; }
        public bool UiFixesStackBeforeSort { get; set; }
        public bool QuickMoveModPresent { get; set; }
        public bool OurMergeEnabled { get; set; }
        public bool OurQuickMoveEnabled { get; set; }

        public bool ShouldWeMerge
        {
            get { return OurMergeEnabled && !(UiFixesPresent && UiFixesStackBeforeSort); }
        }

        public bool ShouldWeQuickMove
        {
            get { return OurQuickMoveEnabled && !QuickMoveModPresent; }
        }
    }
}
