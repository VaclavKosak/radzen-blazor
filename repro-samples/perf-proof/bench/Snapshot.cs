using System.Reflection;
using System.Text.RegularExpressions;
using Bunit;

public static class Snapshot
{
    public static Func<string> Last;
    public static bool Enabled;

    // Renders every sweep scenario at a small size (the chart data gets duplicated records appended) and writes
    // normalized markup, so two builds can be diffed.
    public static void Run(string dir, IEnumerable<(string Name, Action<BunitContext, int> Run)> scenarios, int n)
    {
        Directory.CreateDirectory(dir);
        var ctxFactory = typeof(Program).GetMethod("Ctx", BindingFlags.NonPublic | BindingFlags.Static)!;

        foreach (var (name, run) in scenarios)
        {
            string text;
            Last = null;
            try
            {
                using var ctx = (BunitContext)ctxFactory.Invoke(null, null)!;
                run(ctx, n);
                text = Last?.Invoke() ?? "";
            }
            catch (Exception e)
            {
                text = "ERROR " + e.GetType().Name + ": " + e.Message;
            }

            text = Regex.Replace(text, @"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", "GUID");
            text = Regex.Replace(text, @"\s(blazor:\w+|_bl_\w+)=""[^""]*""", "");
            text = Regex.Replace(text, @"treeitem-\d+", "treeitem-X");
            text = Regex.Replace(text, @"(for|name)=""-?\d+""", "$1=\"X\"");
            text = Regex.Replace(text, @"\bid=""-?\d+""", "id=\"N\"");
            // Random component ids (and everything derived from them) become ID0, ID1, ... in order of appearance.
            var ids = Regex.Matches(text, @"\bid=""([\w-]{6,})""").Select(m => m.Groups[1].Value).Distinct()
                .OrderByDescending(v => v.Length).ToList();
            var order = Regex.Matches(text, @"\bid=""([\w-]{6,})""").Select(m => m.Groups[1].Value).Distinct().ToList();
            foreach (var id in ids)
            {
                text = text.Replace(id, "ID" + order.IndexOf(id) + "_");
            }
            text = text.Replace("><", ">\n<");
            File.WriteAllText(Path.Combine(dir, string.Concat(name.Split(Path.GetInvalidFileNameChars())) + ".html"), text);
        }
    }
}
