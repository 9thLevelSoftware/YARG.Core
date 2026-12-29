using Newtonsoft.Json;
using NUnit.Framework;
using YARG.Core.Chart;
using YARG.Core.Game;
using static YARG.Core.Chart.EliteDrumNote;
using static YARG.Core.Game.DrumKitPieceType;

namespace YARG.Core.UnitTests.Game;

public class DrumKitLayoutTests
{
    /// <summary>Pieces from left to right, evenly spaced.</summary>
    private static DrumKitLayout Kit(params DrumKitPieceType[] pieces)
    {
        var layout = new DrumKitLayout();
        for (int i = 0; i < pieces.Length; i++)
        {
            layout.Pieces.Add(new DrumKitPiece(pieces[i], i / (float) pieces.Length));
        }
        return layout;
    }

    private static readonly DrumKitPieceType[] FullKit =
        { HiHat, Crash, Snare, RackTom, Kick, RackTom, FloorTom, Ride, Crash };

    private static EliteDrumPad[][] Pads(DrumKitLayout kit) =>
        kit.BuildLanes().Select(i => i.Pads.ToArray()).ToArray();

    [Test]
    public void FullKit_LanesFollowThePhysicalOrder()
    {
        Assert.That(Pads(Kit(FullKit)), Is.EqualTo(new[]
        {
            new[] { EliteDrumPad.HatPedal, EliteDrumPad.HiHat },
            new[] { EliteDrumPad.LeftCrash },
            new[] { EliteDrumPad.Snare },
            new[] { EliteDrumPad.Tom1 },
            new[] { EliteDrumPad.Tom2 },
            new[] { EliteDrumPad.Tom3 },
            new[] { EliteDrumPad.Ride },
            new[] { EliteDrumPad.RightCrash },
        }));
    }

    [Test]
    public void OrderComesFromPosition_NotFromTheOrderPiecesWereAdded()
    {
        var kit = Kit(FullKit);
        var expected = Pads(kit);
        kit.Pieces.Reverse();
        Assert.That(Pads(kit), Is.EqualTo(expected));
    }

    [Test]
    public void MovingAPiece_MovesItsLane()
    {
        var kit = Kit(HiHat, Snare, RackTom, FloorTom, Ride, Crash);
        kit.Pieces.Single(i => i.Type == Ride).X = 0.4f;
        var lanes = kit.BuildLanes().Select(i => i.Piece.Type);
        Assert.That(lanes, Is.EqualTo(new[] { HiHat, Snare, RackTom, Ride, FloorTom, Crash }));
    }

    [Test]
    public void LeftHandedKit_MirrorsTheLanes()
    {
        Assert.That(Pads(Kit(FullKit.Reverse().ToArray())), Is.EqualTo(Pads(Kit(FullKit)).Reverse()));
    }

    [Test]
    public void OneCrash_TakesBothCharts()
    {
        var crash = Kit(HiHat, Snare, Crash, RackTom, FloorTom, Ride).BuildLanes().Single(i => i.Piece.Type == Crash);
        Assert.That(crash.Pads, Is.EqualTo(new[] { EliteDrumPad.LeftCrash, EliteDrumPad.RightCrash }));
    }

