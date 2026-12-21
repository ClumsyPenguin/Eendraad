# Roadmap and handoff

Start here when picking the project up. Also see `README.md`, `docs/ARCHITECTURE.md`, `docs/FORMAT.md`, `docs/BROWSER.md`.

## State

Working and tested (see the README for the feature list): schema preview that is also the editor (everything clickable), floor plan with
furniture, backgrounds (image or PDF) with a calibrated scale, plan-first placement of symbols on circuits, checks, Dutch/English, light/dark,
desktop and browser (AOT) hosts. There is no Diagram tab any more; the side panel has a *Structure* list for nodes the page does not draw.

Not verified by the maintainer's hands yet: Trikker round-trip of files with backgrounds or plan-first symbols, real iPad use, the GitHub
workflows (they have never run).

## Conventions

- Core has no UI types; Core produces everything drawn (schema, plan, PDF) with Skia. Hosts only show it.
- Dutch strings for the UI: add the English text with `Loc.T("...")` (or in XAML) and its Dutch line in `Loc.Nl.cs`; a unit test fails otherwise.
- Test everything: unit tests in `tests/Eendraad.Tests`, headless UI flows in `tests/Eendraad.UiTests/AppFlowTests.cs`.
- Look at drawings, do not trust coordinates: render a page and view it.
- The file format is Trikker's XML; unknown content must survive load/save. Do not name the old file extension anywhere except the single
  open-dialog pattern in `src/Eendraad.App/Views/ViewPrompts.cs`.
- Commit and push after each finished piece of work.

## AREI symbols: what is still missing

