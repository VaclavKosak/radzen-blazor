using System.Collections.Generic;
using System.Linq;
using Bunit;
using Radzen.Blazor.Rendering;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class OrdinalScaleTests
    {
        // Compares the first category on every list search, so the count shows whether the list was searched.
        class SearchProbe
        {
            public int Searches { get; private set; }
            public override bool Equals(object obj) { Searches++; return ReferenceEquals(this, obj); }
            public override int GetHashCode() => 1;
        }

        [Fact]
        public void IndexOf_MatchesDataIndexOf()
        {
            var data = new List<object> { "b", "a", null, "b", 1, "", "A", 1L, "a" };
            var scale = new OrdinalScale { Data = data };

            foreach (var category in new object[] { "a", "b", "A", "", "missing", null, 1, 1L, 2 })
            {
                Assert.Equal(data.IndexOf(category), scale.IndexOf(category));
            }
        }

        [Fact]
        public void IndexOf_FollowsNewData()
        {
            var scale = new OrdinalScale { Data = new List<object> { "a", "b" } };
            Assert.Equal(1, scale.IndexOf("b"));

            scale.Data = new List<object> { "b", "a" };
            Assert.Equal(0, scale.IndexOf("b"));

            scale.Data = null;
            Assert.Equal(-1, scale.IndexOf("b"));
        }

        [Fact]
        public void IndexOf_DoesNotSearchTheListForStrings()
        {
            var probe = new SearchProbe();
            var scale = new OrdinalScale { Data = new List<object> { probe, "a", "b" } };

            for (var i = 0; i < 100; i++)
            {
                Assert.Equal(2, scale.IndexOf("b"));
            }

            Assert.Equal(0, probe.Searches);
        }

        record Item(string Name, double Value);

        [Fact]
        public void StackedSeries_WithDifferentCategories_UseThePositionInTheSharedScale()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Setup<Rect>("Radzen.createChart", _ => true).SetResult(new Rect { Left = 0, Top = 0, Width = 400, Height = 200 });
            ctx.Services.AddRadzenComponents();

            var first = new[] { new Item("a", 1), new Item("b", 2), new Item("a", 3) };
            var second = new[] { new Item("c", 4), new Item("b", 5) };

            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .AddChildContent<RadzenStackedColumnSeries<Item>>(s => s.Add(x => x.Data, first).Add(x => x.CategoryProperty, "Name").Add(x => x.ValueProperty, "Value"))
                .AddChildContent<RadzenStackedColumnSeries<Item>>(s => s.Add(x => x.Data, second).Add(x => x.CategoryProperty, "Name").Add(x => x.ValueProperty, "Value")));

            var scale = Assert.IsType<OrdinalScale>(chart.Instance.CategoryScale);
            var series = chart.FindComponents<RadzenStackedColumnSeries<Item>>().Select(s => s.Instance).ToList();

            foreach (var (current, items) in new[] { (series[0], first), (series[1], second) })
            {
                Assert.Equal(items.Select(i => (double)scale.Data.IndexOf(i.Name)), items.Select(current.Category(scale)));
            }
        }
    }
}