    [Test]
    public void TwoTomKit_SharesTheMiddleTomWithTheRackTom()
    {
        var lanes = Kit(HiHat, Snare, RackTom, FloorTom, Ride, Crash).BuildLanes();
        Assert.That(lanes.Single(i => i.Piece.Type == RackTom).Pads, Is.EqualTo(new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom2 }));
        Assert.That(lanes.Single(i => i.Piece.Type == FloorTom).Pads, Is.EqualTo(new[] { EliteDrumPad.Tom3 }));
    }

    [TestCase(RackTom, RackTom, RackTom)]
    [TestCase(RackTom, RackTom, FloorTom)]
    [TestCase(RackTom, FloorTom, FloorTom)]
    [TestCase(FloorTom, FloorTom, FloorTom)]
    public void ThreeToms_EachHaveTheirOwnPad(params DrumKitPieceType[] toms)
    {
        var lanes = Kit(new[] { HiHat, Snare }.Concat(toms).Append(Ride).ToArray()).BuildLanes();
        Assert.That(lanes.Where(i => i.Piece.Type is RackTom or FloorTom).Select(i => i.Pads.Single()),
            Is.EqualTo(new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom2, EliteDrumPad.Tom3 }));
    }

    [TestCase(HiHat, Crash, Snare, RackTom, RackTom, FloorTom, Ride, Crash)]
    [TestCase(HiHat, Snare, RackTom, FloorTom, FloorTom, Ride)]
    [TestCase(Snare, RackTom, RackTom, RackTom, RackTom)]
    [TestCase(HiHat, Snare)]
    [TestCase(Snare)]
    [TestCase(Ride)]
    [TestCase(HiHat, HiHat, Snare, Snare, Crash, Crash, Crash, Ride, Ride)]
    public void EveryPadExceptTheKick_HasExactlyOneLane(params DrumKitPieceType[] pieces)
    {
        var expected = Enum.GetValues<EliteDrumPad>().Where(i => i != EliteDrumPad.Kick);
        var kit = Kit(pieces);
        Assert.That(Pads(kit).SelectMany(i => i), Is.EquivalentTo(expected));

        var ordering = kit.BuildProDrumsOrdering();
        Assert.That(ordering, Is.Unique.And.Not.Empty);
        for (var pad = FourLaneDrumPad.RedDrum; pad <= FourLaneDrumPad.GreenCymbal; pad++)
        {
            var target = DrumKitLayout.GetProDrumsSubstitute(pad, ordering);
            Assert.That(DrumKitLayout.GetProDrumsSubstitute(target, ordering), Is.EqualTo(target));
            Assert.That(ordering, Does.Contain(ITEMS[target]), $"{pad} has no lane");
        }
    }

    [Test]
    public void ProDrumsOrdering_FollowsTheKit()
    {
        Assert.That(Kit(FullKit).BuildProDrumsOrdering(), Is.EqualTo(new[]
        {
            DrumsHighwayItem.YellowCymbal, DrumsHighwayItem.Red, DrumsHighwayItem.YellowDrum, DrumsHighwayItem.BlueDrum,
            DrumsHighwayItem.GreenDrum, DrumsHighwayItem.BlueCymbal, DrumsHighwayItem.GreenCymbal,
        }));
    }

    private static readonly Dictionary<FourLaneDrumPad, DrumsHighwayItem> ITEMS = new()
    {
        { FourLaneDrumPad.RedDrum, DrumsHighwayItem.Red },
        { FourLaneDrumPad.YellowDrum, DrumsHighwayItem.YellowDrum },
        { FourLaneDrumPad.BlueDrum, DrumsHighwayItem.BlueDrum },
        { FourLaneDrumPad.GreenDrum, DrumsHighwayItem.GreenDrum },
        { FourLaneDrumPad.YellowCymbal, DrumsHighwayItem.YellowCymbal },
        { FourLaneDrumPad.BlueCymbal, DrumsHighwayItem.BlueCymbal },
        { FourLaneDrumPad.GreenCymbal, DrumsHighwayItem.GreenCymbal },
    };

    /// <summary>Each array is one chord; chords are a beat apart.</summary>
    private static InstrumentDifficulty<DrumNote> Track(params FourLaneDrumPad[][] chords)
    {
        var notes = new List<DrumNote>();
        foreach (var chord in chords)
        {
            uint tick = (uint) notes.Count * 480;
            DrumNote Make(FourLaneDrumPad pad) => new(pad, DrumNoteType.Ghost, DrumNoteFlags.None, NoteFlags.Solo, tick / 960.0, tick);
            var note = Make(chord[0]);
            foreach (var pad in chord.Skip(1))
            {
                note.AddChildNote(Make(pad));
            }
            if (notes.Count > 0)
            {
                note.PreviousNote = notes[^1];
                notes[^1].NextNote = note;
            }
            notes.Add(note);
        }
        return new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert, notes, new(), new());
    }

    private static YargProfile Profile(DrumsHighwayItem[] ordering) =>
        new() { GameMode = GameMode.EliteDrums, ProDrumsHighwayOrdering = ordering };

    [Test]
    public void MissingPads_AreFoldedIntoTheirSubstitutes()
    {
        var ordering = Kit(HiHat, Snare, RackTom, FloorTom, Ride).BuildProDrumsOrdering();
        var track = Track(
            new[] { FourLaneDrumPad.RedDrum },
            new[] { FourLaneDrumPad.YellowDrum, FourLaneDrumPad.BlueDrum, FourLaneDrumPad.Kick },
            new[] { FourLaneDrumPad.GreenCymbal });
        track.Notes[1].ChildNotes[0].ActivateFlag(DrumNoteFlags.StarPowerActivator);

        Profile(ordering).ApplyModifiers(track, new SyncTrack(480));

        var pads = track.Notes.Select(i => new[] { i.Pad }.Concat(i.ChildNotes.Select(c => c.Pad)).Select(p => (FourLaneDrumPad) p));
        Assert.That(pads, Is.EqualTo(new[]
        {
            new[] { FourLaneDrumPad.RedDrum },
            new[] { FourLaneDrumPad.YellowDrum, FourLaneDrumPad.Kick },
            new[] { FourLaneDrumPad.BlueCymbal },
        }));
        Assert.That(track.Notes[1].IsStarPowerActivator, Is.True);
        Assert.That(track.Notes[2].IsGhost && track.Notes[2].IsSolo, Is.True);
        Assert.That(track.Notes[0].NextNote, Is.SameAs(track.Notes[1]));
        Assert.That(track.Notes[1].NextNote, Is.SameAs(track.Notes[2]));
        Assert.That(track.Notes[2].PreviousNote, Is.SameAs(track.Notes[1]));
    }

    [Test]
    public void DefaultOrdering_LeavesTheChartAlone()
    {
        var track = Track(ITEMS.Keys.Select(i => new[] { i }).ToArray());
        var before = track.Notes.ToArray();
        Profile(new YargProfile().ProDrumsHighwayOrdering).ApplyModifiers(track, new SyncTrack(480));
        Assert.That(track.Notes, Is.EqualTo(before));
    }

    [Test]
    public void DrumKit_IsSavedWithTheProfile_AndCopiedWithIt()
    {
        var profile = new YargProfile { DrumKit = Kit(FullKit) };
        var loaded = JsonConvert.DeserializeObject<YargProfile>(JsonConvert.SerializeObject(profile))!;
        Assert.That(Pads(loaded.DrumKit!), Is.EqualTo(Pads(profile.DrumKit)));
        Assert.That(JsonConvert.SerializeObject(new YargProfile()), Does.Not.Contain("DrumKit"));

        var copy = profile.DrumKit.Clone();
        copy.Pieces.Clear();
        Assert.That(profile.DrumKit.Pieces, Is.Not.Empty);
    }

    [Test]
    public void DrawnHeight_IsKeptAndDoesNotAffectLanes()
    {
        var kit = Kit(HiHat, Snare, Ride);
        var ordering = kit.BuildProDrumsOrdering();
        kit.Pieces[1].Y = 0.75f;

        var loaded = JsonConvert.DeserializeObject<DrumKitLayout>(JsonConvert.SerializeObject(kit.Clone()))!;
        Assert.That(loaded.Pieces.Select(i => i.Y), Is.EqualTo(new float?[] { null, 0.75f, null }));
        Assert.That(loaded.BuildProDrumsOrdering(), Is.EqualTo(ordering));
    }

    [Test]
    public void KitWithOnlyAKick_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => Kit(Kick).BuildLanes());
    }
}
