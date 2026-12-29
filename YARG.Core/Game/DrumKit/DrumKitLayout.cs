using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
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

        /// <summary>
        /// Height at which the piece is drawn in the kit builder, from bottom (0) to top (1), or null for the usual
        /// place for its type. Has no effect on the lanes.
        /// </summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public float? Y;

        public DrumKitPiece(DrumKitPieceType type, float x)
        {
            Type = type;
            X = x;
        }

        public DrumKitPiece Clone()
        {
            return new DrumKitPiece(Type, X) { Y = Y };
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

        public DrumKitLayout Clone()
        {
            return new DrumKitLayout { Pieces = Pieces.Select(i => i.Clone()).ToList() };
        }

        /// <summary>
        /// Gives every charted pad a lane, ordered as the kit is laid out from left to right.
        /// Pads the kit has no piece for share the lane of the closest substitute, so any chart stays playable.
        /// The kick is left out, since it is drawn across the whole highway.
        /// </summary>
        /// <exception cref="InvalidOperationException">The kit has nothing but kicks.</exception>
        public List<DrumKitLane> BuildLanes()
        {
            var pieces = GetPlayedPieces();
            if (pieces.Count == 0)
            {
                throw new InvalidOperationException("A drum kit needs at least one drum or cymbal besides the kick.");
            }

            var native = GetNativePads(pieces);
            var owners = new Dictionary<EliteDrumPad, DrumKitPiece>(native);
            foreach (var pad in SUBSTITUTES.Keys)
            {
                if (!native.ContainsKey(pad))
                {
                    owners[pad] = native[FindSubstitute(pad, native.ContainsKey) ?? native.Keys.First()];
                }
            }

            return pieces
                .Select(piece => new DrumKitLane(piece, owners.Where(i => i.Value == piece).Select(i => i.Key)
                    .OrderBy(i => i).ToList()))
                .Where(lane => lane.Pads.Count > 0)
                .ToList();
        }

        /// <summary>
        /// The equivalent lane order for Pro Drums charts, which only have one crash.
        /// Pads the kit has no piece for are left out; <see cref="GetProDrumsSubstitute"/> says where their notes go.
        /// </summary>
        public DrumsHighwayItem[] BuildProDrumsOrdering()
        {
            var pieces = GetPlayedPieces();
            var native = GetNativePads(pieces);
            return pieces
                .SelectMany(piece => native.Where(i => i.Value == piece).Select(i => i.Key))
                .Where(PRO_DRUMS_PADS.ContainsKey)
                .Select(i => PRO_DRUMS_PADS[i].Item)
                .ToArray();
        }

        /// <summary>
        /// Finds the pad that takes over a Pro Drums pad which has no lane in the given ordering.
        /// Returns the pad itself if it has a lane, or if nothing can stand in for it.
        /// </summary>
        public static FourLaneDrumPad GetProDrumsSubstitute(FourLaneDrumPad pad, IReadOnlyCollection<DrumsHighwayItem> ordering)
        {
            var elitePad = PRO_DRUMS_PADS.Where(i => i.Value.Pad == pad).Select(i => (EliteDrumPad?) i.Key).FirstOrDefault();
            if (elitePad is null || HasLane(elitePad.Value))
            {
                return pad;
            }

            return FindSubstitute(elitePad.Value, HasLane) is { } substitute ? PRO_DRUMS_PADS[substitute].Pad : pad;

            bool HasLane(EliteDrumPad candidate) => PRO_DRUMS_PADS.TryGetValue(candidate, out var entry) &&
                (ordering.Contains(entry.Item) || (entry.Combined is { } combined && ordering.Contains(combined)));
        }

        private List<DrumKitPiece> GetPlayedPieces()
        {
            return Pieces.Where(i => i.Type != DrumKitPieceType.Kick).OrderBy(i => i.X).ToList();
        }

        private static Dictionary<EliteDrumPad, DrumKitPiece> GetNativePads(List<DrumKitPiece> pieces)
        {
            var native = new Dictionary<EliteDrumPad, DrumKitPiece>();
            AssignSingle(native, pieces, DrumKitPieceType.Snare, EliteDrumPad.Snare);
            AssignSingle(native, pieces, DrumKitPieceType.HiHat, EliteDrumPad.HiHat);
            AssignSingle(native, pieces, DrumKitPieceType.Ride, EliteDrumPad.Ride);
            AssignToms(native, pieces);
            AssignCrashes(native, pieces);
            return native;
        }

        /// <summary>
        /// Picks the closest available pad, or failing that any other available one.
        /// </summary>
        private static EliteDrumPad? FindSubstitute(EliteDrumPad pad, Func<EliteDrumPad, bool> isAvailable)
        {
            foreach (var candidate in SUBSTITUTES[pad].Concat(SUBSTITUTES.Keys))
            {
                if (isAvailable(candidate))
                {
                    return candidate;
                }
            }
            return null;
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

            if (racks.Count + floors.Count > 2)
            {
                // Enough for every tom to have a pad of its own, whichever kind they are
                var toms = racks.Concat(floors).ToList();
                owners[EliteDrumPad.Tom1] = toms[0];
                owners[EliteDrumPad.Tom2] = toms[1];
                owners[EliteDrumPad.Tom3] = toms[^1];
                return;
            }

            if (floors.Count > 0)
            {
                owners[EliteDrumPad.Tom3] = floors[^1];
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

        private static readonly Dictionary<EliteDrumPad, EliteDrumPad[]> SUBSTITUTES = new()
        {
            { EliteDrumPad.HatPedal, new[] { EliteDrumPad.HiHat, EliteDrumPad.Ride, EliteDrumPad.RightCrash } },
            { EliteDrumPad.HiHat, new[] { EliteDrumPad.Ride, EliteDrumPad.RightCrash, EliteDrumPad.Snare } },
            { EliteDrumPad.Ride, new[] { EliteDrumPad.RightCrash, EliteDrumPad.HiHat, EliteDrumPad.Tom3 } },
            { EliteDrumPad.LeftCrash, new[] { EliteDrumPad.RightCrash, EliteDrumPad.Ride, EliteDrumPad.HiHat, EliteDrumPad.Tom1 } },
            { EliteDrumPad.RightCrash, new[] { EliteDrumPad.LeftCrash, EliteDrumPad.Ride, EliteDrumPad.HiHat, EliteDrumPad.Tom3 } },
            { EliteDrumPad.Tom1, new[] { EliteDrumPad.Tom2, EliteDrumPad.Tom3, EliteDrumPad.Snare } },
            { EliteDrumPad.Tom2, new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom3, EliteDrumPad.Snare } },
            { EliteDrumPad.Tom3, new[] { EliteDrumPad.Tom2, EliteDrumPad.Tom1, EliteDrumPad.Snare } },
            { EliteDrumPad.Snare, new[] { EliteDrumPad.Tom1, EliteDrumPad.Tom2, EliteDrumPad.Tom3 } },
        };

        // Pro Drums has one crash, which stands for the right one here. "Combined" is the shared tom and cymbal lane.
        private static readonly Dictionary<EliteDrumPad, (FourLaneDrumPad Pad, DrumsHighwayItem Item, DrumsHighwayItem? Combined)>
            PRO_DRUMS_PADS = new()
        {
            { EliteDrumPad.Snare, (FourLaneDrumPad.RedDrum, DrumsHighwayItem.Red, null) },
            { EliteDrumPad.HiHat, (FourLaneDrumPad.YellowCymbal, DrumsHighwayItem.YellowCymbal, DrumsHighwayItem.Yellow) },
            { EliteDrumPad.Ride, (FourLaneDrumPad.BlueCymbal, DrumsHighwayItem.BlueCymbal, DrumsHighwayItem.Blue) },
            { EliteDrumPad.RightCrash, (FourLaneDrumPad.GreenCymbal, DrumsHighwayItem.GreenCymbal, DrumsHighwayItem.Green) },
            { EliteDrumPad.Tom1, (FourLaneDrumPad.YellowDrum, DrumsHighwayItem.YellowDrum, DrumsHighwayItem.Yellow) },
            { EliteDrumPad.Tom2, (FourLaneDrumPad.BlueDrum, DrumsHighwayItem.BlueDrum, DrumsHighwayItem.Blue) },
            { EliteDrumPad.Tom3, (FourLaneDrumPad.GreenDrum, DrumsHighwayItem.GreenDrum, DrumsHighwayItem.Green) },
        };
    }
}