Source: VOLTA "Symbolen eendraadschema" (August 2025), a summary of AREI Boek 1 chapter 2.13 (graphical symbols for a household installation).
Check the official annex before relying on details. Draw our own geometry for the standard symbols; do not copy the VOLTA artwork.
Everything below already loads and saves (the node kinds exist in Trikker's format); it is only drawn as a generic icon, or not offered.

How symbols are drawn: `src/Eendraad.Core/Rendering/Symbols/ItemSymbols.cs` (`DrawItem`, one case per node kind), listed in the palette by
`SymbolGallery.cs` (variants with attributes), icons in `SymbolLibrary.cs`, property editors in `Model/PropertyCatalog.cs`, widths in
`Rendering/Schema/SchemaLayout.cs` (`ItemWidth`), click areas in `SchemaRenderer.ItemHalfHeight`.

- [x] 1. **Cable markings** (done: `SchemaRenderer.CableMarks`) on the wire of a circuit: in a wall, on a wall, in a conduit, underground, overhead, conductor-count slashes
  (3 slashes for 3, "n" for more), two cables. Attributes already exist (`Plaatsing`, `InBuis`, `AantalGeleiders`).
- [~] 2. **Differential** ring and dashed link: DONE. Fuse with rating: DONE. Still open: breaker tripping letters (M, O).
- [x] 3. **Boxes:** done: junction box (`Aftakkast`), connection box (`Aansluitklem`). Not done: plain circle box, third connection variant.
- [x] 4. **Push buttons and sounders:** done (`Drukknop` Verklikkerlamp/Afgeschermd, `Geluidsbron` Type Bel/Zoemer/Hoorn/Sirene).
- [~] 5. **Switch types:** DONE: delayed opening, signal lamp, motion sensor, key switch, time lock. OPEN (need new kinds/drawing):  delayed opening ("t"), time switch, clock switch, impulse switch, thermostat, key/round-control, motion sensor,
  switch in a distribution board; indicator-lamp switch as the AREI draws it (circle with a cross at the base).
- [~] 6. **Sockets:** DONE: h mark, built-in switch, shaver transformer. OPEN:  with two-pole switch, with interlocked switch, with isolating transformer (shaver), data socket, socket in a board;
  the half-waterproof "h" mark (a known gap: it is not drawn on sockets).
- [~] 7. **Lighting:** DONE: built-in switch, emergency lighting (central/stand-alone), h. OPEN:  fitting with built-in switch, emergency lighting (connected / self-contained), ballast, three-tube fluorescent,
  projector variants (narrow / wide beam).
- [~] 8. **Heating and appliances:** DONE: heaters, boilers, freezer, washing machine, dryer. OPEN: freezer snowflakes as the AREI draws them,
  washing machine and dryer as drawn in the AREI, oven top line, door lock, clocks.
- [~] 9. **Sources and domotics:** DONE: transformer, ballast icons. OPEN:  transformer, DC-to-DC converter, and the AREI domotics control box (top row: local button, wireless,
  programmed, detection; bottom: base symbol). Ours shows AC/DC corners, which is Trikker's meaning.

When a group is done: add the variants to `SymbolGallery`, property editors and Dutch strings, tests (a drawing test that every variant draws
and has a width; UI test where a flow changes), regenerate `docs/screenshots/symbols.png` (`eendraad gallery`), tick the box above, commit, push.

## Attributes per node kind in `.draad` files (use these names; values are `Ja`/`Nee` for flags)

Variants are chosen in `SymbolLibrary.Get(DiagramNode)` (generic icons) or `ItemSymbols.DrawItem` (hand-drawn kinds). Still unused attributes:
- `Contactdoos`: Kinderbescherming, IngebouwdeSchakelaar (`Polen`), IngebouwdeTransformator, InBord, Beschermingsgeleider, Nulgeleider, AantalFasen.
- `Lichtpunt`: IngebouwdeSchakelaar, IngebouwdeSensor, NoodverlivhtingType (sic), AantalBuislampen, HalfWaterdicht.
- `Schakelaar`: VertraagdeOpening, InBord, Signalisatielamp, Rolluikschakelaar, AantalPolen, HalfWaterdicht.
- `Bewegingsdetector`: Type, Infrarood, Ultrasoon, Radar. `Slot`: Type. `Transformator`: Beschermingstransformator, Kortsluitvast, Veiligheidstransformator.
- `Drukknop`: HalfWaterdicht, Rolluikdrukknop, CompactSymbool, Schaal. `Aftakkast`/`Omvormer`: CompactSymbool. `Zonnepaneel`: Symbool. `Omvormer`: SymboolIngang/SymboolUitgang.
- Plan view: `PlanNode.Attributes` carries the schema node's attributes, so generic icon variants show on the plan too (`SymbolLibrary.Get(PlanNode)`).
  Hand-drawn kinds (`ItemSymbols`) are still drawn from the schema node.

## Other ideas, in no particular order

- Page chooser for multi-page PDF backgrounds.
- "Connect after the selected symbol" for more than switch-then-light chains (one switch, several lights in parallel).
- Printing the background on the plan as an option.
- Dragging symbols from the schema side panel onto the plan.
- Verify and fix the GitHub workflows (`.github/workflows`); a GitHub Pages deployment of the browser build (not set up on purpose).
- Trikker round-trip test by the maintainer.

## What cannot be drawn without leaving Trikker's format (decided, not forgotten)

Trikker has no node kind for these AREI symbols, so adding them would write files Trikker cannot read. Do it only as a deliberate extension
(new kinds, or a documented attribute on an existing kind), and say so in `docs/FORMAT.md`:
- time switch, clock switch, impulse switch, thermostat (AREI section E);
- the AREI domotics control box with its control-type row (Trikker's `DomoticaModule` is an AC/DC converter-style box, which we already draw);
- breaker kinds `Schemerschakelaar`, `Contact`, `Draaischakelaar`, `Zekeringscheider`, `Noodstop`, `Drukknop` exist in Trikker's `AutomatischeSchakelaar.Type`
  but their drawing is unverified here (open Trikker and compare before drawing); the M/O tripping letters likewise (`MaximumstroomBeveiliging`,
  `NormaalGesloten`, `Selectief` are stored but their meaning on the page is unconfirmed).

## Photo import (first slice)

`eendraad import <photo|pdf>... <out.draad>` reads photos (or PDFs) of a distribution board with a vision model (Anthropic Messages API, `ANTHROPIC_API_KEY`) and writes a draft `.draad`: differentials, circuit breakers (name, rating, curve) and, when visible, cable type and section. Fields the model flags as uncertain get a "Check: ..." note. `--save-json` keeps the description; `eendraad import board.json out.draad` builds from a description without network. A breaker that feeds a subboard lists it under `feeds` (nested as deep as needed); it becomes a nameless breaker whose cable ends in the subboard's differential. Each circuit can list `points` (the numbered positions, each with the symbols stacked at it: sockets, switches and the lights on them, appliances, domotica boxes, inverter and panels); a symbol the format lacks becomes a note. Code: `src/Eendraad.Core/Import/`.

The desktop app has *Import…* for the same thing: it asks before sending, takes the user's own key (kept in memory only), and shows the result beside the photo (`Import/BoardReview.cs`, `Views/Import/ImportPanel.cs`). Uncertain and missing values are confirmed or corrected there; what is left open becomes a note and a finding on the Checks tab.

Next: import in the browser (needs a server that holds the key; never ship one), a second reading to catch mistakes the reader was sure about, the symbols hanging below a domotica box, reading floor plans (situation drawings with walls and labelled symbols), merging several pages into one board, photos of the rest of the installation, and recording the user's corrections (with consent) as training data for a local detector later. Photos go to a third party: keep it opt-in with a notice.
