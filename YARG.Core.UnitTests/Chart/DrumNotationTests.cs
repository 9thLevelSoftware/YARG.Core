using NUnit.Framework;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.Chart;

public class DrumNotationTests
{
    private const int SNARE = 1;
    private const int KICK = 0;

    private static List<DrumNotationMeasure> Write(string timeSignatures, params (uint Tick, int Note)[] notes)
    {
        string chart = "[Song]\n{\n  Resolution = 480\n}\n[SyncTrack]\n{\n" + timeSignatures + "\n  0 = B 120000\n}\n" +
            "[Events]\n{\n}\n[ExpertDrums]\n{\n" + string.Join("\n", notes.Select(i => $"  {i.Tick} = N {i.Note} 0")) + "\n}\n";
        // Notes this close together would otherwise be snapped into chords
        var settings = ParseSettings.Default_Chart with { DrumsType = DrumsType.FourLane, NoteSnapThreshold = 0 };
        var song = SongChart.FromDotChart(settings, chart.AsSpan());
        return DrumNotation.Create(song.ProDrums.GetDifficulty(Difficulty.Expert), song.SyncTrack);
    }

    private static List<DrumNotationMeasure> Snares(params uint[] ticks) =>
        Write("  0 = TS 4", ticks.Select(i => (i, SNARE)).ToArray());

    /// <summary>For example "8. r16 3:8", with r for rests, . for dots, 3: for triplets and ~ for approximate ones.</summary>
    private static string Text(IEnumerable<DrumNotationSymbol> symbols) => string.Join(" ", symbols.Select(i =>
        i.IsMeasureRest ? "rest" :
        $"{(i.IsRest ? "r" : "")}{(i.IsTriplet ? "3:" : "")}{i.Value}{(i.IsDotted ? "." : "")}{(i.IsApproximate ? "~" : "")}"));

    [TestCase("4 4 4 4", 0u, 480u, 960u, 1440u)]
    [TestCase("4 r4 4 r4", 0u, 960u)]
    [TestCase("r2 4 r4", 960u)]
    [TestCase("4 r4 r2", 0u)]
    [TestCase("8 8 r4 r2", 0u, 240u)]
    [TestCase("16 16 16 16 r4 r2", 0u, 120u, 240u, 360u)]
    [TestCase("8. 16 r4 r2", 0u, 360u)]
    [TestCase("r8 8 r4 r2", 240u)]
    [TestCase("r16 8 16 r4 r2", 120u, 360u)]
    [TestCase("r8 r16 16 r4 r2", 360u)]
    [TestCase("3:8 3:8 3:8 r4 r2", 0u, 160u, 320u)]
    [TestCase("3:4 3:8 r4 r2", 0u, 320u)]
    [TestCase("r3:8 3:8 3:8 r4 r2", 160u, 320u)]
    [TestCase("32 32 16 8 r4 r2", 0u, 60u, 120u, 240u)]
    public void Rhythms(string expected, params uint[] ticks)
    {
        Assert.That(Text(Snares(ticks).Single().Hands), Is.EqualTo(expected));
    }

    [Test]
    public void HandsAndFeet_AreWrittenSeparately()
    {
        var measure = Write("  0 = TS 4", (0, KICK), (0, SNARE), (240, KICK), (480, SNARE)).Single();
        Assert.That(Text(measure.Hands), Is.EqualTo("4 4 r2"));
        Assert.That(Text(measure.Feet), Is.EqualTo("8 8 r4 r2"));
    }

    [Test]
    public void EmptyMeasures_AreWholeRests()
    {
        var measures = Snares(0, 1920 * 2);
        Assert.That(measures.Select(i => Text(i.Hands)), Is.EqualTo(new[] { "4 r4 r2", "rest", "4 r4 r2" }));
        Assert.That(measures.Select(i => Text(i.Feet)), Is.All.EqualTo("rest"));
    }

