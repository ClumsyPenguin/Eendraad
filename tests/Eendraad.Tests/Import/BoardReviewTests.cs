using Eendraad.Core.Import;

namespace Eendraad.Tests.Import;

public class BoardReviewTests
{
    const string Json = """
    { "remarks": "bottom row hidden", "differentials": [ { "rating_a": 40, "type": "type a", "circuits": [
        { "name": "Keuken", "rating_a": 20, "curve": "c", "uncertain": ["rating_a"],
          "points": [ { "items": [ { "kind": "Contactdoos", "count": 2 } ] }, { "items": [ { "kind": "Schakelaar" }, { "kind": "Lichtpunt", "type": "Spot" } ] } ] },
        { "name": "Bord", "rating_a": 32, "feeds": [ { "sensitivity_ma": 30, "rating_a": 25, "type": "Type A", "circuits": [ { "name": "Poort", "rating_a": 16 } ] } ] },
        { "name": "Spook", "curve": "Z" } ] } ] }
    """;

    static BoardReview Review() => new(BoardDescription.Parse(Json));

    [Fact]
    public void ListsEverythingInOrderAndCountsWhatIsOpen()
    {
        var r = Review();
        Assert.Equal(new[] { 0, 1, 1, 2, 3, 1 }, r.Rows.Select(x => x.Depth).ToArray());
        Assert.Equal("bottom row hidden", r.Remarks);
        Assert.Equal("Type A", r.Rows[0]["type"].Value);
        Assert.True(r.Rows[0]["sensitivity_ma"].NeedsCheck);                 // not read
        Assert.True(r.Rows[1]["rating_a"].NeedsCheck);                       // read, but uncertain
        Assert.Equal("", r.Rows[5]["curve"].Value);                          // not a curve, so not shown as one
        Assert.True(r.Rows[5]["rating_a"].NeedsCheck);
        Assert.Equal(3, r.Open);
        Assert.Equal("1: 2x Stopcontact · 2: Schakelaar, Lichtpunt Spot", r.Rows[1].Symbols);
    }

    [Fact]
    public void AValueIsCheckedByConfirmingOrCorrectingItNotByPassingThroughIt()
    {
        var r = Review();
        var rating = r.Rows[1]["rating_a"];
        Assert.True(rating.Set("20"));                                       // leaving the box unchanged is not a check
        Assert.True(rating.NeedsCheck);
        Assert.False(rating.Set("20A"));                                     // not a number: refused, nothing changes
        Assert.Equal("20", rating.Value);
        Assert.True(rating.Confirm());
        Assert.False(rating.NeedsCheck);

        var sensitivity = r.Rows[0]["sensitivity_ma"];
        Assert.False(sensitivity.Confirm());                                 // "correct" says nothing about an empty value
        Assert.True(sensitivity.NeedsCheck);
        Assert.True(sensitivity.Set("300"));
        Assert.False(sensitivity.NeedsCheck);
        Assert.Equal(1, r.Open);
        Assert.False(r.Rows[0].CanSkip);
        r.Rows[5].Skipped = true;
        Assert.Equal(0, r.Open);
    }

    [Fact]
    public void WhatWasCheckedIsFactAndWhatWasNotStaysMarked()
    {
        var r = Review();
        r.Rows[0]["sensitivity_ma"].Set("300");
        r.Rows[5].Skipped = true;
        var board = r.ToDescription();
        var main = board.Differentials.Single();
        Assert.Equal(300, main.SensitivityMa!.Value);
        Assert.Equal(new[] { "Keuken", "Bord" }, main.Circuits.Select(c => c.Name).ToArray());
        Assert.Equal(new[] { "rating_a" }, main.Circuits[0].Uncertain.ToArray());
        Assert.Equal(2, main.Circuits[0].Points.Count);                      // the symbols come along untouched
        Assert.Equal("Poort", main.Circuits[1].Feeds.Single().Circuits.Single().Name);

        var arei = AreiBuilder.Build(DiagramReader.Read(BoardImporter.Build(board)));
        var open = AreiChecks.Run(arei, null).Where(f => f.Message.Contains("Not checked since the import")).ToList();
        Assert.Equal(arei.Circuits.Single(c => c.Name == "Keuken").Breaker.Id, open.Single().NodeId);
        Assert.Contains("Rating (A)", open.Single().Message);
    }
}
