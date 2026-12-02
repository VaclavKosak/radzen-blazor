using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Xunit;
using static Radzen.Blazor.Tests.ChartTestHelper;

namespace Radzen.Blazor.Tests
{
    // Every point used to find its category and its own index with IList.IndexOf, which made a series with n
    // points O(n²) (O(n³) for the full stacked series). These tests pin the lookup tables that replace IndexOf
    // to the results IndexOf gave.
    public class ChartCategoryIndexTests
    {
        record Point(string Name, double Value);

#pragma warning disable CS0659 // Equals without GetHashCode is the case under test.
        sealed class EqualsOnly
        {
            public EqualsOnly(int key) => Key = key;
            public int Key { get; }
            public override bool Equals(object obj) => obj is EqualsOnly other && other.Key == Key;
        }
#pragma warning restore CS0659

        // An IList whose IndexOf is not the default one: the map must defer to it.
        sealed class LastIndexList<T> : IList<T>
        {
            readonly List<T> items;
            public LastIndexList(IEnumerable<T> items) => this.items = items.ToList();
            public int IndexOf(T item) => items.LastIndexOf(item);
            public T this[int index] { get => items[index]; set => items[index] = value; }
            public int Count => items.Count;
            public bool IsReadOnly => false;
            public void Add(T item) => items.Add(item);
            public void Clear() => items.Clear();
            public bool Contains(T item) => items.Contains(item);
            public void CopyTo(T[] array, int arrayIndex) => items.CopyTo(array, arrayIndex);
            public IEnumerator<T> GetEnumerator() => items.GetEnumerator();
            public void Insert(int index, T item) => items.Insert(index, item);
            public bool Remove(T item) => items.Remove(item);
            public void RemoveAt(int index) => items.RemoveAt(index);
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        static readonly object[] Probes = { "a", "b", "c", "missing", null, 1, 1L, 1.0, double.NaN, new Point("p", 1), new Point("q", 2) };

        static void AssertSameAsIndexOf<T>(IList<T> list, IEnumerable<T> probes)
        {
            var map = new FirstIndexMap<T>(list);

            foreach (var probe in probes)
            {
                Assert.Equal(list.IndexOf(probe), map.IndexOf(probe));
            }
        }

        [Fact]
        public void FirstIndexMap_MatchesIndexOf_ForListArrayAndCollection()
        {
            var values = new List<object> { "a", "b", null, "a", 1, null, 1L, double.NaN, new Point("p", 1), new Point("p", 1), "c" };

            AssertSameAsIndexOf(values, Probes);
            AssertSameAsIndexOf(values.ToArray(), Probes);
            AssertSameAsIndexOf(new ObservableCollection<object>(values), Probes);
        }

        [Fact]
        public void FirstIndexMap_UsesIndexOf_WhenEqualsIsOverriddenWithoutGetHashCode()
        {
            var values = new List<object> { "a", new EqualsOnly(1), new EqualsOnly(2) };

            AssertSameAsIndexOf(values, new object[] { "a", new EqualsOnly(1), new EqualsOnly(2), new EqualsOnly(3) });

            // Every value has the same unreliable type.
            AssertSameAsIndexOf(new List<object> { new EqualsOnly(1), new EqualsOnly(2) }, new object[] { new EqualsOnly(2), new EqualsOnly(3) });

            // Only the probe has an unreliable hash.
            AssertSameAsIndexOf(new List<object> { "a", "b" }, new object[] { new EqualsOnly(1), "b" });
        }

        [Fact]
        public void FirstIndexMap_UsesTheListsOwnIndexOf_ForOtherLists()
        {
            AssertSameAsIndexOf(new LastIndexList<object>(new object[] { "a", "b", "a" }), new object[] { "a", "b", "c" });
        }

        [Fact]
        public void FirstIndexMap_IsFor_TracksTheListAndItsCount()
        {
            var list = new List<object> { "a" };
            var map = new FirstIndexMap<object>(list);

            Assert.True(map.IsFor(list));
            Assert.False(map.IsFor(new List<object> { "a" }));

            list.Add("b");
            Assert.False(map.IsFor(list));
        }

        [Fact]
        public void OrdinalScale_IndexOf_MatchesDataIndexOf_AndFollowsNewData()
        {
            var data = new List<object> { "x", "y", "x", null, "z" };
            var scale = new OrdinalScale { Data = data };

            foreach (var value in new object[] { "x", "y", "z", null, "w" })
            {
                Assert.Equal(data.IndexOf(value), scale.IndexOf(value));
            }

            scale.Data = new List<object> { "y" };
            Assert.Equal(0, scale.IndexOf("y"));
            Assert.Equal(-1, scale.IndexOf("x"));

            scale.Data = null;
            Assert.Equal(-1, scale.IndexOf("y"));
        }

