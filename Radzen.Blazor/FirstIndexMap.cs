using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Radzen.Blazor
{
    /// <summary>
    /// Answers <c>list.IndexOf(value)</c> in O(1) by mapping each value to the index of its first occurrence.
    /// Falls back to <see cref="IList{T}.IndexOf(T)"/> whenever a dictionary could disagree with it: for a list
    /// type that may implement its own IndexOf, and for values whose type overrides Equals without GetHashCode.
    /// The list must not change after the map is built; <see cref="IsFor"/> catches added or removed items.
    /// </summary>
    internal sealed class FirstIndexMap<T>
    {
        readonly IList<T> list;
        readonly int count;
#pragma warning disable CS8714 // Null values never reach the dictionary; they are tracked in nullIndex.
        readonly Dictionary<T, int>? indexes;
#pragma warning restore CS8714
        readonly int nullIndex = -1;
        Type? lastType;
        bool lastTypeHashesReliably;

        public FirstIndexMap(IList<T> list)
        {
            this.list = list;
            count = list.Count;

            if (list is not (List<T> or T[] or Collection<T>))
            {
                return;
            }

#pragma warning disable CS8714
            var map = new Dictionary<T, int>(count);
#pragma warning restore CS8714

            for (var i = 0; i < count; i++)
            {
                var value = list[i];

                if (value is null)
                {
                    if (nullIndex < 0)
                    {
                        nullIndex = i;
                    }
                }
                else if (HashesReliably(value))
                {
                    map.TryAdd(value, i);
                }
                else
                {
                    return;
                }
            }

            indexes = map;
        }

        public bool IsFor(IList<T> other) => ReferenceEquals(list, other) && count == other.Count;

        public int IndexOf(T value)
        {
            if (indexes == null)
            {
                return list.IndexOf(value);
            }

            if (value is null)
            {
                return nullIndex;
            }

            if (!HashesReliably(value))
            {
                return list.IndexOf(value);
            }

            return indexes.TryGetValue(value, out var index) ? index : -1;
        }

        bool HashesReliably(T value)
        {
            var type = value!.GetType();

            if (type != lastType)
            {
                lastType = type;
                lastTypeHashesReliably = SelectionEquality.HashesReliably(type);
            }

            return lastTypeHashesReliably;
        }
    }
}
