# .draad format notes

Plain UTF-8 XML, CRLF line endings, root `<Document>`. Observed from sample files.

Root attributes (observed): Version, Datum, PrintDatum, PrintVersie, VersieAutomatisch,
LijstKringenSorteerMethode, AutoPaginaEendraadschema, Papierformaat, PrintLijstKringen,
SymbolenInMateriaallijst.

Root children: `RootNodes`, `Installateur`, `Controleorganisme`, `Klant`, `Gebruiker`, `Grondplan`.

- `RootNodes` / `StartNode[@Id]`: single-line diagram tree. Nodes nest via `Children`
  (main path) and `Satellites` (side branches).
- Diagram node elements (observed): Leiding, AutomatischeSchakelaar, Verdeelbord, Teller,
  DomoticaModule, Zonnepaneel, Motor, Aarding, Nota, Contactdoos, Schakelaar, Lichtpunt, Toestel.
  Each has an `Id` attribute plus type-specific attributes (e.g. Leiding: GeleiderType,
  GeleiderDoorsnede, AantalGeleiders, InBuis, Plaatsing; AutomatischeSchakelaar: NaamKring,
  NominaleStroomsterkte, Uitschakelcurve, Kortsluitstroom).
- `Grondplan` (floor plan): `GrondplanPage` > `GrondplanNodes`/`GrondplanElementen`, with
  Muur (P1,P2), Deur, Raam (Width), Figuur, `Position`, `Rotation`, `NodeId` linking to diagram nodes.
- Party blocks (Installateur, Klant, ...): Naam + Adres (Straat, Postcode, Gemeente, Land).

The reader preserves unknown elements/attributes so files round-trip unchanged.
