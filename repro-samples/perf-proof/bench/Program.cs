using System.Diagnostics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using Radzen.Blazor.Rendering;

public class Node { public string Name { get; set; } public List<Node> Children { get; set; } = new(); }
public class Row { public int Id { get; set; } public string Name { get; set; } public string Cat { get; set; } public double Value { get; set; } public int Year { get; set; } public DateTime Date { get; set; } public int? ParentId { get; set; } public string Cat20 => "K" + (Id % 20); }

public static class Program
{
    static List<Row> Data(int n) => Enumerable.Range(0, n).Select(i => new Row { Id = i, Name = "Name " + i, Cat = "C" + (i % Math.Max(1, n / 4)), Value = i % 97, Year = 2000 + i % 20, Date = new DateTime(2020,1,1).AddMinutes(i*37), ParentId = i < 10 ? null : i / 10 }).ToList();

    static BunitContext Ctx()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
        ctx.JSInterop.Setup<Rect>("Radzen.createChart", _ => true).SetResult(new Rect { Left = 0, Top = 0, Width = 800, Height = 400 });
        ctx.JSInterop.Setup<Rect>("Radzen.createResizable", _ => true).SetResult(new Rect { Left = 0, Top = 0, Width = 800, Height = 400 });
        ctx.JSInterop.Setup<double[]>("Radzen.createRangeNavigator", _ => true).SetResult(new double[] { 800, 100 });
        ctx.Services.AddRadzenComponents();
        return ctx;
    }

    static double Time(Action<BunitContext> a)
    {
        using var ctx = Ctx();
        var sw = Stopwatch.StartNew();
        a(ctx);
        return sw.Elapsed.TotalMilliseconds;
    }

    static readonly Dictionary<string, Action<BunitContext, int>> scenarios = new()
    {
        ["DataGrid render all rows"] = (c, n) => c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.Columns, Cols())),
        ["DataGrid paged, grouped by Cat"] = (c, n) => { var g = c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.AllowPaging, true).Add(x => x.AllowGrouping, true).Add(x => x.Columns, Cols())); g.InvokeAsync(() => g.Instance.Groups.Add(new GroupDescriptor { Property = "Cat" })).Wait(); },
        ["DataGrid paged, multi-select all + KeyProperty"] = (c, n) => { var d = Data(n); c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, d).Add(x => x.KeyProperty, "Id").Add(x => x.AllowPaging, true).Add(x => x.PageSize, 100).Add(x => x.SelectionMode, DataGridSelectionMode.Multiple).Add(x => x.Value, d.Cast<Row>().ToList()).Add(x => x.Columns, Cols())); },
        ["DataGrid paged, sort by Name"] = (c, n) => c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.AllowPaging, true).Add(x => x.AllowSorting, true).Add(x => x.Columns, b => { b.OpenComponent<RadzenDataGridColumn<Row>>(0); b.AddAttribute(1, "Property", "Name"); b.AddAttribute(2, "SortOrder", (SortOrder?)SortOrder.Descending); b.CloseComponent(); })),
        ["DropDown Multiple, half selected"] = (c, n) => { var d = Data(n); c.Render<RadzenDropDown<IEnumerable<int>>>(p => p.Add(x => x.Data, d).Add(x => x.Multiple, true).Add(x => x.TextProperty, "Name").Add(x => x.ValueProperty, "Id").Add(x => x.Value, d.Take(n / 2).Select(r => r.Id).ToList())); },
        ["ListBox Multiple, half selected"] = (c, n) => { var d = Data(n); c.Render<RadzenListBox<IEnumerable<int>>>(p => p.Add(x => x.Data, d).Add(x => x.Multiple, true).Add(x => x.TextProperty, "Name").Add(x => x.ValueProperty, "Id").Add(x => x.Value, d.Take(n / 2).Select(r => r.Id).ToList())); },
        ["Chart Column, string categories"] = (c, n) => c.Render<RadzenChart>(p => p.AddChildContent<RadzenColumnSeries<Row>>(s => s.Add(x => x.Data, Data(n)).Add(x => x.CategoryProperty, "Name").Add(x => x.ValueProperty, "Value"))),
        ["Chart Line, string categories"] = (c, n) => c.Render<RadzenChart>(p => p.AddChildContent<RadzenLineSeries<Row>>(s => s.Add(x => x.Data, Data(n)).Add(x => x.CategoryProperty, "Name").Add(x => x.ValueProperty, "Value"))),
        ["Chart Line, date categories"] = (c, n) => c.Render<RadzenChart>(p => p.AddChildContent<RadzenLineSeries<Row>>(s => s.Add(x => x.Data, Data(n)).Add(x => x.CategoryProperty, "Date").Add(x => x.ValueProperty, "Value"))),
        ["PivotDataGrid Cat x Year sum"] = (c, n) => c.Render<RadzenPivotDataGrid<Row>>(p => p.Add(x => x.Data, Data(n))
            .Add<RenderFragment>(x => x.Rows, b => { b.OpenComponent<RadzenPivotRow<Row>>(0); b.AddAttribute(1, "Property", "Cat"); b.CloseComponent(); })
            .Add<RenderFragment>(x => x.Columns, b => { b.OpenComponent<RadzenPivotColumn<Row>>(0); b.AddAttribute(1, "Property", "Year"); b.CloseComponent(); })
            .Add<RenderFragment>(x => x.Aggregates, b => { b.OpenComponent<RadzenPivotAggregate<Row>>(0); b.AddAttribute(1, "Property", "Value"); b.AddAttribute(2, "Aggregate", AggregateFunction.Sum); b.CloseComponent(); })),
        ["PivotDataGrid 20 cats x Year sum"] = (c, n) => c.Render<RadzenPivotDataGrid<Row>>(p => p.Add(x => x.Data, Data(n))
            .Add<RenderFragment>(x => x.Rows, b => { b.OpenComponent<RadzenPivotRow<Row>>(0); b.AddAttribute(1, "Property", "Cat20"); b.CloseComponent(); })
            .Add<RenderFragment>(x => x.Columns, b => { b.OpenComponent<RadzenPivotColumn<Row>>(0); b.AddAttribute(1, "Property", "Year"); b.CloseComponent(); })
            .Add<RenderFragment>(x => x.Aggregates, b => { b.OpenComponent<RadzenPivotAggregate<Row>>(0); b.AddAttribute(1, "Property", "Value"); b.AddAttribute(2, "Aggregate", AggregateFunction.Sum); b.CloseComponent(); })),
        ["Baseline n divs"] = (c, n) => c.Render<Bench.Baseline>(p => p.Add(x => x.N, n)),
        ["DataGrid no paging, grouped by Cat20"] = (c, n) => { var g = c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.AllowGrouping, true).Add(x => x.Columns, Cols())); g.InvokeAsync(() => g.Instance.Groups.Add(new GroupDescriptor { Property = "Cat20" })).Wait(); },
        ["Scheduler month 1 day per appt"] = (c, n) => c.Render<RadzenScheduler<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.StartProperty, "Date").Add(x => x.EndProperty, "Date").Add(x => x.TextProperty, "Name").Add(x => x.Date, new DateTime(2020,1,15)).AddChildContent<RadzenMonthView>()),
        ["DataList all"] = (c, n) => c.Render<RadzenDataList<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.Template, r => b => b.AddContent(0, r.Name))),
        ["Chart Line, no CategoryProperty"] = (c, n) => c.Render<RadzenChart>(p => p.AddChildContent<RadzenLineSeries<Row>>(s => s.Add(x => x.Data, Data(n)).Add(x => x.ValueProperty, "Value"))),
        ["Chart two Line series, string categories"] = (c, n) => c.Render<RadzenChart>(p => p.AddChildContent(b => { foreach (var k in new[]{0,1}) { b.OpenComponent<RadzenLineSeries<Row>>(k); b.AddAttribute(1, "Data", (IEnumerable<Row>)Data(n)); b.AddAttribute(2, "CategoryProperty", "Name"); b.AddAttribute(3, "ValueProperty", "Value"); b.CloseComponent(); } })),
        ["Tree 50 roots x children, expanded"] = (c, n) => { var roots = Enumerable.Range(0, 50).Select(r => new Node { Name = "R" + r, Children = Enumerable.Range(0, n / 50).Select(k => new Node { Name = "N" + r + "." + k }).ToList() }).ToList(); c.Render<RadzenTree>(p => p.Add(x => x.Data, roots).AddChildContent<RadzenTreeLevel>(l => l.Add(x => x.TextProperty, "Name").Add(x => x.ChildrenProperty, "Children").Add(x => x.Expanded, (Func<object,bool>)(_ => true)).Add(x => x.HasChildren, (Func<object,bool>)(o => ((Node)o).Children.Count > 0)))); },
        ["Tree flat via Data"] = (c, n) => { var d = Data(n); c.Render<RadzenTree>(p => p.Add(x => x.Data, d).AddChildContent<RadzenTreeLevel>(l => l.Add(x => x.TextProperty, "Name").Add(x => x.HasChildren, (Func<object,bool>)(_ => false)))); },
        ["CheckBoxList half selected"] = (c, n) => { var d = Data(n); c.Render<RadzenCheckBoxList<int>>(p => p.Add(x => x.Data, d).Add(x => x.TextProperty, "Name").Add(x => x.ValueProperty, "Id").Add(x => x.Value, d.Take(n / 2).Select(r => r.Id).ToList())); },
        ["DataGrid filter Contains via column"] = (c, n) => c.Render<RadzenDataGrid<Row>>(p => p.Add(x => x.Data, Data(n)).Add(x => x.AllowPaging, true).Add(x => x.AllowFiltering, true).Add(x => x.Columns, b => { b.OpenComponent<RadzenDataGridColumn<Row>>(0); b.AddAttribute(1, "Property", "Name"); b.AddAttribute(2, "FilterValue", (object)"9"); b.CloseComponent(); })),
    };

    static RenderFragment Cols() => b =>
    {
        foreach (var (i, prop) in new[] { "Id", "Name", "Cat", "Value", "Date" }.Index())
        {
            b.OpenComponent<RadzenDataGridColumn<Row>>(i);
            b.AddAttribute(i * 10 + 1, "Property", prop);
            b.CloseComponent();
        }
    };

    public static void Main(string[] args)
    {
        var filter = args.FirstOrDefault();
        if (filter == "proof") { Proof.Run(args[1], args[2], args[3]); return; }
        var sizes = args.Length > 1 ? args.Skip(1).Where(a => int.TryParse(a, out _)).Select(int.Parse).ToArray() : new[] { 500, 2000 };
        if (filter == "snapx") { Snapshot.Enabled = true; Snapshot.Run(args[1], ExtraSweep.Scenarios(), int.Parse(args[2])); return; }
        if (filter == "snapshot") { Snapshot.Enabled = true; Snapshot.Run(args[1], ChartSweep.Scenarios().Concat(TreeSweep.Scenarios().Select(t => ("Tree " + t.Name, t.Run))), int.Parse(args[2])); return; }
        var all = filter == "chartsweep" ? ChartSweep.Scenarios().ToList() : filter == "treesweep" ? TreeSweep.Scenarios().ToList() : scenarios.Select(kv => (kv.Key, kv.Value)).ToList();
        if (filter == "chartsweep" || filter == "treesweep") filter = args.Length > 2 && !int.TryParse(args[2], out _) ? args[2] : "*";
        foreach (var (name, s) in all)
        {
            if (filter != null && filter != "*" && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                Time(c => s(c, 50)); // warm-up
                var cap = double.TryParse(Environment.GetEnvironmentVariable("BENCH_CAP_MS"), out var capMs) ? capMs : double.MaxValue;
                var tl = new List<double>();
                foreach (var n in sizes) { if (tl.Count > 0 && tl[^1] > cap) break; var best = Time(c => s(c, n)); if (best < 1000) best = Math.Min(best, Time(c => s(c, n))); tl.Add(best); }
                var times = tl.ToArray(); var shown = sizes.Take(times.Length).ToArray();
                if (times.Length < sizes.Length) { Console.WriteLine($"{name,-48} " + string.Join("  ", shown.Zip(times, (n, t) => $"n={n}: {t,9:F1} ms")) + "   SLOW (larger sizes skipped)"); continue; }
                Console.WriteLine($"{name,-48} " + string.Join("  ", sizes.Zip(times, (n, t) => $"n={n}: {t,9:F1} ms")) + (times.Length > 1 ? $"   ratio {times[^1] / times[0]:F1}x" : ""));
            }
            catch (Exception e) { Console.WriteLine($"{name,-48} ERROR {e.GetType().Name}: {e.Message.Split('\n')[0]}"); }
        }
    }
}
