using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Eendraad.UiTests;

/// <summary>Small Playwright-style helpers: find controls, click, drag, type, screenshot.</summary>
public static class Ui
{
    public const string SampleXml = """
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-01-02T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.test">
          <RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                  <Contactdoos Id="c1" Aantal="Twee"/>
                </Children></Leiding></Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></Teller></Children></StartNode></RootNodes>
          <Installateur><Naam>Test BV</Naam></Installateur><Klant><Naam>Jan</Naam></Klant><Controleorganisme/><Gebruiker/>
          <Grondplan><Pages><GrondplanPage Id="p"><Muren/><GrondplanElementen>
            <Muur><P1 X="1000" Y="1000"/><P2 X="6000" Y="1000"/></Muur>
          </GrondplanElementen><GrondplanNodes><GrondplanNode><NodeId>c1</NodeId><Position X="3000" Y="2500"/><Rotation>0</Rotation></GrondplanNode></GrondplanNodes></GrondplanPage></Pages>
          <Breedte>8000</Breedte><Hoogte>6000</Hoogte></Grondplan>
        </Document>
        """;

    /// <summary>A small but complete demo installation (two circuits, one room) for documentation screenshots.</summary>
    public const string DemoXml = """
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-03-01T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.demo" LijstKringenSorteerMethode="Alfabetisch">
          <RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten living" NominaleStroomsterkte="20" Uitschakelcurve="C" Kortsluitstroom="3000"><Children>
                <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                  <Contactdoos Id="c1" Aantal="Twee"><Satellites><Nota Id="n1" Tekst="Living"/></Satellites></Contactdoos>
                  <Contactdoos Id="c2"><Satellites><Nota Id="n2" Tekst="Living"/></Satellites></Contactdoos>
                </Children></Leiding></Children></AutomatischeSchakelaar>
              <AutomatischeSchakelaar Id="b2" NaamKring="Licht living" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                <Leiding Id="l2" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="1,5"><Children>
                  <Schakelaar Id="sw" Type="Wissel"><Children><Lichtpunt Id="li" Aantal="4" Type="Spot"><Satellites><Nota Id="n3" Tekst="Living"/></Satellites></Lichtpunt></Children></Schakelaar>
                </Children></Leiding></Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></Teller></Children></StartNode>
          <StartNode Id="s2"><Children><Nota Id="room" Tekst="Living" TekstGrootte="4"/></Children></StartNode></RootNodes>
          <Installateur><Naam>Voorbeeld Elektro BV</Naam><Adres><Straat>Industrielaan 5</Straat><Postcode>9000</Postcode><Gemeente>Gent</Gemeente></Adres></Installateur>
          <Klant><Naam>Jan Janssens</Naam><Adres><Straat>Dorpsstraat</Straat><Nummer>12</Nummer><Postcode>2000</Postcode><Gemeente>Antwerpen</Gemeente></Adres></Klant><Controleorganisme/><Gebruiker/>
          <Grondplan><Pages><GrondplanPage Id="p"><Muren/><GrondplanElementen>
            <Muur><P1 X="2000" Y="1500"/><P2 X="9000" Y="1500"/></Muur><Muur><P1 X="9000" Y="1500"/><P2 X="9000" Y="6500"/></Muur>
            <Muur><P1 X="9000" Y="6500"/><P2 X="2000" Y="6500"/></Muur><Muur><P1 X="2000" Y="6500"/><P2 X="2000" Y="1500"/></Muur>
            <Raam Breedte="140"><P1 X="4000" Y="1500"/><P2 X="6000" Y="1500"/></Raam>
            <Deur Breedte="140" Type="RechtsDraaiend" Gespiegeld="Nee"><P1 X="2000" Y="4000"/><P2 X="2000" Y="5000"/></Deur>
          </GrondplanElementen><GrondplanNodes>
            <GrondplanNode><NodeId>room</NodeId><Position X="5500" Y="4000"/><Rotation>0</Rotation></GrondplanNode>
            <GrondplanNode><NodeId>c1</NodeId><Position X="2600" Y="2000"/><Rotation>0</Rotation></GrondplanNode>
            <GrondplanNode><NodeId>c2</NodeId><Position X="8400" Y="2000"/><Rotation>0</Rotation></GrondplanNode>
            <GrondplanNode><NodeId>li</NodeId><Position X="5500" Y="3200"/><Rotation>0</Rotation></GrondplanNode>
            <GrondplanNode><NodeId>sw</NodeId><Position X="2600" Y="4800"/><Rotation>0</Rotation></GrondplanNode>
          </GrondplanNodes></GrondplanPage></Pages><Breedte>12000</Breedte><Hoogte>9000</Hoogte></Grondplan>
        </Document>
        """;

