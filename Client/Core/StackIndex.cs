using System;
using System.Collections.Generic;

namespace StashSort.Core
{
    /// <summary>
    /// Partial stacks in routing targets, by target and stack key (<see cref="StackInfo.TemplateId"/>;
    /// the game side appends ":used" for used ammo). Built once per step and kept current, so topping
    /// up a stack looks only at stacks of its own kind.
    /// </summary>
    public sealed class StackIndex
    {
        private readonly Dictionary<(string Target, string Key), List<StackInfo>> _byTarget =
            new Dictionary<(string Target, string Key), List<StackInfo>>();
        private readonly Dictionary<string, (StackInfo Stack, string Target)> _byId =
            new Dictionary<string, (StackInfo Stack, string Target)>(StringComparer.Ordinal);

        /// <summary>Ignored when the stack is already full.</summary>
        public void Add(string targetId, StackInfo stack)
        {
            if (stack == null || stack.Count >= stack.Max || _byId.ContainsKey(stack.Id))
                return;
            var key = (targetId, stack.TemplateId);
            List<StackInfo> list;
            if (!_byTarget.TryGetValue(key, out list))
                _byTarget[key] = list = new List<StackInfo>();
            list.Add(stack);
            _byId[stack.Id] = (stack, targetId);
        }

        /// <summary>For each target in the order given, its partial stacks with this key (empty when none).</summary>
        public IReadOnlyList<IReadOnlyList<StackInfo>> For(string stackKey, IReadOnlyList<string> targetIds)
        {
            var result = new List<IReadOnlyList<StackInfo>>(targetIds.Count);
            foreach (var id in targetIds)
            {
                List<StackInfo> list;
                result.Add(_byTarget.TryGetValue((id, stackKey), out list)
                    ? (IReadOnlyList<StackInfo>)list.ToArray()
                    : Array.Empty<StackInfo>());
            }
            return result;
        }

        /// <summary>Updates a stack's count; a stack that reaches its max leaves the index.</summary>
        public void SetCount(string stackId, int count)
        {
            (StackInfo Stack, string Target) entry;
            if (!_byId.TryGetValue(stackId, out entry))
                return;
            entry.Stack.Count = count;
            if (count < entry.Stack.Max)
                return;
            _byTarget[(entry.Target, entry.Stack.TemplateId)].Remove(entry.Stack);
            _byId.Remove(stackId);
        }
    }
}
