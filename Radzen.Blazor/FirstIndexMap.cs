using System.Collections.Generic;

namespace Radzen.Blazor
{
    /// <summary>
    /// Maps each value of a list to the index of its first occurrence, so repeated lookups cost O(1)
    /// instead of the O(n) of <see cref="IList{T}.IndexOf(T)"/>. Uses the same default equality as
    /// <see cref="List{T}.IndexOf(T)"/> and supports null values.
    /// </summary>
#pragma warning disable CS8714 // Null values never reach the dictionary; they are tracked in nullIndex.
    internal sealed class FirstIndexMap<T>
    {
        readonly Dictionary<T, int> indexes;
        int nullIndex = -1;

        public FirstIndexMap(IList<T> list)
        {
            indexes = new Dictionary<T, int>(list.Count);
#pragma warning restore CS8714

            for (var i = 0; i < list.Count; i++)
            {
                Add(list[i], i);
            }
        }

        public int IndexOf(T value)
        {
            if (value is null)
            {
                return nullIndex;
            }

            return indexes.TryGetValue(value, out var index) ? index : -1;
        }

        public bool Contains(T value) => IndexOf(value) >= 0;

        /// <summary>
        /// Records <paramref name="index"/> for <paramref name="value"/> unless the value already has an index.
        /// </summary>
        public void Add(T value, int index)
        {
            if (value is null)
            {
                if (nullIndex < 0)
                {
                    nullIndex = index;
                }
            }
            else
            {
                indexes.TryAdd(value, index);
            }
        }
    }
}
