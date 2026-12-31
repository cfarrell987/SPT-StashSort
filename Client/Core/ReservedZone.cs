namespace StashSort.Core
{
    public enum ReservedPosition { Top, Bottom }

    /// <summary>
    /// Rows at the top or bottom of a grid that the layout never fills: a dump area kept free for
    /// new loot. Items already in it may be held in place (see <see cref="Covers"/>).
    /// </summary>
    public readonly struct ReservedZone
    {
        public static readonly ReservedZone None = new ReservedZone(0, ReservedPosition.Top);

        public int Rows { get; }
        public ReservedPosition Position { get; }

        public ReservedZone(int rows, ReservedPosition position)
        {
            Rows = rows < 0 ? 0 : rows;
            Position = position;
        }

        public bool IsActive => Rows > 0;

        /// <summary>The reserved rows of a grid this tall, as [From, To), clamped to the grid.</summary>
        public (int From, int To) RowsIn(int gridHeight)
        {
            int rows = Rows > gridHeight ? gridHeight : Rows;
            if (rows <= 0)
                return (0, 0);
            return Position == ReservedPosition.Top ? (0, rows) : (gridHeight - rows, gridHeight);
        }

        /// <summary>Any cell of the item, at its stored position and rotation, lies in the zone.</summary>
        public bool Covers(int gridHeight, SortItem item)
        {
            var (from, to) = RowsIn(gridHeight);
            if (from == to)
                return false;
            int h = item.Rotated ? item.Width : item.Height;
            if (h < 1)
                h = 1;
            return item.Y < to && item.Y + h > from;
        }
    }
}
