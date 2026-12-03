using System.Diagnostics;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor;

// Equality that counts how often it is used: machine-independent evidence of the complexity.
public sealed class Key { public static long Equal, Hash; public int Id; public override bool Equals(object o) { Equal++; return o is Key k && k.Id == Id; } public override int GetHashCode() { Hash++; return Id; } public override string ToString() => "K" + Id; }
public class KRow { public Key Name { get; set; } public double Value { get; set; } }
public sealed class CItem { public static long Equal, Hash; public int Id; public double Value { get; set; } public override bool Equals(object o) { Equal++; return o is CItem k && k.Id == Id; } public override int GetHashCode() { Hash++; return Id; } }

public static class Proof
{
    static BunitContext Ctx() => (BunitContext)typeof(Program).GetMethod("Ctx", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null)!;

    static RenderFragment Series<T>(Type type, List<T> d, string cat, int count, bool labels) => b =>
    {
        for (var s = 0; s < count; s++)
        {
            b.OpenComponent(s * 100, type);
            b.AddAttribute(1, "Data", (IEnumerable<T>)d);
            if (cat != null) b.AddAttribute(2, "CategoryProperty", cat);
            foreach (var prop in type.GetProperties().Where(p => p.Name.EndsWith("Property") && p.Name != "CategoryProperty" && p.PropertyType == typeof(string) && typeof(T).GetProperty(p.Name[..^8]) != null)) b.AddAttribute(3, prop.Name, prop.Name[..^8]);
            if (labels) b.AddAttribute(4, "ChildContent", (RenderFragment)(cb => { cb.OpenComponent<RadzenSeriesDataLabels>(0); cb.AddAttribute(1, "Visible", true); cb.CloseComponent(); }));
            b.CloseComponent();
        }
    };