        // The category merge as it was written before, kept here as the reference.
        static IList<object> MergeByInsert(IList<object> data, IList<object> previous)
        {
            data = data.ToList();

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

        [Fact]
        public void MergeCategories_MatchesInsertMerge_OnRandomCategories()
        {
            var random = new Random(2026);

            for (var run = 0; run < 2000; run++)
            {
                List<object> Draw() => Enumerable.Range(0, random.Next(0, 12))
                    .Select(_ => random.Next(8) == 0 ? null : (object)("c" + random.Next(0, 10))).ToList();

                var data = Draw();
                var previous = Draw();

                var expected = MergeByInsert(data, previous);
                var actual = OrdinalScale.MergeCategories(data.ToList(), previous);

                Assert.Equal(expected, actual);
            }
        }

        [Fact]
        public void MergeCategories_MatchesInsertMerge_ForDisjointAndEqualsOnlyCategories()
        {
            var first = Enumerable.Range(0, 50).Select(i => (object)("A" + i)).ToList();
            var second = Enumerable.Range(0, 30).Select(i => (object)("B" + i)).ToList();

            Assert.Equal(MergeByInsert(second, first), OrdinalScale.MergeCategories(second.ToList(), first));
            Assert.Equal(MergeByInsert(first, second), OrdinalScale.MergeCategories(first.ToList(), second));

            var equalsOnly = new List<object> { new EqualsOnly(1), new EqualsOnly(2) };
            var other = new List<object> { new EqualsOnly(2), new EqualsOnly(3) };

            Assert.Equal(MergeByInsert(other, equalsOnly), OrdinalScale.MergeCategories(other.ToList(), equalsOnly));
        }

        [Fact]
        public void Category_WithoutCategoryProperty_IsTheFirstIndexOfAnEqualItem()
        {
            using var ctx = CreateChartContext();

            // Records compare by value, so IndexOf returns the first equal item for the duplicate.
            var data = new List<Point> { new("a", 1), new("b", 2), new("a", 1), new("c", 3) };

            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, data)));

            var series = chart.FindComponent<RadzenLineSeries<Point>>().Instance;
            var category = series.Category(chart.Instance.CategoryScale);

            Assert.Equal(new double[] { 0, 1, 0, 3 }, data.Select(category).ToArray());
            Assert.Equal(new[] { 0, 1, 0, 3 }, data.Select(series.ItemIndex).ToArray());
        }

