using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Core.Chart;
using static YARG.Core.Chart.EliteDrumNote;

namespace YARG.Core.Game
{
    // Saved with the player's kit; do not renumber
    public enum DrumKitPieceType : byte
    {
        Kick     = 0,
        Snare    = 1,
        HiHat    = 2,
        RackTom  = 3,
        FloorTom = 4,
        /// <summary>Any crash-like cymbal, including splashes and chinas.</summary>
        Crash    = 5,
        Ride     = 6,
    }

    public class DrumKitPiece
    {
        public DrumKitPieceType Type;

        /// <summary>
        /// Position from the drummer's left (0) to right (1).
        /// </summary>
        public float X;

        public DrumKitPiece(DrumKitPieceType type, float x)
        {
            Type = type;
            X = x;
        }
    }

    /// <summary>
    /// One lane of the highway: the piece the player hits, and every charted pad that should appear on it.
    /// </summary>
    public class DrumKitLane
    {
        public DrumKitPiece Piece { get; }
        public IReadOnlyList<EliteDrumPad> Pads { get; }

        public DrumKitLane(DrumKitPiece piece, IReadOnlyList<EliteDrumPad> pads)
        {
            Piece = piece;
            Pads = pads;
        }
    }

    /// <summary>
    /// A player's physical drum kit, and the highway lanes that follow from it.
    /// Handedness needs no special case: a left-handed kit is simply laid out the other way round.
    /// </summary>
    public class DrumKitLayout
    {
        public List<DrumKitPiece> Pieces = new();

        /// <summary>
        /// Gives every charted pad a lane, ordered as the kit is laid out from left to right.
        /// Pads the kit has no piece for share the lane of the closest substitute, so any chart stays playable.
        /// The kick is left out, since it is drawn across the whole highway.
        /// </summary>
        /// <exception cref="InvalidOperationException">The kit has nothing but kicks.</exception>
        public List<DrumKitLane> BuildLanes()
        {
            var pieces = Pieces.Where(i => i.Type != DrumKitPieceType.Kick).OrderBy(i => i.X).ToList();
            if (pieces.Count == 0)
            {
                throw new InvalidOperationException("A drum kit needs at least one drum or cymbal besides the kick.");
            }

            var owners = new Dictionary<EliteDrumPad, DrumKitPiece>();
            AssignSingle(owners, pieces, DrumKitPieceType.Snare, EliteDrumPad.Snare);
            AssignSingle(owners, pieces, DrumKitPieceType.HiHat, EliteDrumPad.HiHat);
            AssignSingle(owners, pieces, DrumKitPieceType.Ride, EliteDrumPad.Ride);
            AssignToms(owners, pieces);
            AssignCrashes(owners, pieces);

            // Resolve against the real pieces only, so that substitutes do not chain through each other
            var native = new Dictionary<EliteDrumPad, DrumKitPiece>(owners);
            foreach (var (pad, substitutes) in SUBSTITUTES)
            {
                if (native.ContainsKey(pad))
                {
                    continue;
                }

                var substitute = substitutes.Where(native.ContainsKey).Select(i => native[i]).FirstOrDefault();
                owners[pad] = substitute ?? pieces[0];
            }

            return pieces
                .Select(piece => new DrumKitLane(piece, owners.Where(i => i.Value == piece).Select(i => i.Key)
                    .OrderBy(i => i).ToList()))
                .Where(lane => lane.Pads.Count > 0)
                .ToList();
        }

        /// <summary>
        /// The equivalent lane order for Pro Drums charts, which have one crash and always show all seven lanes.
        /// A lane whose piece is missing from the kit is placed next to its substitute.
        /// </summary>
        public DrumsHighwayItem[] BuildProDrumsOrdering()
        {
            var ordering = new List<DrumsHighwayItem>();
            foreach (var pad in BuildLanes().SelectMany(i => i.Pads))
            {
                if (PRO_DRUMS_ITEMS.TryGetValue(pad, out var item))
                {
                    ordering.Add(item);
                }
            }
            return ordering.ToArray();
        }

        private static void AssignSingle(Dictionary<EliteDrumPad, DrumKitPiece> owners, List<DrumKitPiece> pieces,
            DrumKitPieceType type, EliteDrumPad pad)
        {
            var piece = pieces.FirstOrDefault(i => i.Type == type);
            if (piece != null)
            {
                owners[pad] = piece;
            }
        }