    public static void Run(string file, string variant, string what)
    {
        using var w = new StreamWriter(file, append: true);
        void Rec(string group, string name, int n, string metric, double v) { w.WriteLine(FormattableString.Invariant($"{variant},{group},{name},{n},{metric},{v:F3}")); w.Flush(); }

        void Measure(string group, string name, int n, int iters, Action<BunitContext> first, Func<BunitContext, Action> second = null)
        {
            for (var i = 0; i < iters; i++)
            {
                using var ctx = Ctx();
                GC.Collect(); GC.WaitForPendingFinalizers();
                Action act = second != null ? second(ctx) : () => first(ctx);
                var a = GC.GetTotalAllocatedBytes(true); var sw = Stopwatch.StartNew();
                act();
                var ms = sw.Elapsed.TotalMilliseconds;
                Rec(group, name, n, "ms", ms); Rec(group, name, n, "alloc_mb", (GC.GetTotalAllocatedBytes(true) - a) / 1048576.0);
            }
        }

        if (what == "real")
        {
            foreach (var (nm, t) in new[] { ("StackedColumn", typeof(RadzenStackedColumnSeries<CRow>)), ("FullStackedArea", typeof(RadzenFullStackedAreaSeries<CRow>)), ("Column", typeof(RadzenColumnSeries<CRow>)), ("Line", typeof(RadzenLineSeries<CRow>)) })
            foreach (var k in new[] { 1, 4 })
            foreach (var n in new[] { 12, 31, 100, 365, 1000 })
            {
                if (n == 1000 && nm == "FullStackedArea" && k == 4) continue;
                var d = ChartSweep.Data(n); var f = Series(t, d, "Name", k, false); var it = n >= 365 ? 5 : 60;
                void Go() { using var c = Ctx(); c.Render<RadzenChart>(p => p.AddChildContent(f)); }
                for (var w2 = 0; w2 < 2; w2++) { for (var i = 0; i < it; i++) Go(); Thread.Sleep(300); }
                for (var i = 0; i < it; i++) { var sw = Stopwatch.StartNew(); Go(); Rec("real", nm + " x" + k, n, "ms", sw.Elapsed.TotalMilliseconds); }
            }
        }
        else if (what == "steady")
        {
            // Small charts in a settled process: warmed up until tier-1 code is in place, no large charts, no forced GC.
            foreach (var (nm, t, cat, k) in new[] { ("Column x1", typeof(RadzenColumnSeries<CRow>), "Name", 1), ("Candlestick x1", typeof(RadzenCandlestickSeries<CRow>), "Name", 1), ("Line by date x1", typeof(RadzenLineSeries<CRow>), "Date", 1), ("Pie x1", typeof(RadzenPieSeries<CRow>), "Name", 1), ("StackedColumn x2", typeof(RadzenStackedColumnSeries<CRow>), "Name", 2) })
            {
                if (Environment.GetEnvironmentVariable("PROOF_FILTER") is { } q && q != nm) continue;
                foreach (var n in new[] { 5, 12, 50, 100 })
                {
                    var d = ChartSweep.Data(n); var f = Series(t, d, cat, k, false);
                    void Go() { using var c = Ctx(); c.Render<RadzenChart>(p => p.AddChildContent(f)); }
                    for (var w2 = 0; w2 < 4; w2++) { for (var i = 0; i < 250; i++) Go(); Thread.Sleep(400); }
                    for (var i = 0; i < 400; i++) { var sw = Stopwatch.StartNew(); Go(); Rec("steady", nm, n, "ms", sw.Elapsed.TotalMilliseconds); }
                }
            }
        }
        else if (what == "alloc")
        {
            foreach (var (nm, t, cat) in new[] { ("Line by date x1", typeof(RadzenLineSeries<CRow>), "Date"), ("Line x1", typeof(RadzenLineSeries<CRow>), "Name"), ("Column x1", typeof(RadzenColumnSeries<CRow>), "Name"), ("Candlestick x1", typeof(RadzenCandlestickSeries<CRow>), "Name"), ("FullStackedArea x2", typeof(RadzenFullStackedAreaSeries<CRow>), "Name") })
            { var k = nm.EndsWith("x2") ? 2 : 1; { var d0 = ChartSweep.Data(12); for (var i = 0; i < 5; i++) { using var c = Ctx(); c.Render<RadzenChart>(p => p.AddChildContent(Series(t, d0, cat, k, false))); } }
              foreach (var n in new[] { 12, 100, 1000 }) { var d = ChartSweep.Data(n); Measure("alloc", nm, n, 7, c => c.Render<RadzenChart>(p => p.AddChildContent(Series(t, d, cat, k, false)))); } }
            foreach (var n in new[] { 20, 400, 4000 }) { var s = TreeSweep.Scenarios().First(x => x.Name == "flat plain"); Measure("alloc", "Tree flat plain", n, 7, c => s.Run(c, n)); }
        }
        else if (what == "chart")
        {
            var all = new (string Name, Type T, string Cat, int Count, bool Labels, int[] Sizes)[]
            {
                ("FullStackedArea x2", typeof(RadzenFullStackedAreaSeries<CRow>), "Name", 2, false, new[]{250,500,1000,2000}),
                ("StackedColumn x2", typeof(RadzenStackedColumnSeries<CRow>), "Name", 2, false, new[]{250,500,1000,2000}),
                ("FullStackedColumn labels x2", typeof(RadzenFullStackedColumnSeries<CRow>), "Name", 2, true, new[]{250,500,1000}),
                ("StackedLine x2", typeof(RadzenStackedLineSeries<CRow>), "Name", 2, false, new[]{250,500,1000,2000}),
                ("StackedBar x2", typeof(RadzenStackedBarSeries<CRow>), "Name", 2, false, new[]{250,500,1000,2000}),
                ("Line x2", typeof(RadzenLineSeries<CRow>), "Name", 2, false, new[]{2000,4000,8000,16000}),
                ("Column x1", typeof(RadzenColumnSeries<CRow>), "Name", 1, false, new[]{1000,2000,4000,8000}),
                ("Pie x1", typeof(RadzenPieSeries<CRow>), "Name", 1, false, new[]{1000,2000,4000}),
                ("Candlestick x1", typeof(RadzenCandlestickSeries<CRow>), "Name", 1, false, new[]{1000,2000,4000}),
                ("Line by date x1", typeof(RadzenLineSeries<CRow>), "Date", 1, false, new[]{2000,8000,16000}),
                ("Line few categories x1", typeof(RadzenLineSeries<CRow>), "Group", 1, false, new[]{2000,8000}),
            };
            if (Environment.GetEnvironmentVariable("PROOF_FILTER") is { } pf) all = all.Where(a => pf.Split(';').Any(a.Name.StartsWith)).ToArray();
            foreach (var s in all) { var d = ChartSweep.Data(50); for (var i = 0; i < int.Parse(Environment.GetEnvironmentVariable("PROOF_WARM") ?? "30"); i++) { using var c = Ctx(); c.Render<RadzenChart>(p => p.AddChildContent(Series(s.T, d, s.Cat, s.Count, s.Labels))); } }
            foreach (var s in all)
            {
                foreach (var n in s.Sizes) { var d = ChartSweep.Data(n); Measure("large", s.Name, n, n >= 1000 ? 3 : 5, c => c.Render<RadzenChart>(p => p.AddChildContent(Series(s.T, d, s.Cat, s.Count, s.Labels)))); }
                // Regression guard: ordinary charts must not become slower.
                foreach (var n in new[] { 5, 12, 50, 100 }) { var d = ChartSweep.Data(n); Measure("small", s.Name, n, 25, c => c.Render<RadzenChart>(p => p.AddChildContent(Series(s.T, d, s.Cat, s.Count, s.Labels)))); }
            }
            foreach (var n in Environment.GetEnvironmentVariable("PROOF_FILTER") != null ? new int[0] : new[] { 250, 500, 1000 })
            {
                var d = ChartSweep.Data(n); var f = Series(typeof(RadzenFullStackedAreaSeries<CRow>), d, "Name", 2, false);
                Measure("rerender", "FullStackedArea x2 parent re-render", n, 3, null, c => { var ch = c.Render<RadzenChart>(p => p.AddChildContent(f)); return () => ch.Render(p => p.AddChildContent(f)); });
            }
        }
        else if (what == "count")
        {
            foreach (var (name, t, n2) in new[] { ("Line", typeof(RadzenLineSeries<KRow>), 1), ("FullStackedArea", typeof(RadzenFullStackedAreaSeries<KRow>), 2), ("StackedColumn", typeof(RadzenStackedColumnSeries<KRow>), 2) })
            foreach (var n in new[] { 125, 250, 500, 1000 })
            {
                var d = Enumerable.Range(0, n).Select(i => new KRow { Name = new Key { Id = i }, Value = 1 + i % 37 }).ToList();
                Key.Equal = Key.Hash = 0; using var c = Ctx();
                c.Render<RadzenChart>(p => p.AddChildContent(Series(t, d, "Name", n2, false)));
                Rec("count", name + " categories x" + n2, n, "equals", Key.Equal); Rec("count", name + " categories x" + n2, n, "hash", Key.Hash);
            }
            foreach (var (name, t) in new[] { ("Line", typeof(RadzenLineSeries<CItem>)), ("Pie", typeof(RadzenPieSeries<CItem>)) })
            foreach (var n in new[] { 125, 250, 500, 1000 })
            {
                var d = Enumerable.Range(0, n).Select(i => new CItem { Id = i, Value = 1 + i % 37 }).ToList();
                CItem.Equal = CItem.Hash = 0; using var c = Ctx();
                c.Render<RadzenChart>(p => p.AddChildContent(Series(t, d, null, 1, false)));
                Rec("count", name + " items (no CategoryProperty)", n, "equals", CItem.Equal); Rec("count", name + " items (no CategoryProperty)", n, "hash", CItem.Hash);
            }
        }
        else if (what == "tree")
        {
            var sc = TreeSweep.Scenarios().Where(s => s.Name is "flat plain" or "deep plain" or "flat checkboxes half checked" or "flat Template").ToList();
            foreach (var s in sc) for (var i = 0; i < 20; i++) { using var c = Ctx(); s.Run(c, 60); }
            foreach (var s in sc)
            {
                foreach (var n in new[] { 4000, 8000, 16000, 32000 }) Measure("large", "Tree " + s.Name, n, 3, c => s.Run(c, n));
                foreach (var n in new[] { 20, 100, 400 }) Measure("small", "Tree " + s.Name, n, 25, c => s.Run(c, n));
            }
        }
    }
}
