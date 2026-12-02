using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Radzen.Blazor;

public record CRow(string Name, string Group, DateTime Date, double Num, double Value, double Min, double Max, double Low, double High,
    double Open, double Close, double Intensity, double Size, double Radius, double Median, double Mean, double LowerWhisker,
    double LowerQuartile, double UpperQuartile, double UpperWhisker, double Target, bool Summary, bool Exploded);

public static class ChartSweep
{
    public static List<CRow> Data(int n) => Enumerable.Range(0, n).Select(i =>
    {
        var v = 10 + i % 37;
        return new CRow("N" + i, "G" + (i % Math.Max(1, n / 10)), new DateTime(2020, 1, 1).AddHours(i), i, v, v - 5, v + 5, v - 4, v + 6,
            v - 1, v + 1, i % 13, 1 + i % 5, 1 + i % 3, v, v, v - 6, v - 3, v + 3, v + 6, v + 2, i % 50 == 49, i % 7 == 0);
    }).ToList();

    static readonly string[] skip = { };

    public static IEnumerable<(string Name, Action<BunitContext, int> Run)> Scenarios()
    {
        var types = typeof(RadzenChart).Assembly.GetTypes()
            .Where(t => t.IsGenericTypeDefinition && t.Name.StartsWith("Radzen") && t.Name.Contains("Series") && typeof(IComponent).IsAssignableFrom(t)
                && t.GetProperty("ValueProperty") != null && t.GetGenericArguments().Length == 1 && !t.IsAbstract)
            .OrderBy(t => t.Name).ToList();

        foreach (var open in types)
        {
            var type = open.MakeGenericType(typeof(CRow));
            var short_ = open.Name.Split('`')[0].Replace("Radzen", "").Replace("Series", "");
            foreach (var cat in new[] { "Name", "Group", "Date", "Num", null })
            {
                foreach (var count in new[] { 1, 2 })
                {
                    var c0 = cat; var k = count;
                    yield return ($"{short_} cat={cat ?? "none"} x{count}", (ctx, n) => Render(ctx, type, n, c0, k, null));
                }
            }
            yield return ($"{short_} cat=Name labels", (ctx, n) => Render(ctx, type, n, "Name", 1, "labels"));
            yield return ($"{short_} cat=none labels", (ctx, n) => Render(ctx, type, n, null, 1, "labels"));
            yield return ($"{short_} cat=Name Fills", (ctx, n) => Render(ctx, type, n, "Name", 1, "fills"));
            yield return ($"{short_} cat=Name hover", (ctx, n) => Render(ctx, type, n, "Name", 1, "hover"));
            yield return ($"{short_} cat=none hover", (ctx, n) => Render(ctx, type, n, null, 1, "hover"));
        }
    }

    static void Render(BunitContext ctx, Type type, int n, string cat, int count, string extra)
    {
        var data = Data(n); if (Snapshot.Enabled) data = data.Concat(data.Take(5)).ToList();
        var chart = ctx.Render<RadzenChart>(p => p.AddChildContent(b =>
        {
            for (var s = 0; s < count; s++)
            {
                b.OpenComponent(s * 100, type);
                b.AddAttribute(1, "Data", (IEnumerable<CRow>)data);
                foreach (var prop in type.GetProperties().Where(pi => pi.Name.EndsWith("Property") && pi.PropertyType == typeof(string) && pi.GetCustomAttribute<ParameterAttribute>() != null))
                {
                    var target = prop.Name == "CategoryProperty" ? cat : prop.Name.Substring(0, prop.Name.Length - "Property".Length);
                    if (target != null && typeof(CRow).GetProperty(target) != null) b.AddAttribute(2, prop.Name, target);
                }
                if (extra == "fills" && type.GetProperty("Fills") != null) b.AddAttribute(4, "Fills", (IEnumerable<string>)new[] { "red", "green", "blue" });
                if (extra == "labels")
                {
                    b.AddAttribute(3, "ChildContent", (RenderFragment)(cb => { cb.OpenComponent<RadzenSeriesDataLabels>(0); cb.AddAttribute(1, "Visible", true); cb.AddAttribute(2, "AllowOverlap", true); cb.CloseComponent(); }));
                }
                b.CloseComponent();
            }
        }));
        if (extra == "hover")
        {
            for (var i = 0; i < 20; i++)
            {
                var x = 40 + i * 35.0;
                chart.InvokeAsync(() => chart.Instance.MouseMove(x, 200)).Wait();
            }
        }
        Snapshot.Last = () => chart.Markup;
    }
}
