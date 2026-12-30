using NUnit.Framework;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.Chart;

public class DrumNotationLayoutTests
{
    private const float WIDTH = 90f;

    private static InstrumentDifficulty<DrumNote> CreateChart(int seed)
    {
        var random = new Random(seed);
        var notes = new List<DrumNote>();
        for (uint tick = 0; tick < 1920 * 12; tick += (uint) (random.Next(1, 5) * 120))
        {
            DrumNote? chord = null;
            foreach (int pad in Enumerable.Range(0, 8).Where(_ => random.Next(4) == 0))
            {
                var note = new DrumNote(pad, (DrumNoteType) random.Next(3), DrumNoteFlags.None, NoteFlags.None, tick / 960.0, tick);
                if (chord is null)
                {
                    chord = note;
                    notes.Add(note);
                }
                else
                {
                    chord.AddChildNote(note);
                }
            }
        }

        return new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert, notes, new(), new());
    }

    private static DrumNotationLayout CreateLayout(InstrumentDifficulty<DrumNote> chart, float width = WIDTH)
    {
        var syncTrack = new SyncTrack(480);
        syncTrack.Tempos.Add(new TempoChange(120, 0, 0));
        syncTrack.TimeSignatures.Add(new TimeSignatureChange(4, 4, 0, 0, 0, 0, 0, 0));
        return DrumNotationLayout.Create(DrumNotation.Create(chart, syncTrack), 480, width);
    }

    [Test]
    public void EveryNote_HasOneHeadAtItsPad([Range(0, 9)] int seed)
    {
        var chart = CreateChart(seed);
        var layout = CreateLayout(chart);
        var heads = layout.Systems.SelectMany(i => i.Heads).ToList();
        var notes = chart.Notes.SelectMany(i => i.ChildNotes.Append(i)).ToList();

        Assert.That(heads.Select(i => i.Note), Is.EquivalentTo(notes));
        foreach (var head in heads)
        {
            Assert.That(DrumNotation.GetPad((int) Math.Round(head.Y * 2)), Is.EqualTo((FourLaneDrumPad) head.Note.Pad));
        }
    }

    [Test]
    public void Lines_FollowEachOtherAndStayInBounds([Range(0, 9)] int seed)
    {
        var layout = CreateLayout(CreateChart(seed));
        var systems = layout.Systems;
        Assert.That(systems.Count, Is.GreaterThan(1));
        Assert.That(systems[0].Tick, Is.Zero);
        for (int i = 0; i < systems.Count; i++)
        {
            var system = systems[i];
            if (i > 0)
            {
                Assert.That(system.Tick, Is.EqualTo(systems[i - 1].TickEnd));
            }

            Assert.That(system.Bars.Max(b => b.Right), Is.LessThanOrEqualTo(WIDTH + 0.01f));
            Assert.That(system.Bars.All(b => b.Left < b.Right && b.Bottom < b.Top));
            Assert.That(system.Bars.Concat(system.Glyphs.Select(g => new DrumNotationBar(g.X, g.Y, g.X, g.Y)))
                .All(b => b.Bottom >= layout.Bottom && b.Top <= layout.Top));
        }
    }

    [Test]
    public void PositionsAndTicks_ConvertBothWays()
    {
        var layout = CreateLayout(CreateChart(1));
        foreach (var system in layout.Systems)
        {
            float previous = float.MinValue;
            for (uint tick = system.Tick; tick < system.TickEnd; tick += 60)
            {
                float x = system.GetX(tick);
                Assert.That(x, Is.GreaterThan(previous));
                Assert.That(system.GetTick(x), Is.EqualTo(tick).Within(1));
                Assert.That(layout.Systems[layout.FindSystem(tick)], Is.SameAs(system));
                previous = x;
            }
        }
    }

    [Test]
    public void NarrowLines_StillHoldOneMeasureEach()
    {
        var systems = CreateLayout(CreateChart(1), 20f).Systems;
        Assert.That(systems.All(i => i.TickEnd - i.Tick == 1920));
    }

    [Test]
    public void SignsAboveAndBelowTheStaff_GetEnoughRoom()
    {
        const char TRIPLET = '\uE883';

        var notes = new List<DrumNote>();
        for (uint tick = 0; tick < 480; tick += 160)
        {
            var crash = new DrumNote(FourLaneDrumPad.GreenCymbal, DrumNoteType.Accent, DrumNoteFlags.None, NoteFlags.None, tick / 960.0, tick);
            crash.AddChildNote(new DrumNote(FourLaneDrumPad.YellowCymbal, DrumNoteType.Accent, DrumNoteFlags.OpenHiHat, NoteFlags.None, tick / 960.0, tick));
            crash.AddChildNote(new DrumNote(FourLaneDrumPad.Kick, DrumNoteType.Accent, DrumNoteFlags.None, NoteFlags.None, tick / 960.0, tick));
            notes.Add(crash);
        }

        var plain = CreateLayout(new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert));
        var layout = CreateLayout(new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert, notes, new(), new()));
        var triplets = layout.Systems[0].Glyphs.Where(i => i.Character == TRIPLET).ToList();

        Assert.That(triplets.Count, Is.EqualTo(2));
        Assert.That(triplets.Max(i => i.Y) + 1.5f, Is.LessThan(layout.Top));
        Assert.That(triplets.Min(i => i.Y), Is.GreaterThan(layout.Bottom));
        Assert.That(layout.Height, Is.GreaterThan(plain.Height));
    }

    [Test]
    public void EmptyChart_IsOneEmptyMeasure()
    {
        var chart = new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert);
        var system = CreateLayout(chart).Systems.Single();
        Assert.That(system.TickEnd, Is.EqualTo(1920));
        Assert.That(system.Heads, Is.Empty);
    }
}
