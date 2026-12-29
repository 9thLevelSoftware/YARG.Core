using NUnit.Framework;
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
        Assert.That(kit.BuildProDrumsOrdering(), Is.Unique.And.Length.EqualTo(7));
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

    [Test]
    public void KitWithOnlyAKick_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => Kit(Kick).BuildLanes());
    }
}
