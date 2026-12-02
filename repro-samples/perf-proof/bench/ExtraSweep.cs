using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor;

public class MRow { public string Name { get; set; } public double Value { get; set; } public double Min { get; set; } public double Max { get; set; } public double Low { get; set; } public double High { get; set; } public double Open { get; set; } public double Close { get; set; } public double Intensity { get; set; } public double Size { get; set; } public double Target { get; set; } public bool Summary { get; set; } public DateTime Date { get; set; } public double Num { get; set; } }

// Parity scenarios the first sweep did not have: series with different categories, data changed in place, and the range navigator in its real host.
public static class ExtraSweep
{
    static MRow R(int i) { var v = 10 + i * 7 % 37; return new MRow { Name = "N" + i, Value = v, Min = v - 5, Max = v + 5, Low = v - 4, High = v + 6, Open = v - 1, Close = v + 1, Intensity = i % 13, Size = 1 + i % 5, Target = v + 2, Date = new DateTime(2020, 1, 1).AddDays(i), Num = i }; }
    static List<MRow> Rows(IEnumerable<int> ids) => ids.Select(R).ToList();

    static RenderFragment Series(Type type, string cat, Dictionary<string, object> extra, params IEnumerable<MRow>[] data) => b =>
    {
        for (var s = 0; s < data.Length; s++)
        {
            b.OpenComponent(s * 100, type);
            b.AddAttribute(1, "Data", data[s]);
            foreach (var p in type.GetProperties().Where(p => p.Name.EndsWith("Property") && p.PropertyType == typeof(string) && p.GetCustomAttribute<ParameterAttribute>() != null))
            {
                var target = p.Name == "CategoryProperty" ? cat : p.Name[..^8];
                if (target != null && typeof(MRow).GetProperty(target) != null) b.AddAttribute(2, p.Name, target);
            }
            foreach (var (k, v) in extra) if (type.GetProperty(k) != null) b.AddAttribute(3, k, v);
            b.CloseComponent();
        }
    };

    public static IEnumerable<(string Name, Action<BunitContext, int> Run)> Scenarios()
    {
        var none = new Dictionary<string, object>();
        var fills = new Dictionary<string, object> { ["Fills"] = new[] { "red", "green", "blue", "gold", "teal" }, ["Strokes"] = new[] { "black", "navy", "brown" } };
        var types = typeof(RadzenChart).Assembly.GetTypes().Where(t => t.IsGenericTypeDefinition && t.Name.StartsWith("Radzen") && t.Name.Contains("Series") && !t.Name.Contains("Spider") && !t.Name.Contains("RangeNavigator")
            && typeof(IComponent).IsAssignableFrom(t) && t.GetProperty("ValueProperty") != null && t.GetGenericArguments().Length == 1 && !t.IsAbstract).OrderBy(t => t.Name);
        foreach (var open in types)
        {
            var type = open.MakeGenericType(typeof(MRow)); var nm = open.Name.Split('`')[0][6..];
            foreach (var cat in new[] { "Name", null })
            {
                var c0 = cat; var tag = $"X {nm} cat={cat ?? "none"} ";
                yield return (tag + "x2 overlapping", (c, n) => Chart(c, Series(type, c0, fills, Rows(Enumerable.Range(0, n)), Rows(Enumerable.Range(n / 2, n)))));
                yield return (tag + "x2 disjoint", (c, n) => Chart(c, Series(type, c0, fills, Rows(Enumerable.Range(0, n)), Rows(Enumerable.Range(n, n)))));
                yield return (tag + "x3 shuffled sparse", (c, n) => { var r = new Random(5); Chart(c, Series(type, c0, none, Enumerable.Range(0, 3).Select(_ => (IEnumerable<MRow>)Rows(Enumerable.Range(0, n * 2).OrderBy(x => r.Next()).Take(n))).ToArray())); });
                yield return (tag + "in place replace + parent render", (c, n) => { var d = Rows(Enumerable.Range(0, n)); var f = Series(type, c0, fills, d); var ch = Chart(c, f); d[n / 3] = R(n + 3); d[n - 1] = R(n + 9); (d[0], d[1]) = (d[1], d[0]); ch.Render(p => p.AddChildContent(f)); });
                yield return (tag + "add remove + Reload", (c, n) => { var d = Rows(Enumerable.Range(0, n)); var ch = Chart(c, Series(type, c0, fills, d)); d.RemoveAt(0); d.Add(R(n + 5)); ch.InvokeAsync(() => ch.Instance.Reload()).Wait(); });
                yield return (tag + "array source", (c, n) => Chart(c, Series(type, c0, fills, Rows(Enumerable.Range(0, n)).ToArray())));
                yield return (tag + "repeated reference", (c, n) => { var d = Rows(Enumerable.Range(0, n)); d.Add(d[1]); d.Insert(2, d[n - 1]); Chart(c, Series(type, c0, fills, d)); });
            }
        }
        var nav = typeof(RadzenRangeNavigatorLineSeries<MRow>);
        foreach (var cat in new[] { "Name", "Date", "Num", null })
            foreach (var mode in new[] { "x1", "x2 same", "x2 overlapping", "x2 disjoint", "x3 shuffled", "smooth fill", "tooltip axis labels", "in place + render" })
            {
                var c0 = cat; var m = mode;
                yield return ($"Nav cat={cat ?? "none"} {mode}", (c, n) =>
                {
                    var r = new Random(7); var a = Rows(Enumerable.Range(0, n));
                    IEnumerable<MRow>[] d = m switch { "x2 same" => new[] { a, a }, "x2 overlapping" => new[] { a, Rows(Enumerable.Range(n / 2, n)) }, "x2 disjoint" => new[] { a, Rows(Enumerable.Range(n, n)) }, "x3 shuffled" => new[] { a, Rows(a.Select((x, i) => i).OrderBy(x => r.Next())), Rows(Enumerable.Range(0, 2 * n).OrderBy(x => r.Next()).Take(n)) }, _ => new[] { a } };
                    var extra = m == "smooth fill" ? new Dictionary<string, object> { ["Smooth"] = true, ["Fill"] = "red" } : none;
                    var f = Series(nav, c0, extra, d); var full = m.StartsWith("tooltip");
                    var t = c.Render<RadzenRangeNavigator>(p => p.Add(x => x.Start, 0.2).Add(x => x.End, 0.7).Add(x => x.ShowTooltip, full).Add(x => x.ShowAxis, full).Add(x => x.ShowHandleLabels, full).AddChildContent(f));
                    if (m.StartsWith("in place")) { a[2] = R(n + 4); t.Render(p => p.Add(x => x.Start, 0.3).AddChildContent(f)); }
                    Snapshot.Last = () => t.Markup;
                });
            }
    }

    static IRenderedComponent<RadzenChart> Chart(BunitContext c, RenderFragment f)
    {
        var ch = c.Render<RadzenChart>(p => p.AddChildContent(f));
        Snapshot.Last = () => ch.Markup;
        return ch;
    }
}