    [Test]
    public void SongEnd_AddsEmptyMeasures()
    {
        var syncTrack = new SyncTrack(480);
        syncTrack.TimeSignatures.Add(new TimeSignatureChange(4, 4, 0, 0, 0, 0, 0, 0));
        var chart = new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert);
        Assert.That(DrumNotation.Create(chart, syncTrack, 1920 * 3), Has.Count.EqualTo(4));
    }

    [Test]
    public void CompoundTime_HasDottedBeats()
    {
        var measures = Write("  0 = TS 6 3", (0, SNARE), (720, SNARE), (960, SNARE), (1200, SNARE), (1440, SNARE), (1680, SNARE));
        Assert.That(measures.Select(i => Text(i.Hands)), Is.EqualTo(new[] { "4. 8 8 8", "8 4 r4." }));
    }

    [Test]
    public void SlightlyOffNotes_AreWrittenOnTheGridButKeepTheirTicks()
    {
        // Early for the second beat and the second measure
        var measures = Snares(2, 477, 1919);
        Assert.That(measures.Select(i => Text(i.Hands)), Is.EqualTo(new[] { "4 4 r2", "4 r4 r2" }));

        var symbols = measures.SelectMany(i => i.Hands).Where(i => !i.IsRest).ToList();
        Assert.That(symbols.Select(i => i.Tick), Is.EqualTo(new uint[] { 0, 480, 1920 }));
        Assert.That(symbols.Select(i => i.Notes.Single().Tick), Is.EqualTo(new uint[] { 2, 477, 1919 }));
    }

    [Test]
    public void OffGridNotes_AreMarkedAsApproximate()
    {
        // A fifth of a beat
        var symbols = Snares(0, 96, 192, 288, 384).Single().Hands;
        Assert.That(symbols.Where(i => !i.IsRest).Sum(i => i.Notes.Count), Is.EqualTo(5));
        Assert.That(symbols.Any(i => i.IsApproximate));
    }

    [Test]
    public void ShortenedMeasures_EndAtTheNewTimeSignature()
    {
        var measures = Write("  0 = TS 4\n  720 = TS 3", (0, SNARE), (480, SNARE), (720, SNARE));
        Assert.That(measures.Select(i => (i.Tick, i.TickEnd)), Is.EqualTo(new[] { (0u, 720u), (720u, 2160u) }));
        Assert.That(measures.Select(i => Text(i.Hands)), Is.EqualTo(new[] { "4 8", "4 r4 r4" }));
    }

    [TestCase("  0 = TS 4", 1920)]
    [TestCase("  0 = TS 7 3", 1680)]
    [TestCase("  0 = TS 12 3", 2880)]
    [TestCase("  0 = TS 5", 2400)]
    public void AnyNotes_FillEachMeasureAndAreKeptOnce(string timeSignature, int measureTicks)
    {
        var random = new Random(1);
        for (int round = 0; round < 200; round++)
        {
            int[] steps = { 1, 7, 40, 60, 80, 120, 160, 240 };
            int step = steps[random.Next(steps.Length)];
            var notes = Enumerable.Range(0, random.Next(1, 60))
                .Select(_ => ((uint) (random.Next(measureTicks * 3 / step) * step), random.Next(2)))
                .Distinct().OrderBy(i => i.Item1).ToArray();
            var measures = Write(timeSignature, notes);

            var written = measures.SelectMany(i => i.Hands.Concat(i.Feet)).SelectMany(i => i.Notes)
                .Select(i => (i.Tick, i.Pad)).ToList();
            Assert.That(written, Is.EquivalentTo(notes.Select(i => (i.Item1, i.Item2))));

            foreach (var voice in measures.SelectMany(i => new[] { i.Hands, i.Feet }).Where(i => !i[0].IsMeasureRest))
            {
                double length = voice.Sum(i => 1920.0 / i.Value * (i.IsDotted ? 1.5 : 1) * (i.IsTriplet ? 2 / 3.0 : 1));
                Assert.That(length, Is.EqualTo(measureTicks).Within(0.001), Text(voice));
                Assert.That(voice.Select(i => i.Tick), Is.Ordered.Ascending);
            }
        }
    }

    [Test]
    public void StaffPositions_AreDifferentForEachPad()
    {
        for (var pad = FourLaneDrumPad.Kick; pad <= FourLaneDrumPad.GreenCymbal; pad++)
        {
            Assert.That(DrumNotation.GetPad(DrumNotation.GetStaffPosition(pad)), Is.EqualTo(pad));
        }

        Assert.That(DrumNotation.GetPad(0), Is.Null);
    }
}