        private static void AssignToms(Dictionary<EliteDrumPad, DrumKitPiece> owners, List<DrumKitPiece> pieces)
        {
            // Toms run from high to low, away from the hi-hat. On a left-handed kit that is right to left.
            var racks = pieces.Where(i => i.Type == DrumKitPieceType.RackTom).ToList();
            var floors = pieces.Where(i => i.Type == DrumKitPieceType.FloorTom).ToList();
            if (IsLeftHanded(pieces))
            {
                racks.Reverse();
                floors.Reverse();
            }

            if (floors.Count > 0)
            {
                owners[EliteDrumPad.Tom3] = floors[^1];
            }
            else if (racks.Count > 2)
            {
                owners[EliteDrumPad.Tom3] = racks[^1];
            }

            if (racks.Count > 0)
            {
                owners[EliteDrumPad.Tom1] = racks[0];
            }

            if (racks.Count > 1)
            {
                owners[EliteDrumPad.Tom2] = racks[1];
            }
            else if (floors.Count > 1)
            {
                owners[EliteDrumPad.Tom2] = floors[0];
            }
        }

        private static void AssignCrashes(Dictionary<EliteDrumPad, DrumKitPiece> owners, List<DrumKitPiece> pieces)
        {
            var crashes = pieces.Where(i => i.Type == DrumKitPieceType.Crash).ToList();
            if (crashes.Count == 0)
            {
                return;
            }

            // "Left" is the hi-hat side in a chart
            if (IsLeftHanded(pieces))
            {
                crashes.Reverse();
            }

            owners[EliteDrumPad.LeftCrash] = crashes[0];
            owners[EliteDrumPad.RightCrash] = crashes[^1];
        }

        private static bool IsLeftHanded(List<DrumKitPiece> pieces)
        {
            var hiHat = pieces.FirstOrDefault(i => i.Type == DrumKitPieceType.HiHat);
            var far = pieces.LastOrDefault(i => i.Type is DrumKitPieceType.Ride)
                ?? pieces.LastOrDefault(i => i.Type is DrumKitPieceType.FloorTom)
                ?? pieces.LastOrDefault(i => i.Type is DrumKitPieceType.Snare);
            return hiHat != null && far != null && hiHat.X > far.X;
        }

        private static readonly (EliteDrumPad Pad, EliteDrumPad[] Substitutes)[] SUBSTITUTES =
        {
            (EliteDrumPad.HatPedal, new[] { EliteDrumPad.HiHat, EliteDrumPad.Ride, EliteDrumPad.LeftCrash }),
            (EliteDrumPad.HiHat, new[] { EliteDrumPad.Ride, EliteDrumPad.LeftCrash, EliteDrumPad.Snare }),
            (EliteDrumPad.Ride, new[] { EliteDrumPad.RightCrash, EliteDrumPad.HiHat, EliteDrumPad.Tom3 }),
            (EliteDrumPad.LeftCrash, new[] { EliteDrumPad.Ride, EliteDrumPad.HiHat, EliteDrumPad.Tom1 }),
            (EliteDrumPad.RightCrash, new[] { EliteDrumPad.Ride, EliteDrumPad.HiHat, EliteDrumPad.Tom3 }),
            (EliteDrumPad.Tom1, new[] { EliteDrumPad.Tom2, EliteDrumPad.Tom3, EliteDrumPad.Snare }),
            (EliteDrumPad.Tom2, new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom3, EliteDrumPad.Snare }),
            (EliteDrumPad.Tom3, new[] { EliteDrumPad.Tom2, EliteDrumPad.Tom1, EliteDrumPad.Snare }),
            (EliteDrumPad.Snare, new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom2, EliteDrumPad.Tom3 }),
        };

        private static readonly Dictionary<EliteDrumPad, DrumsHighwayItem> PRO_DRUMS_ITEMS = new()
        {
            { EliteDrumPad.Snare, DrumsHighwayItem.Red },
            { EliteDrumPad.HiHat, DrumsHighwayItem.YellowCymbal },
            { EliteDrumPad.Ride, DrumsHighwayItem.BlueCymbal },
            { EliteDrumPad.RightCrash, DrumsHighwayItem.GreenCymbal },
            { EliteDrumPad.Tom1, DrumsHighwayItem.YellowDrum },
            { EliteDrumPad.Tom2, DrumsHighwayItem.BlueDrum },
            { EliteDrumPad.Tom3, DrumsHighwayItem.GreenDrum },
        };
    }
}
