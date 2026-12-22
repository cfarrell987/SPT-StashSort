using System;
using System.Collections.Generic;
using System.Linq;

namespace StashSort.Core
{
    public sealed class StackInfo
    {
        public string Id { get; set; }
        public string TemplateId { get; set; }
        public int Count { get; set; }
        public int Max { get; set; }
        public bool Fir { get; set; }
        public bool Fixed { get; set; }
    }

    public static class StackMergePlanner
    {
        /// <summary>
        /// Plans stack merges per template (and per FIR state unless <paramref name="mergeFirWithNonFir"/>):
        /// the fullest partial stack is topped up from the smallest one until fewer than two partials remain.
        /// Caller's <see cref="StackInfo"/> objects are not modified.
        /// </summary>
        public static List<(string fromId, string toId, int amount)> Plan(
            IReadOnlyList<StackInfo> stacks,
            bool mergeFirWithNonFir)
        {
            var plan = new List<(string fromId, string toId, int amount)>();
            if (stacks == null) return plan;

            var groups = stacks
                .Where(s => s != null && !s.Fixed && s.Count > 0 && s.Count < s.Max)
                .GroupBy(s => (s.TemplateId, mergeFirWithNonFir ? false : s.Fir));

            foreach (var group in groups)
            {
                // Simulated copies: [id, count, max]
                var partials = group.Select(s => new Sim { Id = s.Id, Count = s.Count, Max = s.Max }).ToList();

                while (partials.Count >= 2)
                {
                    var receiver = partials
                        .OrderByDescending(p => p.Count)
                        .ThenBy(p => p.Id, StringComparer.Ordinal)
                        .First();
                    var donor = partials
                        .Where(p => p != receiver)
                        .OrderBy(p => p.Count)
                        .ThenBy(p => p.Id, StringComparer.Ordinal)
                        .First();

                    int amount = Math.Min(donor.Count, receiver.Max - receiver.Count);
                    if (amount <= 0) break;

                    plan.Add((donor.Id, receiver.Id, amount));
                    donor.Count -= amount;
                    receiver.Count += amount;
                    partials.RemoveAll(p => p.Count <= 0 || p.Count >= p.Max);
                }
            }
            return plan;
        }

        private sealed class Sim
        {
            public string Id;
            public int Count;
            public int Max;
        }
    }
}
