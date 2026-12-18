# Running in a browser (spike)

`src/Eendraad.Browser` runs the same application in a web page, for example on an iPad with an Apple Pencil. It is a thin host:
the views and all logic are shared with the desktop app through `Eendraad.App` and `Eendraad.Core`.

## Run it

One time, install the WebAssembly build tools (needs an admin password): `sudo dotnet workload install wasm-tools`.

    cd src/Eendraad.Browser
    dotnet run            # prints http://127.0.0.1:<port>/

The browser project is not part of `Eendraad.slnx`, so the normal build and the CI do not need the workload.

## What was checked (in Chrome, driven over the DevTools protocol)

- the whole window loads and draws: toolbar, tabs, side panel, symbol and furniture palettes
- New, and Open (the file picker was replaced by a stand-in, since a script cannot operate a native dialog)
- schema preview, floor plan and the Skia drawing of symbols run inside WebAssembly
- Export PDF produces a real PDF (2 pages for an empty document); exports and saves arrive as ordinary downloads
- dragging a floor plan symbol with a pen-type pointer moves it, marks the document unsaved and fills the undo stack

## How it differs from the desktop app

- There are no system fonts, so the bundled Inter font is used for the preview and the PDF (`Fonts.Use` in `App.axaml.cs`).
- There are no separate windows: the "save changes?" question is shown inside the view.
- There is no real file system: an opened file is copied into the browser's temporary storage, and files that are written are
  handed over with `FileDelivery` as a download (`Download.cs` + `main.js`). Recent files, favorites and settings are kept
  in memory only and are lost on reload.
- Release build: about 29 MB uncompressed, 7.5 MB with brotli.

## Not done yet (needed before real iPad use)

- keep documents, settings and favorites between visits (browser storage)
- touch targets (the 9 px resize handles are too small for fingers) and two-finger pan / pinch zoom
- Excel export in WebAssembly was not tried
- testing on a real iPad (Safari): memory limits, the Pencil, the download of files
- installable offline web app (PWA) and hosting
