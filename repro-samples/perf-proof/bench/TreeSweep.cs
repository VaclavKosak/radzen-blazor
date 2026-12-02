using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Radzen;
using Radzen.Blazor;

public class TNode { public string Name { get; set; } public bool Checkable { get; set; } = true; public List<TNode> Children { get; set; } = new(); }

public static class TreeSweep
{
    // shape: flat = n roots; deep = 20 roots x n/20 children
    static List<TNode> Make(int n, string shape) => shape == "flat"
        ? Enumerable.Range(0, n).Select(i => new TNode { Name = "N" + i }).ToList()
        : Enumerable.Range(0, 20).Select(r => new TNode { Name = "R" + r, Children = Enumerable.Range(0, n / 20).Select(k => new TNode { Name = "N" + r + "." + k }).ToList() }).ToList();

    static IEnumerable<TNode> All(List<TNode> roots) => roots.Concat(roots.SelectMany(r => r.Children));

    public static IEnumerable<(string Name, Action<BunitContext, int> Run)> Scenarios()
    {
        foreach (var shape in new[] { "flat", "deep" })
        {
            var s = shape;
            yield return ($"{s} plain", (c, n) => Render(c, Make(n, s), s));
            yield return ($"{s} checkboxes none checked", (c, n) => Render(c, Make(n, s), s, checkboxes: true));
            yield return ($"{s} checkboxes half checked", (c, n) => { var d = Make(n, s); Render(c, d, s, checkboxes: true, check: All(d).Where((x, i) => i % 2 == 0).Cast<object>().ToList()); });
            yield return ($"{s} checkboxes cascade half checked", (c, n) => { var d = Make(n, s); Render(c, d, s, checkboxes: true, cascade: true, check: All(d).Where((x, i) => i % 2 == 0).Cast<object>().ToList()); });
            yield return ($"{s} checkboxes cascade click 20", (c, n) => { var d = Make(n, s); var t = Render(c, d, s, checkboxes: true, cascade: true); for (var i = 0; i < 20; i++) { var boxes = t.FindAll(".rz-chkbox-box"); boxes[i * boxes.Count / 20].Click(); } });
            yield return ($"{s} ItemRender", (c, n) => Render(c, Make(n, s), s, itemRender: true));
            yield return ($"{s} Template", (c, n) => Render(c, Make(n, s), s, template: true));
            yield return ($"{s} Value selected last", (c, n) => { var d = Make(n, s); Render(c, d, s, value: All(d).Last()); });
            yield return ($"{s} keyboard ArrowDown x50", (c, n) => { var t = Render(c, Make(n, s), s); var tree = t.Find("[role=tree]"); for (var i = 0; i < 50; i++) tree.KeyDown(new KeyboardEventArgs { Code = "ArrowDown" }); });
            yield return ($"{s} keyboard End/Home x10", (c, n) => { var t = Render(c, Make(n, s), s); var tree = t.Find("[role=tree]"); for (var i = 0; i < 10; i++) { tree.KeyDown(new KeyboardEventArgs { Code = "End" }); tree.KeyDown(new KeyboardEventArgs { Code = "Home" }); } });
            yield return ($"{s} select 20 items by click", (c, n) => { var t = Render(c, Make(n, s), s); for (var i = 0; i < 20; i++) { var items = t.FindAll(".rz-treenode-content"); items[i * items.Count / 20].Click(); } });
        }
        yield return ("deep toggle collapse/expand roots x10", (c, n) => { var t = Render(c, Make(n, "deep"), "deep"); for (var i = 0; i < 10; i++) { t.FindAll(".rz-tree-toggler")[i].Click(); t.FindAll(".rz-tree-toggler")[i].Click(); } });
        yield return ("lazy Expand event, expand 20 roots", (c, n) =>
        {
            var roots = Make(n, "deep");
            var t = c.Render<RadzenTree>(p => p.Add(x => x.Expand, EventCallback.Factory.Create<TreeExpandEventArgs>(new object(), (TreeExpandEventArgs e) => { e.Children.Data = ((TNode)e.Value).Children; e.Children.TextProperty = "Name"; e.Children.HasChildren = _ => false; }))
                .AddChildContent(b => { foreach (var (i, r) in roots.Index()) { b.OpenComponent<RadzenTreeItem>(0); b.SetKey(r); b.AddAttribute(1, "Text", r.Name); b.AddAttribute(2, "Value", r); b.AddAttribute(3, "HasChildren", true); b.CloseComponent(); } }));
            for (var i = 0; i < 20; i++) t.FindAll(".rz-tree-toggler")[i].Click();
            Snapshot.Last = () => t.Markup;
        });
    }

    static IRenderedComponent<RadzenTree> Render(BunitContext c, List<TNode> data, string shape, bool checkboxes = false, bool cascade = false, List<object> check = null, bool itemRender = false, bool template = false, object value = null)
    {
        var rendered = c.Render<RadzenTree>(p =>
        {
            p.Add(x => x.Data, data).Add(x => x.AllowCheckBoxes, checkboxes).Add(x => x.AllowCheckChildren, cascade).Add(x => x.AllowCheckParents, cascade);
            if (check != null) p.Add(x => x.CheckedValues, check);
            if (itemRender) p.Add(x => x.ItemRender, (Action<TreeItemRenderEventArgs>)(a => a.Attributes["data-x"] = "1"));
            if (value != null) p.Add(x => x.Value, value);
            p.AddChildContent<RadzenTreeLevel>(l =>
            {
                l.Add(x => x.TextProperty, "Name").Add(x => x.ChildrenProperty, "Children").Add(x => x.Expanded, (Func<object, bool>)(_ => true)).Add(x => x.HasChildren, (Func<object, bool>)(o => ((TNode)o).Children.Count > 0));
                if (template) l.Add(x => x.Template, (RenderFragment<RadzenTreeItem>)(item => b => b.AddContent(0, item.Text)));
            });
        });
        Snapshot.Last = () => rendered.Markup;
        return rendered;
    }
}
