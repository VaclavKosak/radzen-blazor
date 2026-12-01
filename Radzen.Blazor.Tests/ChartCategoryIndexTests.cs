using System.Collections.Generic;
using System.Linq;
using Bunit;
using Xunit;
using static Radzen.Blazor.Tests.ChartTestHelper;

namespace Radzen.Blazor.Tests
{
    // The category of each point used to be found with IList.IndexOf, which made a series with n distinct
    // categories O(n²). These tests pin the lookup tables that replace it to the IndexOf results.
    public class ChartCategoryIndexTests
    {
        record Point(string Name, double Value);

        [Fact]
        public void FirstIndexMap_MatchesIndexOf_WithDuplicatesAndNull()
        {
            var list = new List<object> { "a", "b", null, "a", 1, null, 1L, "c" };
            var map = new FirstIndexMap<object>(list);

            foreach (var value in list.Concat(new object[] { "missing", 2, 1.0 }))
            {
                Assert.Equal(list.IndexOf(value), map.IndexOf(value));
                Assert.Equal(list.Contains(value), map.Contains(value));
            }
        }

        [Fact]
        public void FirstIndexMap_Add_KeepsTheFirstIndex()
        {
            var map = new FirstIndexMap<object>(new List<object> { "a" });

            map.Add("a", 5);
            map.Add("b", 3);
            map.Add("b", 1);
            map.Add(null, 4);
            map.Add(null, 2);

            Assert.Equal(0, map.IndexOf("a"));
            Assert.Equal(3, map.IndexOf("b"));
            Assert.Equal(4, map.IndexOf(null));
        }

        [Fact]
        public void OrdinalScale_IndexOf_MatchesDataIndexOf()
        {
            var data = new List<object> { "x", "y", "x", null, "z" };
            var scale = new OrdinalScale { Data = data };

            foreach (var value in new object[] { "x", "y", "z", null, "w" })
            {
                Assert.Equal(data.IndexOf(value), scale.IndexOf(value));
            }
        }

        [Fact]
        public void OrdinalScale_IndexOf_FollowsNewData()
        {
            var scale = new OrdinalScale { Data = new List<object> { "a", "b" } };

            Assert.Equal(1, scale.IndexOf("b"));

            scale.Data = new List<object> { "b" };
            Assert.Equal(0, scale.IndexOf("b"));
            Assert.Equal(-1, scale.IndexOf("a"));

            scale.Data = null;
            Assert.Equal(-1, scale.IndexOf("b"));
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
