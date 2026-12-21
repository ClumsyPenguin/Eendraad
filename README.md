<p align="center">
  <img src="src/Eendraad.App/Assets/icon.png" alt="Eendraad logo" width="120">
</p>

<h1 align="center">Eendraad</h1>

<p align="center">
  An editor for Belgian single-line electrical schemas (<i>eendraadschema</i>) and floor plans.<br>
  Desktop, browser and iPad. No telemetry.
</p>

<p align="center">
  <a href="https://github.com/ClumsyPenguin/Eendraad/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/ClumsyPenguin/Eendraad/actions/workflows/ci.yml/badge.svg"></a>
  <a href="https://github.com/ClumsyPenguin/Eendraad/actions/workflows/pages.yml"><img alt="Pages" src="https://github.com/ClumsyPenguin/Eendraad/actions/workflows/pages.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="Proprietary licence" src="https://img.shields.io/badge/licence-proprietary-lightgrey"></a>
  <img alt=".NET 11" src="https://img.shields.io/badge/.NET-11-512bd4">
  <img alt="Platforms" src="https://img.shields.io/badge/platforms-Windows%20%7C%20macOS%20%7C%20Linux%20%7C%20browser-lightgrey">
</p>

<p align="center">
  <a href="https://clumsypenguin.github.io/Eendraad/app/"><b>Try the demo</b></a> &nbsp;|&nbsp;
  <a href="https://clumsypenguin.github.io/Eendraad/">Landing page</a> &nbsp;|&nbsp;
  <a href="#download-and-install">Download</a> &nbsp;|&nbsp;
  <a href="docs/ARCHITECTURE.md">Architecture</a> &nbsp;|&nbsp;
  <a href="docs/ROADMAP.md">Roadmap</a>
</p>

| The schema page is the editor | Place the symbols on a floor plan |
|---|---|
| ![Schema preview](docs/screenshots/schema.png) | ![Floor plan](docs/screenshots/floor-plan.png) |

The native format is the plain-XML `.draad` document; files from compatible tools open as they are (the Open dialog has an "All files" filter).
Eendraad is an independent implementation, written from scratch to read and write `.draad` files and from public
electrical-drawing conventions (AREI/IEC). It contains no code or artwork from any other product, has no
licence checks and sends no telemetry. It is not affiliated with the makers of any compatible software.

The demo runs entirely in your browser: files are kept in your own browser storage and nothing is uploaded.
Pages on a tablet with an Apple Pencil work too.

## Features
- **Schema:** AREI-style eendraadschema: a busbar per differential, lettered circuits with breaker rating,
  cable type, numbered points, symbols and room labels, plus a frame and title block. The preview tab is the printed page, and
  everything it draws can be clicked and edited right there. Cables show their conductor count and how they are laid.
- **Symbols:** over sixty variants after the AREI conventions (sockets, switches, lights, push buttons and sounders, boxes, heaters, boilers,
  appliances, locks, sensors), picked from a searchable palette or dragged onto the plan.
- **Floor plan:** walls, windows, doors, stairs and a furniture library; import a picture or PDF of the building as a background,
  set its scale and draw over it. Place the symbols of a circuit on the plan, or draw first and let *Not on plan yet* list what is missing.
- **Labels:** placed automatically around the symbols; drag one to move it (saved in the document) and double-click to reset.
- **Document:** installer, client, site, inspection body, paper size (A4/A3), circuit-list sorting; a Checks tab with drafting hints
  (cable section vs breaker, missing differential, missing identification). The hints are not a compliance verdict.
- **Export:** PDF in the layout of a keuring document (schema pages, situation plans labelled with circuit letter and point number,
  circuit list, parts list), Excel (circuits and parts) and SVG.
- **Comfortable to use:** undo and redo for every edit, copy and paste, favourites, recent files, zoom everywhere, light and dark theme,
  Dutch and English interface. Saving keeps a `.bak` of the original and preserves XML it does not understand.
- **Everywhere:** one codebase for Windows, macOS, Linux, the browser (AOT build) and a command line tool.

Not implemented: NHC / EasyPanel exports, a shared favourites library.

