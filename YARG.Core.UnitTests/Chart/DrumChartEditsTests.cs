using Newtonsoft.Json;
using NUnit.Framework;
using YARG.Core.Chart;
using YARG.Core.Chart.Hashing;

namespace YARG.Core.UnitTests.Chart;

public class DrumChartEditsTests
{
    // Star power covers 480-1440 and a solo covers 480-960. Expert only, with a snare every beat, a hi-hat and kick
    // on the first beat, and a tom on 1920
    private const string CHART = """
        [Song]
        {
          Resolution = 480
        }
        [SyncTrack]
        {
          0 = TS 4
          0 = B 120000
        }
        [Events]
        {
        }
        [ExpertDrums]
        {
          0 = N 0 0
          0 = N 1 0
          0 = N 2 0
          0 = N 66 0
          480 = N 1 0
          480 = S 2 960
          480 = E solo
          960 = N 1 0
          960 = E soloend
          1920 = N 2 0
        }
        """;

    private static SongChart Load() => SongChart.FromDotChart(
        ParseSettings.Default_Chart with { DrumsType = DrumsType.FourLane }, CHART.AsSpan());

    private static InstrumentDifficulty<DrumNote> Pro(SongChart chart, Difficulty difficulty = Difficulty.Expert) =>
        chart.ProDrums.GetDifficulty(difficulty);

    private static DrumNote? Find(InstrumentDifficulty<DrumNote> track, uint tick, FourLaneDrumPad pad)
    {
        foreach (var chord in track.Notes)
        {
            foreach (var note in chord.AllNotes)
            {
                if (note.Tick == tick && note.Pad == (int) pad)
                {
                    return note;
                }
            }
        }

        return null;
    }

    private static uint[] Ticks(InstrumentDifficulty<DrumNote> track) => track.Notes.Select(i => i.Tick).ToArray();

    [Test]
    public void Dynamics_ChangeTheMatchingNoteOnly()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.SetDynamics(480, FourLaneDrumPad.RedDrum, DrumNoteType.Ghost);
        edits.SetDynamics(0, FourLaneDrumPad.YellowCymbal, DrumNoteType.Accent, HiHatState.Open);
        edits.SetDynamics(5000, FourLaneDrumPad.RedDrum, DrumNoteType.Ghost);
        edits.ApplyTo(chart);

        var hat = Find(Pro(chart), 0, FourLaneDrumPad.YellowCymbal)!;
        Assert.Multiple(() =>
        {
            Assert.That(Find(Pro(chart), 480, FourLaneDrumPad.RedDrum)!.IsGhost);
            Assert.That(hat.IsAccent);
            Assert.That(hat.IsOpenHiHat);
            Assert.That(Find(Pro(chart), 0, FourLaneDrumPad.RedDrum)!.IsNeutral);
            Assert.That(Find(Pro(chart), 960, FourLaneDrumPad.RedDrum)!.IsNeutral);
            Assert.That(Ticks(Pro(chart)), Is.EqualTo(new uint[] { 0, 480, 960, 1920 }));
        });

