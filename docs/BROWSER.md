# Running in a browser (spike)

`src/Eendraad.Browser` runs the same application in a web page, for example on an iPad with an Apple Pencil. It is a thin host:
the views and all logic are shared with the desktop app through `Eendraad.App` and `Eendraad.Core`.

## Run it

One time, install the WebAssembly build tools (needs an admin password): `sudo dotnet workload install wasm-tools`.

    cd src/Eendraad.Browser
    dotnet run            # prints http://127.0.0.1:<port>/

In **Rider** (or Visual Studio) pick the `Eendraad.Browser` run configuration (it comes from `Properties/launchSettings.json`)
and run it: it starts the dev server and opens `http://localhost:5235`. The workload above is needed once; without it that project
fails to build, which is why the CI builds the desktop app and the tests instead of the whole solution.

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
  handed over with `FileDelivery` as a download (`Download.cs` + `main.js`).
- **Nothing is lost on reload.** `PersistentFiles` mirrors the program's files (settings, recent files, favorites, opened and saved
  documents) into the browser's IndexedDB and restores them at the next start. Unsaved work is autosaved every few seconds
  (`MainView.EnableAutosave`) and comes back as an unsaved document ("Restored your unsaved work."). Data is per browser and
  per address, and clearing site data removes it.
- **Touch and pen.** A finger pans on empty canvas, and also when a drawing tool is active (fingers never draw). A pen never pans: it
  draws, selects and drags. Handles and label areas are bigger while a finger or pen is in use, and buttons, drop-downs and
  tabs are taller in the browser. A symbol's centre wins over a nearby label.
- Release build: about 29 MB uncompressed, 7.5 MB with brotli.

## Speed

The drawing code is the heavy part, and where it runs matters most. Measured in Chrome with a real 185-node house document:

| | interpreter (debug, release, `dotnet run`) | AOT (`dotnet publish -c Release`) |
|---|---|---|
| floor plan frame while dragging | about 19-21 ms | about 2 ms |
| open the document | about 107-158 ms | about 53 ms |
| floor plan tab refresh | about 65-107 ms | about 10 ms |
| download (brotli) / publish time | 7.5 MB / seconds | 14.6 MB / about 3.5 min |

- `dotnet run` and the Rider run configuration use the interpreter, so panning and dragging feel heavier there than in a published build.
- To try the fast build: `dotnet publish src/Eendraad.Browser -c Release -o out` and serve `out/wwwroot` with any static web server.
- The code is also kept cheap for the interpreter: laid-out text and brushes are
  cached, hidden tabs are refreshed when they are shown, and `?perf=1` on the address prints timings to the browser console.

## Checked in Chrome (not yet on an iPad)

Open, edit with a pen-type pointer, reload and get the work back; PDF and Excel export as downloads (the Excel file is the same
size as the desktop one for the same document); the floor plan, schema and palettes. A real iPad has not been tried.

## Not done yet

- testing on a real iPad (Safari): memory limits, the Pencil, pinch zoom and two-finger pan (the gesture code exists but was not tried
  with real touch input), downloads, rejecting a resting palm while the pen is in use
- the 9 px (mouse) resize handles are 18 px for fingers, but the schema and floor plan have no touch-specific layout otherwise

## Demo on GitHub Pages

`.github/workflows/pages.yml` builds the AOT browser app and publishes it under `/app/`, with the landing page from `docs/site` at the root,
to GitHub Pages (`https://<owner>.github.io/<repo>/`). Everything the page loads uses relative paths, so it works under the repository sub-path.

One-time setup: Settings > Pages > Source: **GitHub Actions**. Then run the workflow from the Actions tab. Files are saved in each visitor's own browser storage only.

## Installable and offline (PWA)

The browser app is an installable web app: `manifest.webmanifest` (name, icons, standalone display) and `service-worker.js` (offline cache).
On an iPad use Share > Add to Home Screen; Chrome and Edge offer Install. Installed apps are also exempt from Safari clearing site data
after a few weeks of not visiting, which protects the files kept in the browser.

- After one online visit the app starts without a network. Pictures, the PDF import library (pdf.js) and similar files that were not used yet are
  cached the first time they are needed.
- The page, `main.js` and the manifest are fetched from the network first, so a new deployment is never mixed with an old page. The runtime files
  carry a content hash in their name and are served from the cache first. The cache is named after the build (the Pages workflow writes the
  commit into `service-worker.js`), and a new worker removes older caches when it takes over, which happens the next time the app is opened with no
  old tab left. An edit in progress is never reloaded under you.
- Avalonia's own worker (`avalonia-sw.js`, for streamed downloads) is included by `service-worker.js`, because only one worker can own a scope.
- The worker is not registered on localhost, where a cache gets in the way of development. Add `?sw=1` to the address to test it. To try the
  offline behaviour: `dotnet publish src/Eendraad.Browser -c Release -o out`, replace `__BUILD_ID__` in `out/wwwroot/service-worker.js`, serve `out/wwwroot`,
  open `http://localhost:<port>/?sw=1`, wait for the app, stop the server and reload.
