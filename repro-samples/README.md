# Radzen.Blazor repro samples

A minimal Blazor Server app (`RadzenRepro/`) that reproduces problems found while auditing an app on Radzen.Blazor 12.2.0 (sections 1–4 on `/`, DataGrid sections 5–10 on `/grid`). It references Radzen.Blazor from NuGet, and the version is a build switch, so each issue can be checked on the old and the latest release:

```pwsh
cd repro-samples/RadzenRepro
dotnet run                              # latest (13.4.1)
dotnet run -p:RadzenVersion=12.2.0      # the version the issues were found on
```

Open `/`. The page shows the package version and one section per issue. Sections 3 and 4 measure the contrast in the browser (`wwwroot/contrast.js`) rather than quoting theme values.

| # | Problem | 12.2.0 | 13.4.1 (latest) | Action |
|---|---|---|---|---|
| 1 | Multiple DropDown loses selected values when `Data` changes while filtering | broken | **broken** | Fix + tests on branch `fix/dropdown-multiple-filter-keeps-selection` |
| 2 | RadzenNumeric drops `aria-label` passed through `InputAttributes` | broken | fixed (since 13.1.1) | None |
| 3 | Floated RadzenFormField label: 3.28:1 contrast in `standard-base` | fails AA | fails AA | Issue only (the `standard-wcag` theme passes) |
| 4 | DataGrid filter icon: 2.01:1 contrast in `standard-base` | fails AA | fails AA | Issue only (the `standard-wcag` theme passes) |

---

## 1 · Multiple DropDown loses selected values when Data changes while filtering

![Repro and fix side by side](videos/radzen-dropdown-multiple-filter-loses-selection.gif)

[MP4](videos/radzen-dropdown-multiple-filter-loses-selection.mp4)

```razor
<RadzenDropDown @bind-Value="@values" Data="@fruits.Where(f => f.Value != null)"
                TextProperty="Text" ValueProperty="Value"
                Multiple="true" AllowFiltering="true"
                FilterCaseSensitivity="FilterCaseSensitivity.CaseInsensitive" />
@code {
    record Fruit(string Text, string Value);
    Fruit[] fruits = [new("Apple", "apple"), new("Banana", "banana"), new("Cherry", "cherry"), new("Grape", "grape")];
    IEnumerable<string> values = [];
}
```

Steps (third dropdown in section 1):
1. Open the dropdown and tick **Apple**.
2. Type **ch** into the search box. Only Cherry is listed.
3. Tick **Cherry** and close the popup.

- **Expected:** bound value `[apple, cherry]`, label "Apple,Cherry".
- **Actual (12.2.0 and 13.4.1):** bound value `[cherry]`, label shows the placeholder.

The same happens whenever the parent passes a new `Data` sequence on a re-render: `.Where(...)`, `.ToList()`, or a list rebuilt in `OnParametersSet`. With a stable `Data` instance (first dropdown) the selection is kept.

Cause, in `DropDownBase`:
- After a selection, the bound value is a **lazy query over the internal `selectedItems` set**. The `Data` setter calls `selectedItems.Clear()` when `Data` changes, which empties the consumer's bound value once the parent re-renders.
- `SelectItemFromValue` resolves bound values against `View`, which is **narrowed by the search text**, so values hidden by the current search drop out of the selection and the label. `RadzenDropDownDataGrid` already resolves against the unfiltered `Query`.

---

## 2 · RadzenNumeric drops aria-label passed through InputAttributes (fixed upstream)

```razor
<RadzenNumeric TValue="int?" InputAttributes="@(new Dictionary<string, object> { ["aria-label"] = "Hour", ["data-probe"] = "x" })" />
```

Click **Show rendered input**.
- **12.2.0:** `<input … data-probe="x" role="spinbutton">`, with no `aria-label`.
- **13.4.1:** `aria-label="Hour"` is rendered.

Fixed upstream in 13.1.1. On 12.x, the public `AriaLabel` parameter is a workaround.

---

## 3 & 4 · Standard theme contrast

![Contrast measured in the browser](videos/radzen-standard-theme-contrast.gif)

[MP4](videos/radzen-standard-theme-contrast.mp4)

| Element | Colors (`standard-base.css`) | Ratio | WCAG 2.2 AA |
|---|---|---|---|
| Floated `RadzenFormField` label | `--rz-input-placeholder-color` → `--rz-base-600` `#8d8e90` on `#ffffff` | **3.28:1** | 1.4.3 text needs 4.5:1 |
| `RadzenDataGrid` filter icon | `--rz-grid-filter-color` → `--rz-text-disabled-color` `#afafb2` on `#f4f5f9` | **2.01:1** | 1.4.11 controls need 3:1 |