## Tests

    dotnet test                       # unit tests + UI tests

`tests/Eendraad.UiTests` drives the real window headlessly (Avalonia.Headless): it opens a document,
clicks nodes, types into fields, draws on the floor plan, presses shortcuts and takes screenshots
(saved under `tests/Eendraad.UiTests/bin/.../artifacts/`). Use the helpers in `Ui.cs`
(`Click`, `Drag`, `TypeInto`, `SelectTab`, `Screenshot`) to script new flows.

## Download and install
Releases are built by GitHub Actions when a tag such as `v0.1.0` is pushed (`.github/workflows/release.yml`).
They are self-contained: no .NET installation is needed.

- **macOS (Apple Silicon):** unzip `Eendraad-<version>-osx-arm64.zip` and move `Eendraad.app` to Applications.
  The app carries an ad-hoc signature, not a notarised developer one, so the first launch needs
  right-click → Open (or `xattr -dr com.apple.quarantine Eendraad.app`).
- **Windows / Linux:** unpack the archive and run `Eendraad` (the `cli` folder holds the command-line tool).

To build a macOS bundle yourself: `build/package-macos.sh`.

## Build and run
Requires the .NET SDK (the projects target `net11.0`; change `TargetFramework` for an older SDK).

    dotnet build
    dotnet test
    dotnet run --project src/Eendraad.Desktop -- path/to/file.draad

## Command line

    eendraad info   <file.draad>                    structure summary
    eendraad svg    <file.draad> <out.svg>          diagram as SVG
    eendraad plan   <file.draad> <page#> <out.svg>  floor plan page as SVG
    eendraad pdf    <file.draad> <out.pdf>
    eendraad xlsx   <file.draad> <out.xlsx>
    eendraad verify <file.draad>                    load + save round-trip check
    eendraad symbols <out.svg>                     symbol sheet

Run via `dotnet run --project src/Eendraad.Cli -- <command> ...`.

## Safety notes
- Work on copies of important files until you have checked the output in your other tools.
- `.draad` files hold customer data and are git-ignored.
- `docs/FORMAT.md` documents the parts of the format this project understands.

## Third-party components
Avalonia, SkiaSharp and ClosedXML (MIT) and their dependencies, PDFium through Docnet.Core, and pdf.js. Some symbol geometry follows
openscad-AREI (MIT); see `THIRD_PARTY_NOTICES.md`.

## Licence
Proprietary, all rights reserved: see `LICENSE`. Versions published earlier under the MIT License keep that licence.

## Language and theme

The interface is available in **English and Dutch** and in a **light (default), dark or system theme**: use *Settings* in the toolbar. The language follows a Dutch-speaking system on first run. Only the interface changes; the printed documents always follow the Dutch AREI forms.

To translate a new text, write it in English (`Loc.T("...")` in code, plain text in XAML) and add its Dutch version to `src/Eendraad.Core/Services/Loc.Nl.cs`. A unit test reads the source and fails when a text has no translation.

## Drawing over an architect's plan

On the Floor plan tab, *Background* imports a picture (PNG or JPG) or the first page of a PDF of the building, for example an architect's plan, and puts it under
the drawing. *Set scale* asks for two points on the picture and their real distance, and the picture is resized to true size, so
walls, doors and symbols can be drawn and placed where they really are. The background is half transparent, locked by default,
and is not printed. Symbols that exist in the schema but are not on the plan yet are listed under *Not on plan yet*.

## Starting from the floor plan

You can also start with the plan instead of the schema. On the Floor plan tab, *Draw the installation* has the symbols (sockets, switches,
lights, appliances) and a circuit chooser. Click a symbol, or drag it to where it sits, and it is created on the chosen circuit and
placed on the plan in one step; the schema gets the circuit, the cable (sized for the breaker) and the numbered point. The first
symbol on a blank document also creates the distribution board with a 30 mA differential and a first circuit; *New circuit* adds
more. One undo removes the symbol, its cable and its place on the plan together. Selecting a symbol on the plan makes its
circuit the active one, and *Connect after the selected symbol* (on by default after a switch) puts the next symbol on the same point,
so a light placed after its switch forms one switch-and-light point in the schema.
