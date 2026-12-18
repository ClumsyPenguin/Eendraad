# Architecture

Eendraad is three projects and two test projects. Dependencies point one way:

```
Eendraad.Cli ─┐
              ├──►  Eendraad.Core      (no UI, no file dialogs: documents, models, rendering, output)
Eendraad.App ─┘
tests/Eendraad.Tests      ─► Core                (fast unit tests)
tests/Eendraad.UiTests    ─► App + Core          (drives the real window headlessly)
```

## The flow of data

```
.draad file ─► DraadDocument (the XML, nothing is dropped) ─► DraadEditor (undo stack; every change is a command)
                    │
                    ├─ readers ─► models: DiagramNode tree, FloorPlan, AreiDocument (boards, circuits, points)
                    └─ models ─► renderers (SKCanvas) ─► PDF pages · preview PNG · SVG
UI event ─► DraadEditor command ─► Changed ─► DocumentSession.Changed ─► MainWindow.RefreshAll ─► tabs redraw
```

Two rules keep this simple:
- **The XML is the single source of truth.** Models are read from it and never edited directly. Unknown elements and
  attributes survive a save, so files from other tools round-trip unchanged (`eendraad verify`).
- **Rendering is a pure function** of the model: the same code draws the PDF, the preview and the label hit-boxes.

## Eendraad.Core

| Folder | Holds |
|---|---|
| `Document/` | `DraadDocument` (load/save/new), `DraadEditor` (all edits + undo), `DocumentInfo` (title block data, supply type) |
| `Model/` | `DiagramNode` + reader, `FloorPlan` + reader, `AreiModel` (builds boards/circuits/points and assigns letters) |
| `Rendering/Page/` | page geometry, frame and title block, drawing helpers |
| `Rendering/Schema/` | `SchemaLayout` (what goes on which page), `SchemaRenderer`, `LabelPlacement` (collision-free labels) |
| `Rendering/Symbols/` | `ItemSymbols` (sockets, switches, lights …) and the generic `SymbolLibrary` |
| `Rendering/Plan/`, `Rendering/Lists/` | situation plan page, circuit list, parts list |
| `Output/` | `PdfExport` (assembles pages), `Reports` (Excel, circuit and parts rows) |
| `Checks/` | `AreiChecks` plausibility hints (not a compliance verdict) |
| `Services/` | `FavoritesStore`, `RecentFiles` |

## Eendraad.App

| Folder | Holds |
|---|---|
| `Session/` | `DocumentSession`: the open document, path, recent files, favorites, selection and the unsaved-changes rule. **No UI types**, so it is testable without a window. `EditCommits` makes typed values stick. |
| `Views/` | `MainWindow` (a thin shell), `NodePanel` (side panel), `WindowPrompts` (real dialogs) |
| `Views/Tabs/` | one control per tab: `SchemaTab`, `PlanTab`, `ChecksTab`, `DocumentTab` |
| `Controls/` | custom-drawn control: `FloorPlanView` (the schema is a picture drawn by Core, with click areas) |
| `Dialogs/` | `UnsavedDialog` |

`MainWindow` only wires things together: it creates the session, binds each tab to it, and calls `RefreshAll()` in one
fixed order whenever the document changes.

## Common changes

- **A new symbol:** add the drawing to `ItemSymbols.DrawItem` (schema and plan) and a path to `SymbolLibrary` (icons).
- **A new editable property:** add it to the property catalog; the side panel builds the right control from it.
- **A new edit:** add a command class in `DraadEditor` (apply/revert) and a public method; the UI calls the method.
- **A new page type in the PDF:** write a renderer in `Rendering/`, add it in `PdfExport.BuildPages`.
- **A new tab:** a `UserControl` in `Views/Tabs/` with `Bind(session)` and `Refresh()`, added to `MainWindow` and `RefreshAll`.

## Tests

`tests/Eendraad.Tests` mirrors the Core folders. `tests/Eendraad.UiTests` opens the real window headlessly and clicks,
types, drags and takes screenshots (`Ui.cs` has the helpers); `EENDRAAD_SCREENSHOTS=1` regenerates `docs/screenshots`.

## Language and theme

- `Loc` (Core) looks texts up by their English wording; `Loc.Nl.cs` holds the Dutch dictionary. Core produces localised check messages with `Loc.T`.
- `Translator` (App) swaps the texts written in XAML when the language changes; controls built in code call `Loc.T` and are rebuilt by `Relocalize()` on the panels that create them.
- `AppSettings` stores language and theme in `settings.json` next to the favorites. The theme is applied with `RequestedThemeVariant`; drawing areas keep their own paper-coloured backgrounds in every theme.
