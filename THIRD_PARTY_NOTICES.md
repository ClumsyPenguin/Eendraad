# Third-party notices

## openscad-AREI (MIT)

The geometry of some single-line symbols (socket, boiler, fluorescent tube) follows the
AREI symbol library by Stein Heselmans, <https://github.com/SteinHeselmans/openscad-AREI>.
The shapes were re-drawn in this project's own drawing code; no source file was copied.

    The MIT License (MIT)

    Copyright (c) 2016 Stein Heselmans

    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to deal
    in the Software without restriction, including without limitation the rights
    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:

    The above copyright notice and this permission notice shall be included in
    all copies or substantial portions of the Software.

    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
    SOFTWARE.

## Libraries shipped with the program (MIT)

- **Avalonia** <https://github.com/AvaloniaUI/Avalonia>: Copyright (c) AvaloniaUI OÜ, All Rights Reserved
- **SkiaSharp** <https://github.com/mono/SkiaSharp>: Copyright (c) 2015-2016 Xamarin, Inc.; Copyright (c) 2017-2018 Microsoft Corporation
- **ClosedXML** <https://github.com/ClosedXML/ClosedXML>: Copyright (c) 2016 ClosedXML
- **Docnet.Core** <https://github.com/GowenGit/docnet>: Copyright (c) 2018 Modestas Petravicius

Each of these is licensed under the MIT terms printed above under openscad-AREI, with its own copyright notice as listed here.

## PDF import

- **pdf.js** (Mozilla, Apache-2.0), bundled in the browser build under `src/Eendraad.Browser/wwwroot/pdfjs` (its licence file is next to it),
  reads PDFs in a web page.
- **Docnet.Core** (MIT) with **PDFium** (BSD-3-Clause / Apache-2.0) reads PDFs in the desktop app (`src/Eendraad.Pdf`).

## Not used

A KiCad AREI symbol library exists (`lfelten/arei`) but is GPL-3.0 and therefore is not included here.

## Fonts for the demo landing page (SIL Open Font License 1.1)

`docs/site/fonts/` holds the latin subsets (woff2) of Chakra Petch (copyright 2018 The Chakra Petch Project Authors), IBM Plex Sans and
IBM Plex Mono (copyright IBM Corp.), taken from the Fontsource packages. The licence text of each is next to the files (`LICENSE-*.txt`).