    public static string WriteDemo()
    {
        var path = Path.Combine(Path.GetTempPath(), $"demo-{Guid.NewGuid():N}.draad");
        File.WriteAllText(path, DemoXml);
        return path;
    }

    public static string WriteWithNotesFile() => WriteXml(SampleXml.Replace("<Contactdoos Id=\"c1\" Aantal=\"Twee\"/>",
        "<Contactdoos Id=\"c1\" Aantal=\"Twee\"><Satellites><Nota Id=\"n1\" Tekst=\"Keuken\"/></Satellites></Contactdoos><Nota Id=\"bn\" Tekst=\"Bord garage\"/>"));

    public static string WriteXml(string xml)
    {
        var path = Path.Combine(Path.GetTempPath(), $"eendraad-ui-{Guid.NewGuid():N}.draad");
        File.WriteAllText(path, xml);
        return path;
    }

    public static string WriteSample()
    {
        var path = Path.Combine(Path.GetTempPath(), $"eendraad-ui-{Guid.NewGuid():N}.draad");
        File.WriteAllText(path, SampleXml);
        return path;
    }

    public static MainWindow OpenApp(string? file = null, string tab = "Schema", double width = 1300, double height = 800)
    {
        var w = new MainWindow { Width = width, Height = height };
        w.Show();
        if (file != null) w.OpenFile(file);
        Settle();
        if (tab != "Schema") w.SelectTab(tab);   // the app starts on the Schema tab
        return w;
    }

    public static void Settle() { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }

    /// <summary>Finds a control by name anywhere in the window, including inside the tab controls (each has its own name scope).</summary>
    public static T Find<T>(this Window w, string name) where T : Control =>
        w.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named '{name}'");

    public static Point CenterIn(this Control c, Window w)
    {
        var p = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w);
        return p ?? throw new InvalidOperationException($"{c.Name} is not visible");
    }

    /// <summary>Scrolls a point of a scrolled control into view, then returns it in window coordinates.</summary>
    public static Point PointIn(this Control c, Point local, Window w)
    {
        c.BringIntoView(new Rect(local.X - 60, local.Y - 30, 120, 60));
        Settle();
        return c.TranslatePoint(local, w) ?? throw new InvalidOperationException("not visible");
    }

    public static void Click(this Window w, Point p)
    {
        w.MouseMove(p); w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Settle();
    }

    public static void Click(this Window w, Control c) { c.BringIntoView(); Settle(); w.Click(c.CenterIn(w)); }

    public static void Drag(this Window w, Point from, Point to)
    {
        w.MouseMove(from); w.MouseDown(from, MouseButton.Left);
        for (var i = 1; i <= 5; i++) w.MouseMove(new Point(from.X + (to.X - from.X) * i / 5, from.Y + (to.Y - from.Y) * i / 5));
        w.MouseUp(to, MouseButton.Left); Settle();
    }

    /// <summary>Types into a TextBox as a user would: focus, select all, type, then leave the field.</summary>
    public static void TypeInto(this Window w, TextBox box, string text, Control leaveTo)
    {
        w.Click(box);
        box.SelectAll();
        w.KeyTextInput(text);
        w.Click(leaveTo);   // moving focus away commits the edit
        Settle();
    }

    /// <summary>Selects a tab by its header text, like clicking it.</summary>
    public static void SelectTab(this Window w, string header)
    {
        var tabs = w.Descendants<TabControl>().First();
        var item = tabs.Items.OfType<TabItem>().First(t => t.Tag as string == header || t.Header as string == header);
        tabs.SelectedItem = item;
        Settle();
    }

    public static IEnumerable<T> Descendants<T>(this Control c) where T : Control => c.GetVisualDescendants().OfType<T>();

    public static string Screenshot(this Window w, string name)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "artifacts");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".png");
        Settle();
        w.CaptureRenderedFrame()!.Save(path);
        return path;
    }
}
