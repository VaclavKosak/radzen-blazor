using System;
using System.Linq;
using System.Collections.Generic;

namespace Radzen.Blazor
{
    internal class OrdinalScale : LinearScale
    {
        IList<object>? data;
        FirstIndexMap<object>? dataIndexes;

        /// <summary>
        /// The categories. Series build a new list for every scale and do not change it after assigning it here.
        /// </summary>
        public IList<object>? Data
        {
            get => data;
            set
            {
                data = value;
                dataIndexes = null;
            }
        }

        /// <summary>
        /// Same result as <c>Data.IndexOf(value)</c>, but O(1) after the first call, so mapping every point of a
        /// series to its category is O(n) instead of O(n²).
        /// </summary>
        internal int IndexOf(object? value)
        {
            var categories = data;

            if (categories == null)
            {
                return -1;
            }

            var indexes = dataIndexes;

            if (indexes == null || !indexes.IsFor(categories))
            {
                dataIndexes = indexes = new FirstIndexMap<object>(categories);
            }

            return indexes.IndexOf(value!);
        }

        /// <summary>
        /// Adds the categories of <paramref name="previous"/> that <paramref name="data"/> does not have, each at
        /// its index in <paramref name="previous"/> or at the end when <paramref name="data"/> is shorter. This is
        /// how a series merges its categories into the scale built by the series before it.
        /// </summary>
        internal static IList<object> MergeCategories(IList<object> data, IList<object> previous)
        {
            if (!HashReliably(data) || !HashReliably(previous))
            {
                // Values that override Equals without GetHashCode: keep the list scan.
                foreach (var item in previous)
                {
                    if (!data.Contains(item))
                    {
                        var index = previous.IndexOf(item);

                        if (index <= data.Count)
                        {
                            data.Insert(index, item);
                        }
                        else
                        {
                            data.Add(item);
                        }
                    }
                }

                return data;
            }

            var seen = new HashSet<object?>(data);
            List<(int Index, object Item)>? missing = null;

            for (var i = 0; i < previous.Count; i++)
            {
                // The first occurrence of a category in previous is its IndexOf, so i is the insert position.
                if (seen.Add(previous[i]))
                {
                    (missing ??= new()).Add((i, previous[i]));
                }
            }

            if (missing == null)
            {
                return data;
            }

            // Inserting in ascending index order never moves an item inserted before, so each missing category
            // ends up at its index, or after the last item of data when data runs out first.
            var merged = new List<object>(data.Count + missing.Count);
            var next = 0;

            foreach (var (index, item) in missing)
            {
                while (merged.Count < index && next < data.Count)
                {
                    merged.Add(data[next++]);
                }

                merged.Add(item);
            }

            while (next < data.Count)
            {
                merged.Add(data[next++]);
            }

            return merged;
        }

        static bool HashReliably(IList<object> values)
        {
            Type? checkedType = null;

            foreach (var value in values)
            {
                var type = value?.GetType();

                // Categories are usually all of one type, so check each type once.
                if (type != null && type != checkedType)
                {
                    if (!SelectionEquality.HashesReliably(type))
                    {
                        return false;
                    }

                    checkedType = type;
                }
            }

            return true;
        }

        /// <summary>
        /// Controls the space reserved at each end of the axis. <see cref="TickPlacement.Between" />
        /// (the default) centers each category in its band, reserving half a band at each end;
        /// <see cref="TickPlacement.On" /> places categories on the ticks, flush to the plot edges.
        /// </summary>
        public TickPlacement Placement { get; set; } = TickPlacement.Between;

        public override object Value(double value)
        {
            if (Data == null)
            {
                return default!;
            }

            var index = Convert.ToInt32(value);
            if (index < 0 || index >= Data.Count)
            {
                return default!;
            }

            return Data[index];
        }

        public override (double Start, double End, double Step) Ticks(int distance)
        {
            if (IsZoomed)
            {
                return (Input.Start, Input.End, 1);
            }

            var count = Data?.Count ?? 0;

            // A single (or no) category cannot span a range edge-to-edge without collapsing the input
            // to zero width, so keep a symmetric half-band domain in that case.
            if (Placement == TickPlacement.On && count >= 2)
            {
                // Flush: categories sit on the ticks, first/last at the plot edges.
                return (0, count - 1, 1);
            }

            // Between: half a band of slack on each side so categories are centered in their band.
            return (-0.5, Math.Max(count, 1) - 0.5, 1);
        }

        public override IEnumerable<double> TickValues(int distance)
        {
            // Ticks define the domain extent (which may include half-band slack); labels and gridlines
            // always land on the integer category indices regardless of placement.
            var count = Data?.Count ?? 0;

            for (var i = 0; i < count; i++)
            {
                if (!IsZoomed || (i >= Input.Start && i <= Input.End))
                {
                    yield return i;
                }
            }
        }
    }
}