        [Fact]
        public async Task ItemIndex_FollowsDataChangesAndReload()
        {
            using var ctx = CreateChartContext();

            var data = new List<Point> { new("a", 1), new("b", 2) };

            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, data)));

            var series = chart.FindComponent<RadzenLineSeries<Point>>().Instance;
            Assert.Equal(1, series.ItemIndex(new("b", 2)));

            // Same list, item replaced in place: Reload is the documented way to pick that up.
            data[1] = new("c", 3);
            await chart.InvokeAsync(chart.Instance.Reload);
            Assert.Equal(1, series.ItemIndex(new("c", 3)));
            Assert.Equal(-1, series.ItemIndex(new("b", 2)));

            // Same list, item added.
            data.Add(new("d", 4));
            Assert.Equal(2, series.ItemIndex(new("d", 4)));

            // A new list from the parent.
            chart.SetParametersAndRender(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, new List<Point> { new("d", 4) })));
            Assert.Equal(0, chart.FindComponent<RadzenLineSeries<Point>>().Instance.ItemIndex(new("d", 4)));
        }

        [Fact]
        public void ItemIndex_FollowsInPlaceReplacement_OnParentRenderWithoutReload()
        {
            using var ctx = CreateChartContext();

            var data = new List<Point> { new("a", 1), new("b", 2), new("c", 3) };
            var fills = new[] { "red", "green", "blue" };

            void Render(IRenderedComponent<RadzenChart> chart) => chart.SetParametersAndRender(p => p
                .AddChildContent<RadzenPieSeries<Point>>(s => s
                    .Add(x => x.CategoryProperty, nameof(Point.Name))
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Fills, fills)
                    .Add(x => x.Data, data)));

            var chart = ctx.RenderComponent<RadzenChart>();
            Render(chart);

            // Same list instance and count: only a parent render tells the series about it, as on master.
            data[1] = new("x", 5);
            data[2] = new("y", 6);
            Render(chart);

            var series = chart.FindComponent<RadzenPieSeries<Point>>().Instance;
            Assert.Equal(1, series.ItemIndex(new("x", 5)));
            Assert.Equal(2, series.ItemIndex(new("y", 6)));
            Assert.Contains("fill: green", chart.Markup);
            Assert.Contains("fill: blue", chart.Markup);
        }

        [Fact]
        public void ItemIndex_IsLive_EvenWithoutAnyRender()
        {
            using var ctx = CreateChartContext();

            var data = new List<Point> { new("a", 1), new("b", 2), new("c", 3) };

            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, data)));

            var series = chart.FindComponent<RadzenLineSeries<Point>>().Instance;
            Assert.Equal(1, series.ItemIndex(new("b", 2)));

            (data[0], data[1]) = (data[1], data[0]);

            Assert.Equal(0, series.ItemIndex(new("b", 2)));
            Assert.Equal(1, series.ItemIndex(new("a", 1)));
        }

        // An equal item placed before the cached one: the cached position still holds an equal item, so only dropping
        // the cache finds the new first index.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ItemIndex_IsTheFirstIndex_WhenAnEqualItemIsPlacedBefore(bool reload)
        {
            using var ctx = CreateChartContext();

            var data = new List<Point> { new("a", 1), new("b", 2), new("c", 3) };

            void Render(IRenderedComponent<RadzenChart> chart) => chart.SetParametersAndRender(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, data)));

            var chart = ctx.RenderComponent<RadzenChart>();
            Render(chart);

            var series = chart.FindComponent<RadzenLineSeries<Point>>().Instance;
            Assert.Equal(2, series.ItemIndex(new("c", 3)));

            data[0] = new("c", 3);

            if (reload)
            {
                // Only the cache drop in Reload is under test, not a parameter set that may follow it.
                await chart.InvokeAsync(((IChartSeriesDataCache)series).Invalidate);
            }
            else
            {
                Render(chart);
            }

            Assert.Equal(0, series.ItemIndex(new("c", 3)));
        }

        // IEquatable<T> without overriding GetHashCode: EqualityComparer<T>.Default compares with IEquatable but
        // hashes by reference, so only IndexOf finds equal instances.
        sealed class EquatableOnly : IEquatable<EquatableOnly>
        {
            public EquatableOnly(int key) => Key = key;
            public int Key { get; }
            public bool Equals(EquatableOnly other) => other != null && other.Key == Key;
        }

        [Fact]
        public void FirstIndexMap_UsesIndexOf_ForIEquatableWithoutGetHashCode()
        {
            var list = new List<EquatableOnly> { new(1), new(2), new(1) };

            AssertSameAsIndexOf(list, new[] { new EquatableOnly(1), new EquatableOnly(2), new EquatableOnly(3) });
        }

        [Fact]
        public void FirstIndexMap_UsesTheWrappedIndexOf_ForCollectionOverAnotherList()
        {
            var wrapped = new Collection<object>(new LastIndexList<object>(new object[] { "a", "b", "a" }));

            AssertSameAsIndexOf(wrapped, new object[] { "a", "b", "c" });
        }

        [Fact]
        public void FirstIndexMap_MatchesIndexOf_ForValueTypes()
        {
            AssertSameAsIndexOf(new List<int> { 5, 3, 5, 7 }, new[] { 5, 3, 7, 9 });
            AssertSameAsIndexOf(new List<int?> { null, 3, null, 7 }, new int?[] { null, 3, 7, 9 });
            AssertSameAsIndexOf(new List<double> { double.NaN, 0.0, -0.0, 1 }, new[] { double.NaN, 0.0, -0.0, 1, 2 });
        }

        [Fact]
        public void Category_WithStringCategories_IsTheIndexInTheMergedScale()
        {
            using var ctx = CreateChartContext();

            var first = new List<Point> { new("A", 1), new("B", 2), new("C", 3) };
            var second = new List<Point> { new("B", 4), new("D", 5), new("B", 6) };

            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.CategoryProperty, nameof(Point.Name))
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, first))
                .AddChildContent<RadzenLineSeries<Point>>(s => s
                    .Add(x => x.CategoryProperty, nameof(Point.Name))
                    .Add(x => x.ValueProperty, nameof(Point.Value))
                    .Add(x => x.Data, second)));

            var scale = Assert.IsType<OrdinalScale>(chart.Instance.CategoryScale);

            // The second series keeps its own categories and gets the first series' missing ones inserted at
            // their index there.
            Assert.Equal(new object[] { "A", "B", "C", "D", "B" }, scale.Data);

            var series = chart.FindComponents<RadzenLineSeries<Point>>().Select(c => c.Instance).ToList();

            Assert.Equal(new double[] { 0, 1, 2 }, first.Select(series[0].Category(scale)).ToArray());
            Assert.Equal(new double[] { 1, 3, 1 }, second.Select(series[1].Category(scale)).ToArray());
        }
    }
}