        // The engine resets notes on a restart
        hat.ResetNoteState();
        Assert.That(hat.IsOpenHiHat);
    }

    [Test]
    public void Dynamics_ReachFourLaneAndExpertPlus()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.SetDynamics(0, FourLaneDrumPad.YellowCymbal, DrumNoteType.Ghost, HiHatState.Closed);
        edits.ApplyTo(chart);

        var fourLane = Find(chart.FourLaneDrums.GetDifficulty(Difficulty.Expert), 0, FourLaneDrumPad.YellowDrum)!;
        var expertPlus = Find(Pro(chart, Difficulty.ExpertPlus), 0, FourLaneDrumPad.YellowCymbal)!;
        Assert.That(fourLane.IsGhost && fourLane.IsClosedHiHat);
        Assert.That(expertPlus.IsGhost && expertPlus.IsClosedHiHat);
    }

    [Test]
    public void HiHat_IsIgnoredOnOtherPads()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.SetDynamics(1920, FourLaneDrumPad.YellowDrum, null, HiHatState.Open);
        edits.ApplyTo(chart);

        Assert.That(Find(Pro(chart), 1920, FourLaneDrumPad.YellowDrum)!.IsOpenHiHat, Is.False);
    }

    [Test]
    public void SetDynamics_KeepsTheOtherSetting()
    {
        var edits = new DrumChartEdits();
        edits.SetDynamics(0, FourLaneDrumPad.YellowCymbal, DrumNoteType.Ghost);
        edits.SetDynamics(0, FourLaneDrumPad.YellowCymbal, null, HiHatState.Open);

        Assert.That(edits.Dynamics, Has.Count.EqualTo(1));
        Assert.That(edits.Dynamics[0].Type, Is.EqualTo(DrumNoteType.Ghost));
        Assert.That(edits.Dynamics[0].HiHat, Is.EqualTo(HiHatState.Open));
    }

    [Test]
    public void AddNote_JoinsAChordOrMakesANewOne()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.AddNote(Difficulty.Expert, 960, FourLaneDrumPad.BlueCymbal);
        edits.AddNote(Difficulty.Expert, 1440, FourLaneDrumPad.GreenDrum);
        // Already there
        edits.AddNote(Difficulty.Expert, 0, FourLaneDrumPad.RedDrum);
        edits.SetDynamics(1440, FourLaneDrumPad.GreenDrum, DrumNoteType.Accent);
        edits.ApplyTo(chart);

        var track = Pro(chart);
        var tom = track.Notes[3];
        Assert.Multiple(() =>
        {
            Assert.That(Ticks(track), Is.EqualTo(new uint[] { 0, 480, 960, 1440, 1920 }));
            Assert.That(track.Notes[0].ChildNotes, Has.Count.EqualTo(2));
            Assert.That(track.Notes[2].ChildNotes, Has.Count.EqualTo(1));
            Assert.That(track.Notes[2].ChildNotes[0].IsStarPowerEnd);
            Assert.That(tom.Time, Is.EqualTo(1.5).Within(0.0001));
            Assert.That(tom.IsAccent);
            Assert.That(tom.IsStarPower, Is.False);
            Assert.That(tom.PreviousNote, Is.SameAs(track.Notes[2]));
            Assert.That(tom.NextNote, Is.SameAs(track.Notes[4]));
            Assert.That(track.Notes[2].ChildNotes[0].NextNote, Is.SameAs(tom));
            Assert.That(track.Notes[4].PreviousNote, Is.SameAs(tom));
        });
    }

    [Test]
    public void AddNote_AtTheEndOfStarPower_MovesTheEnd()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.AddNote(Difficulty.Expert, 720, FourLaneDrumPad.RedDrum);
        edits.AddNote(Difficulty.Expert, 1200, FourLaneDrumPad.RedDrum);
        edits.ApplyTo(chart);

        AssertStarPower(Pro(chart), start: 480, end: 1200, count: 4);
    }

    [Test]
    public void RemoveNote_AtTheEdgesOfStarPower_MovesThem()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.AddNote(Difficulty.Expert, 720, FourLaneDrumPad.RedDrum);
        edits.RemoveNote(Difficulty.Expert, 480, FourLaneDrumPad.RedDrum);
        edits.RemoveNote(Difficulty.Expert, 960, FourLaneDrumPad.RedDrum);
        edits.ApplyTo(chart);

        AssertStarPower(Pro(chart), start: 720, end: 720, count: 1);
        Assert.That(Pro(chart).Notes.Count(i => i.IsSoloStart), Is.EqualTo(1));
        Assert.That(Pro(chart).Notes.Count(i => i.IsSoloEnd), Is.EqualTo(1));
    }

    [Test]
    public void RemoveNote_KeepsTheRestOfTheChord()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.RemoveNote(Difficulty.Expert, 0, FourLaneDrumPad.Kick);
        edits.RemoveNote(Difficulty.Expert, 0, FourLaneDrumPad.GreenCymbal);
        edits.ApplyTo(chart);

        var chord = Pro(chart).Notes[0];
        Assert.Multiple(() =>
        {
            Assert.That(chord.ChildNotes, Has.Count.EqualTo(1));
            Assert.That(chord.IsParent);
            Assert.That(Find(Pro(chart), 0, FourLaneDrumPad.Kick), Is.Null);
            Assert.That(Find(Pro(chart), 0, FourLaneDrumPad.RedDrum), Is.Not.Null);
            Assert.That(Find(Pro(chart), 0, FourLaneDrumPad.YellowCymbal), Is.Not.Null);
            Assert.That(Pro(chart).Notes[1].PreviousNote, Is.SameAs(chord));
        });
    }

    [Test]
    public void LastNoteChangeWins()
    {
        var chart = Load();
        var edits = new DrumChartEdits();
        edits.RemoveNote(Difficulty.Expert, 480, FourLaneDrumPad.RedDrum);
        edits.AddNote(Difficulty.Expert, 480, FourLaneDrumPad.RedDrum);
        edits.ApplyTo(chart);

        Assert.That(edits.Notes, Has.Count.EqualTo(1));
        Assert.That(Ticks(Pro(chart)), Is.EqualTo(new uint[] { 0, 480, 960, 1920 }));
    }

    [Test]
    public void Json_RoundTripGivesTheSameChart()
    {
        var edits = new DrumChartEdits();
        edits.SetDynamics(480, FourLaneDrumPad.RedDrum, DrumNoteType.Ghost);
        edits.SetDynamics(0, FourLaneDrumPad.YellowCymbal, null, HiHatState.Open);
        edits.AddNote(Difficulty.Expert, 1440, FourLaneDrumPad.GreenDrum);
        edits.RemoveNote(Difficulty.Expert, 960, FourLaneDrumPad.RedDrum);

        var original = Load();
        var copy = Load();
        edits.ApplyTo(original);
        DrumChartEdits.FromJson(edits.ToJson()).ApplyTo(copy);

        BTrackHasher.TryCalculateTrackHash(original, Instrument.ProDrums, Difficulty.Expert, out var expected);
        BTrackHasher.TryCalculateTrackHash(copy, Instrument.ProDrums, Difficulty.Expert, out var actual);
        Assert.That(actual.Hash, Is.EqualTo(expected.Hash));
        Assert.That(Find(Pro(copy), 0, FourLaneDrumPad.YellowCymbal)!.IsOpenHiHat);
    }

    [TestCase("{ \"Version\": 99 }")]
    [TestCase("null")]
    [TestCase("{ \"Dynamics\": [ { \"Tick\": 0, \"Pad\": 42 } ] }")]
    [TestCase("not json")]
    public void Json_RejectsWhatItCannotRead(string json)
    {
        Assert.That(() => DrumChartEdits.FromJson(json), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void FindSoftSnares_ReturnsUnmarkedSnaresOnly()
    {
        var chart = Load();
        AddAnimation(AnimationEvent.AnimationType.SnareLhSoft, 0);
        AddAnimation(AnimationEvent.AnimationType.SnareRhSoft, 480);
        AddAnimation(AnimationEvent.AnimationType.SnareRhHard, 960);
        AddAnimation(AnimationEvent.AnimationType.SnareLhSoft, 1920);
        Find(Pro(chart), 0, FourLaneDrumPad.RedDrum)!.Type = DrumNoteType.Accent;

        Assert.That(DrumChartEdits.FindSoftSnares(chart), Is.EqualTo(new uint[] { 480 }));

        void AddAnimation(AnimationEvent.AnimationType type, uint tick) =>
            chart.ProDrums.Animations.AnimationEvents.Add(new AnimationEvent(type, 0, 0, tick, 1));
    }

    private static void AssertStarPower(InstrumentDifficulty<DrumNote> track, uint start, uint end, int count)
    {
        Assert.Multiple(() =>
        {
            Assert.That(track.Notes.Where(i => i.IsStarPowerStart).Select(i => i.Tick), Is.EqualTo(new[] { start }));
            Assert.That(track.Notes.Where(i => i.IsStarPowerEnd).Select(i => i.Tick), Is.EqualTo(new[] { end }));
            Assert.That(track.Notes.Count(i => i.IsStarPower), Is.EqualTo(count));
        });
    }
}
