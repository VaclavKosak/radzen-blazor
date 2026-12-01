using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace Radzen.Blazor
{
    /// <summary>
    /// Answers <c>list.IndexOf(value)</c> in O(1) by mapping each value to the index of its first occurrence.
    /// It is a snapshot of the list: callers rebuild it when the list may have changed.
    /// Falls back to <see cref="IList{T}.IndexOf(T)"/> whenever a dictionary could disagree with it: for list types
    /// that may implement IndexOf differently, and for values whose equality is not matched by their hash code.
    /// Immutable after construction.
    /// </summary>
    internal sealed class FirstIndexMap<T>
    {
        // EqualityComparer<T>.Default is what both List<T>.IndexOf and Dictionary<T, int> use. When T implements
        // IEquatable<T> it compares through that, so GetHashCode must be overridden as well.
        static readonly bool comparerHashesReliably = ComparerHashesReliably();

        // Value types and sealed types: every non-null value has exactly type T, so one check covers all values.
        static readonly bool exactType = typeof(T).IsValueType || typeof(T).IsSealed;

        readonly IList<T> list;
        readonly int count;
#pragma warning disable CS8714 // Null values never reach the dictionary; they are tracked in nullIndex.
        readonly Dictionary<T, int>? indexes;
#pragma warning restore CS8714
        readonly int nullIndex = -1;
        readonly Type? commonType;

        public FirstIndexMap(IList<T> list)
        {
            this.list = list;
            count = list.Count;

            var type = list.GetType();

            if (!comparerHashesReliably || (type != typeof(List<T>) && type != typeof(T[]) && type != typeof(ObservableCollection<T>)))
            {
                return;
            }

            if (exactType && !SelectionEquality.HashesReliably(Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)))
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

                    continue;
                }

                if (!exactType)
                {
                    var valueType = value.GetType();

                    if (valueType != commonType)
                    {
                        if (!SelectionEquality.HashesReliably(valueType))
                        {
                            return;
                        }

                        commonType ??= valueType;
                    }
                }

                map.TryAdd(value, i);
            }

            indexes = map;
        }

        /// <summary>
        /// True when this map was built from <paramref name="other"/> and it still has the same number of items.
        /// </summary>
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

            if (!exactType)
            {
                var valueType = value.GetType();

                if (valueType != commonType && !SelectionEquality.HashesReliably(valueType))
                {
                    return list.IndexOf(value);
                }
            }

            return indexes.TryGetValue(value, out var index) ? index : -1;
        }

        [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2070, Justification = TrimMessages.EqualityOverridesPreserved)]
        [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2090, Justification = TrimMessages.EqualityOverridesPreserved)]
        static bool ComparerHashesReliably()
        {
            var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

            if (type.IsPrimitive || type.IsEnum || type == typeof(string))
            {
                return true;
            }

            var equatable = false;

            foreach (var contract in type.GetInterfaces())
            {
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEquatable<>) && contract.GenericTypeArguments[0] == type)
                {
                    equatable = true;
                    break;
                }
            }

            if (!equatable)
            {
                return true;
            }

            var hashCode = type.GetMethod(nameof(GetHashCode), Type.EmptyTypes);

            return hashCode != null && hashCode.DeclaringType != typeof(object) && hashCode.DeclaringType != typeof(ValueType);
        }
    }
}