Steps: open `/`, then click **Measure label contrast** and **Measure filter icon contrast**.

The `standard-wcag.css` variant passes both (`#68686a` → 5.56:1, `#6f6f76` → 4.58:1). These are reported for the default `standard`/`standard-base` theme only:
- A floated label is the field's persistent visible label, not a placeholder.
- The filter icon is an enabled control that uses the *disabled* text color.

---

# RadzenDataGrid (13.4.1, unchanged on `master` 438551bc0)

Open `/grid`. It is a server-side grid built like a typical line-of-business grid: `LoadData` + `Count`, `query.Where(args.Filter)` / `OrderBy(args.OrderBy)` / `Skip` / `Take` over 60 fruits, `FilterMode.Simple` (`?mode=menu` for `SimpleWithMenu`), case-insensitive filtering, `PageSize="25"`, frozen columns, column resize, `EditMode.Single` inline editing and `ToWorkbookAsync`. The text under the grid shows the last `LoadData` arguments; the line above it shows count, skip and how many times `LoadData` ran.

| # | Problem | Action |
|---|---|---|
| 5 | Second `InsertRow` in `EditMode.Single` leaves a read-only ghost row; cancelling an inserted row keeps it in edit mode | Fix + tests, [draft PR #2](https://github.com/VaclavKosak/radzen-blazor/pull/2) |
| 6 | Filter menu (`SimpleWithMenu`) does not return to page 1 and reloads one page at a time | Fix + tests, [draft PR #3](https://github.com/VaclavKosak/radzen-blazor/pull/3) |
| 7 | Excel export writes dates, numbers with custom formats, `DateOnly` and nulls as text | Fix + tests, [draft PR #4](https://github.com/VaclavKosak/radzen-blazor/pull/4) |
| 8 | Text filter containing ` = ` matches nothing when `args.Filter` goes through Radzen's `Where(string)` | Issue only |
| 9 | Column `FilterValue` set as a parameter can't be cleared by the user | Issue only |
| 10 | `DateOnly?` column filter shows hour/minute pickers | Issue only |

## 5 · InsertRow twice leaves a ghost row

![Insert twice](videos/radzen-datagrid-insert-row-twice-ghost-row.gif)

[MP4](videos/radzen-datagrid-insert-row-twice-ghost-row.mp4)

1. Open `/grid` and click **Add row** (calls `grid.InsertRow(new Fruit())`).
2. Click **Add row** again.

Expected: one new row in edit mode (Single mode cancels the previous edit, as `EditRow` does).
Actual: the first new row stays as an empty, read-only row above it (27 rows on a 25-row page) and can't be saved or cancelled.

Also: click **Add row**, then the cancel (✕) button. `grid.IsRowInEditMode(item)` stays `true` (shown in the toolbar line), because `CancelEditRow` removes the item from the pending inserts but not from the edited items.

## 6 · Filter menu keeps the old page

![Filter menu paging](videos/radzen-datagrid-filter-menu-keeps-page.gif)

[MP4](videos/radzen-datagrid-filter-menu-keeps-page.mp4)

1. Open `/grid?mode=menu` and go to page 3.
2. Open the **Rating** filter menu and choose **Is not null** (45 fruits).

Expected: page 1 of 2, `Skip` 0, one `LoadData` call.
Actual: page 2 of 2, `Skip` 25, and `LoadData` runs twice (`Skip` 50 returns nothing, then the grid steps back one page). Typing into the simple filter input resets to page 1 correctly; only the menu's apply and clear paths skip the reset.

## 7 · Excel export writes typed values as text

![Export cell types](videos/radzen-datagrid-export-cell-types.gif)

[MP4](videos/radzen-datagrid-export-cell-types.mp4)

Open `/grid` and click **Inspect export**. The page calls `grid.ToWorkbookAsync()` and shows the cell type Excel gets for two fruits:

| Column | FormatString | 13.4.1 | Expected |
|---|---|---|---|
| Price (`decimal`) | `{0:N2}` | Number | Number |
| Harvested (`DateTime`) | `{0:d}` | Date, but shows **04012026** in cs-CZ (the `.` in `d.M.yyyy` is read as a decimal point) | Date "04.01.2026" |
| Shipped (`DateTime?`) | `{0:g}` | **String** | Date |
| Weight (`decimal?`, null) | `{0:N2} kg` | **String " kg"** | Empty |
| Best before (`DateOnly?`) | – | **String** | Date |

The red cells in the page are text. `Weight` for fruit 2 (`{0:N2} kg`) stays text on purpose: Excel can't show the " kg" suffix the same way. Only `d`/`D` and `C`/`N`/`F`/`P` are mapped to Excel formats; any other standard or custom format (`g`, `dd.MM.yyyy`, `yyyy-MM-dd HH:mm`, `0.###`, …) falls back to text, so the exported dates can't be sorted or filtered as dates in Excel.

## 8 · ` = ` inside a text filter

1. Open `/grid` and type `a = b` into the **Code** filter, then press Enter (fruit 9 has that code).

Expected: 1 row. Actual: 0 rows. `args.Filter` is correct (`…Contains("a = b")`), but `DynamicExtensions.Where` replaces ` = ` with ` == ` (and `DateTime(` with `DateTime.Parse(` etc.) in the whole predicate string, including string literals, before parsing it. With case-sensitive filtering, `DateTime(1)` is rewritten the same way.

## 9 · A parameter `FilterValue` can't be cleared

1. Open `/grid?initial=apple` (the Name column has `FilterValue="@InitialName"`).
2. Clear the Name filter box and press Enter, or click **Reset grid** (`grid.Reset(true)`).

Expected: all 60 fruits. Actual: the box is empty but the grid still filters by `apple` (3 rows), because `GetFilterValue()` falls back to the `FilterValue` parameter unless the column has a `FilterTemplate`.

## 10 · `DateOnly?` filter shows a time picker

1. Open `/grid` and click the calendar button in the **Best before** (`DateOnly?`) filter.

Expected: a date-only calendar, as for `DateOnly`. Actual: hour and minute pickers are shown, because `ShowTimeForDateTimeFilter()` compares `FilterPropertyType == typeof(DateOnly)` and misses the nullable type.

### Note, not reported

In `cs-CZ` the numeric filter input drops a typed `.` (`1.37` becomes `137`). The field shows `137`, so the user sees it; the decimal separator in that culture is `,`.

---

## 11 & 12 · Chart and Tree performance (`/perf`)

Found by a reflection-driven benchmark over all 30 chart series types and 24 tree scenarios (bUnit, Release). The `/perf` page reproduces the worst cases in a browser. It measures from the click until the component has rendered and stopped changing the DOM (`wwwroot/perf.js`).

A local Radzen.Blazor checkout can replace the NuGet package. Its theme CSS is compiled only for net11.0, so the app switches to net11.0 for a local build; pass the same switch to the NuGet build to compare like with like:

```pwsh
cd repro-samples/RadzenRepro
dotnet run -p:AppTargetFramework=net11.0                                           # 13.4.1 from NuGet
dotnet run -p:RadzenSource=C:\src\radzen-blazor -p:RadzenLabel=perf/chart-ordinal-category-index   # a local branch
```

| # | Problem | 13.4.1 | Fix | Action |
|---|---|---|---|---|
| 11 | Chart series find every point's category and index with `IList.IndexOf`: O(n²), O(n³) for stacked series | 7,045 ms (full stacked area, 1,000 points) · 3,544 ms (2 line series, 16,000 points) | 235 ms · 2,235 ms | Fix + tests on branch `perf/chart-ordinal-category-index` |
| 12 | Tree items find their `aria-posinset`, focus and registration with `IndexOf` per item: O(n²) | 2,702 ms (16,000 items) | 1,592 ms | Fix + tests on branch `perf/tree-linear-render` |

### 11 · Chart

![Stacked chart side by side](videos/radzen-chart-stacked-side-by-side.gif)

![Line chart side by side](videos/radzen-chart-line-side-by-side.gif)

[Stacked MP4](videos/radzen-chart-stacked-side-by-side.mp4) · [Line MP4](videos/radzen-chart-line-side-by-side.mp4) · measurements in [perf-proof](perf-proof)

Steps on `/perf`: in section 2 keep **1 000 points** and click **Render chart**; reload, and in section 1 choose **16 000 points** and click **Render chart** (a stacked chart left on the page is calculated again on every render).

The browser time includes building the SVG. Server render only (bUnit, 2,000 points, two series): full stacked area 53.5 s → 0.83 s, stacked line 17.6 s → 0.32 s, stacked bar 11.5 s → 0.32 s, stacked column 10.9 s → 0.27 s.

### 12 · Tree

![Tree side by side](videos/radzen-tree-side-by-side.gif)

[MP4](videos/radzen-tree-side-by-side.mp4)

Steps on `/perf`: in section 3 choose **16 000 items** and click **Render tree**.

In the browser most of the time is creating 16,000 DOM nodes, so the gain is smaller than on the server (bUnit, 32,000 items: 4.8 s → 0.9 s).
