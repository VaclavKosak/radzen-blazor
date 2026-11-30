# Radzen.Blazor repro samples

A minimal Blazor Server app (`RadzenRepro/`) that reproduces four problems found while auditing an app on Radzen.Blazor 12.2.0. It references Radzen.Blazor from NuGet, and the version is a build switch, so each issue can be checked on the old and the latest release:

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
