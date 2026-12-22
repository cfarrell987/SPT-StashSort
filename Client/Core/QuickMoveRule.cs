namespace StashSort.Core
{
    public static class QuickMoveRule
    {
        /// <summary>
        /// Open containers are tried first only when the feature is on, the move goes to the
        /// other side, and no empty equipment slot would accept the item (equip wins).
        /// </summary>
        public static bool ShouldPrependOpenContainers(bool featureEnabled, bool moveToAnotherSide, bool emptyEquipSlotAccepts)
        {
            return featureEnabled && moveToAnotherSide && !emptyEquipSlotAccepts;
        }
    }
}
