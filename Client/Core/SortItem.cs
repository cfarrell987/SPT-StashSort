using System.Collections.Generic;

namespace StashSort.Core
{
    public enum FillPattern { TopDownLeftRight, BottomUpLeftRight, ColumnMajor, LargestFirstPacking }

    public sealed class SortItem
    {
        public string Id { get; set; }
        public string TemplateId { get; set; }
        public string Name { get; set; }
        public Category Category { get; set; }
        public bool IsContainer { get; set; }
        /// <summary>Unrotated width.</summary>
        public int Width { get; set; }
        /// <summary>Unrotated height.</summary>
        public int Height { get; set; }
        public bool Fir { get; set; }
        public bool QuestNeeded { get; set; }
        /// <summary>Pinned/locked: never moves. Position fields below are meaningful.</summary>
        public bool Fixed { get; set; }
        public int GridIndex { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Rotated { get; set; }
    }

    public sealed class SortOptions
    {
        public bool ContainersOnTop { get; set; } = true;
        public IReadOnlyList<Category> Order { get; set; } = CategoryOrder.Default;
        public bool FirFirst { get; set; }
        public bool QuestFirst { get; set; }
        public FillPattern Pattern { get; set; } = FillPattern.TopDownLeftRight;
    }
}
