using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace YARG.Core.Chart
{
    /// <summary>
    /// Where a stick is, in meters: x is to the right of the kit's middle, y away from the player, and z up.
    /// </summary>
    public readonly struct DrumStickPose
    {
        public readonly Vector3 Tip;
        public readonly Vector3 Butt;
        /// <summary>How high the pad below the stick is, for its shadow.</summary>
        public readonly float PadHeight;

        public DrumStickPose(Vector3 tip, Vector3 butt, float padHeight)
        {
            Tip = tip;
            Butt = butt;
            PadHeight = padHeight;
        }
    }

    /// <summary>
    /// How sticks and feet move while they play an exercise. All of it follows from the notes and the tempo.
    /// </summary>
    /// <remarks>
    /// The height a stick falls from makes the volume. So after every note, a stick rises to the height that the next
    /// note of its hand needs, the way drummers are taught to: high before an accent, and low before a quiet note.
    /// </remarks>
    public class DrumStickAnimation
    {
        private readonly struct Hit
        {
            public readonly double Time;
            public readonly FourLaneDrumPad Pad;
            /// <summary>How high above the pad the stick starts.</summary>
            public readonly float Height;
            public readonly bool IsBuzz;

            public Hit(double time, FourLaneDrumPad pad, float height, bool isBuzz)
            {
                Time = time;
                Pad = pad;
                Height = height;
                IsBuzz = isBuzz;
            }
        }

        public const float STICK_LENGTH = 0.455f;

        private const float ACCENT_HEIGHT = 0.3f;
        private const float NORMAL_HEIGHT = 0.15f;
        private const float GHOST_HEIGHT = 0.05f;
        private const float GRACE_HEIGHT = 0.04f;
        /// <summary>The height at which a stick waits if its next note is far away.</summary>
        private const float WAIT_HEIGHT = 0.06f;
        /// <summary>How far a stick can rise and fall within a second. Quick notes are played lower.</summary>
        private const float HEIGHT_PER_SECOND = 1.1f;

        // How long movements take at most, in seconds
        private const double FALL_TIME = 0.09;
        private const double RISE_TIME = 0.14;
        private const double PREPARE_TIME = 0.3;
        private const double KICK_RETURN_TIME = 0.16;
        private const double HI_HAT_TIME = 0.07;
        private const double FLASH_TIME = 0.2;

        // How far the butt of a stick is above its tip at a hit, and how much it moves along with the tip
        private const float BUTT_HEIGHT = 0.07f;
        private const float BUTT_MOVEMENT = 0.35f;
        /// <summary>Half the distance between the sticks if both are on the same pad.</summary>
        private const float HALF_STICK_GAP = 0.035f;
        /// <summary>How much higher a stick goes on its way to another pad.</summary>
        private const float TRAVEL_HEIGHT = 0.07f;
        // How deep and how quickly a stick trembles during a buzz
        private const float BUZZ_HEIGHT = 0.012f;
        private const double BUZZ_FREQUENCY = 14;

        // Where sticks hit the kit, as it is drawn in the drum set builder
        private static readonly IReadOnlyDictionary<FourLaneDrumPad, Vector3> Contacts =
            new Dictionary<FourLaneDrumPad, Vector3>
            {
                { FourLaneDrumPad.RedDrum,      new(-0.562f, -0.241f, 0.599f) },
                { FourLaneDrumPad.YellowDrum,   new(-0.259f, 0.223f, 0.695f) },
                { FourLaneDrumPad.BlueDrum,     new(0.259f, 0.223f, 0.695f) },
                { FourLaneDrumPad.GreenDrum,    new(0.648f, -0.294f, 0.559f) },
                { FourLaneDrumPad.YellowCymbal, new(-1.05f, -0.216f, 0.795f) },
                { FourLaneDrumPad.BlueCymbal,   new(0.96f, 0.03f, 0.817f) },
                { FourLaneDrumPad.GreenCymbal,  new(-0.74f, 0.12f, 0.953f) },
            };

        private readonly Hit[] _right;
        private readonly Hit[] _left;
        private readonly Hit[] _kicks;
        private readonly (double Time, bool IsOpen)[] _hiHats;
        private readonly Dictionary<FourLaneDrumPad, (double Time, float Strength, DrumHand Hand)[]> _padHits;

        public DrumStickAnimation(DrumExercise exercise, double tempo)
        {
            var right = new List<Hit>();
            var left = new List<Hit>();
            var hands = GetHands(exercise).ToList();
            foreach (var (stroke, hand) in hands)
            {
                double time = exercise.GetTime(stroke.Tick, tempo);
                for (int i = 0; i < stroke.Graces.Count; i++)
                {
                    double graceTime = time - DrumExerciseAudio.GetGraceGap(stroke, i);
                    GetHits(stroke.Graces[i]).Add(new Hit(graceTime, stroke.Pad, GRACE_HEIGHT, false));
                }

                GetHits(hand).Add(new Hit(time, stroke.Pad, GetHeight(stroke.Type), stroke.IsBuzz));
            }

            // Grace notes come before their note, so they can be out of order
            _right = right.OrderBy(i => i.Time).ToArray();
            _left = left.OrderBy(i => i.Time).ToArray();
            var kicks = exercise.Strokes.Where(i => i.Pad == FourLaneDrumPad.Kick).ToList();
            _kicks = kicks.Select(i => new Hit(exercise.GetTime(i.Tick, tempo), i.Pad, 1f, false)).ToArray();
            _hiHats = exercise.Strokes.Where(i => i.Pad == FourLaneDrumPad.YellowCymbal)
                .Select(i => (exercise.GetTime(i.Tick, tempo), i.IsOpenHiHat)).ToArray();
            _padHits = hands.Concat(kicks.Select(i => (Stroke: i, Hand: DrumHand.None)))
                .GroupBy(i => i.Stroke.Pad).ToDictionary(i => i.Key, i => i
                    .Select(j => (exercise.GetTime(j.Stroke.Tick, tempo), GetFlash(j.Stroke.Type), j.Hand)).ToArray());

            List<Hit> GetHits(DrumHand hand) => hand == DrumHand.Right ? right : left;
        }

        /// <summary>
        /// Finds which hand plays each note that isn't for a foot. Exercises only say so if it's their point.
        /// </summary>
        public static IEnumerable<(DrumStroke Stroke, DrumHand Hand)> GetHands(DrumExercise exercise)
        {
            var other = DrumHand.Right;
            var strokes = exercise.Strokes.Where(i => i.Pad != FourLaneDrumPad.Kick);
            foreach (var measure in strokes.GroupBy(i => i.Tick / exercise.MeasureTicks))
            {
                // In a groove, the right hand stays on the cymbals. In a fill, the hands take turns, and
                // the right one starts every beat.
                bool isGroove = measure.Any(i => IsCymbal(i.Pad));
                foreach (var stroke in measure)
                {
                    if (stroke.Hand != DrumHand.None)
                    {
                        yield return (stroke, stroke.Hand);
                    }
                    else if (isGroove)
                    {
                        other = DrumHand.Right;
                        yield return (stroke, IsCymbal(stroke.Pad) ? DrumHand.Right : DrumHand.Left);
                    }
                    else
                    {
                        if (stroke.Tick % exercise.BeatTicks == 0)
                        {
                            other = DrumHand.Right;
                        }

                        yield return (stroke, other);
                        other = other == DrumHand.Right ? DrumHand.Left : DrumHand.Right;
                    }
                }
            }
        }

        /// <summary>
        /// Where a stick is at a time, in seconds from the start of the exercise.
        /// </summary>
        public DrumStickPose GetStick(DrumHand hand, double time)
        {
            var hits = hand == DrumHand.Right ? _right : _left;
            int next = FindNext(hits, time);
            Hit? previousHit = next > 0 ? hits[next - 1] : null;
            Hit? nextHit = next < hits.Length ? hits[next] : null;

            // A hand without notes waits over the snare
            var from = GetContact(hand, previousHit?.Pad ?? nextHit?.Pad ?? FourLaneDrumPad.RedDrum);
            var to = GetContact(hand, nextHit?.Pad ?? previousHit?.Pad ?? FourLaneDrumPad.RedDrum);
            float height = GetStickHeight(previousHit, nextHit, time);
            if (from != to)
            {
                // Arrives before it falls
                double start = previousHit!.Value.Time;
                double gap = nextHit!.Value.Time - start;
                double fall = Math.Min(FALL_TIME, gap * 0.4);
                double duration = Math.Min(gap - fall, PREPARE_TIME * 1.5);
                double travel = Smooth((time - (nextHit.Value.Time - fall - duration)) / duration);
                from = Vector3.Lerp(from, to, (float) travel);
                height += TRAVEL_HEIGHT * (float) Math.Sin(travel * Math.PI);
            }

            return GetPose(hand, from, height);
        }

        /// <summary>How far the kick's beater is on its way to the head: 0 at rest, and 1 when it hits.</summary>
        public float GetBeater(double time)
        {
            int next = FindNext(_kicks, time);
            double back = next > 0 ? 1 - Smooth((time - _kicks[next - 1].Time) / KICK_RETURN_TIME) : 0;
            double forward = next < _kicks.Length ? GetProgress(time, _kicks[next].Time - FALL_TIME, FALL_TIME) : 0;
            return (float) Math.Max(back, forward * forward);
        }

        /// <summary>How far the hi-hat is open, from 0 to 1.</summary>
        public float GetHiHatOpening(double time)
        {
            double opening = 0;
            for (int i = 0; i < _hiHats.Length; i++)
            {
                if (!_hiHats[i].IsOpen)
                {
                    continue;
                }

                // Opens right before the note, and closes along with the next one
                double end = i + 1 < _hiHats.Length ? _hiHats[i + 1].Time : _hiHats[i].Time + 0.5;
                bool staysOpen = i + 1 < _hiHats.Length && _hiHats[i + 1].IsOpen;
                double open = Smooth(GetProgress(time, _hiHats[i].Time - HI_HAT_TIME, HI_HAT_TIME));
                double close = staysOpen ? (time < end ? 1 : 0) : 1 - Smooth(GetProgress(time, end - HI_HAT_TIME, HI_HAT_TIME));
                opening = Math.Max(opening, Math.Min(open, close));
            }

            return (float) opening;
        }

        /// <summary>How brightly to light up a pad: up to 1 right after a loud note, and 0 when nothing hit it.</summary>
        /// <param name="hand">The hand that hit it last.</param>
        public float GetFlash(FourLaneDrumPad pad, double time, out DrumHand hand)
        {
            hand = DrumHand.None;
            if (!_padHits.TryGetValue(pad, out var hits))
            {
                return 0;
            }

            for (int i = hits.Length - 1; i >= 0; i--)
            {
                if (hits[i].Time <= time)
                {
                    hand = hits[i].Hand;
                    return hits[i].Strength * (float) (1 - GetProgress(time, hits[i].Time, FLASH_TIME));
                }
            }

            return 0;
        }

        private static float GetStickHeight(Hit? previous, Hit? next, double time)
        {
            if (previous is null && next is null)
            {
                return WAIT_HEIGHT;
            }

            double sincePrevious = previous is null ? double.MaxValue : time - previous.Value.Time;
            double untilNext = next is null ? double.MaxValue : next.Value.Time - time;
            double gap = previous is null || next is null ? double.MaxValue : sincePrevious + untilNext;

            if (previous is { IsBuzz: true })
            {
                // Stays on the head for most of the time, bouncing ever lower
                double length = Math.Min(gap * 0.6, 0.5);
                if (sincePrevious < length)
                {
                    double bounce = Math.Abs(Math.Sin(sincePrevious * BUZZ_FREQUENCY * Math.PI));
                    return BUZZ_HEIGHT * (float) (bounce * (1 - sincePrevious / length));
                }

                sincePrevious -= length;
                gap -= length;
            }

            double rise = Math.Min(RISE_TIME, gap * 0.5);
            double fall = Math.Min(FALL_TIME, gap * 0.4);
            double height = next is null ? WAIT_HEIGHT : Math.Min(next.Value.Height, gap * HEIGHT_PER_SECOND);
            bool hasWait = gap > RISE_TIME + PREPARE_TIME + FALL_TIME;
            double waitHeight = hasWait ? Math.Min(WAIT_HEIGHT, height) : height;

            if (untilNext < fall)
            {
                double fallen = 1 - untilNext / fall;
                return (float) (height * (1 - fallen * fallen));
            }

            if (hasWait && untilNext < fall + PREPARE_TIME)
            {
                double prepared = Smooth(1 - (untilNext - fall) / PREPARE_TIME);
                return (float) (waitHeight + (height - waitHeight) * prepared);
            }

            double left = 1 - Math.Min(1, sincePrevious / rise);
            return (float) (waitHeight * (1 - left * left));
        }

        private static DrumStickPose GetPose(DrumHand hand, Vector3 contact, float height)
        {
            // The hands stay near the body, but follow the sticks to the side
            float side = hand == DrumHand.Right ? 1f : -1f;
            float bodyX = hand == DrumHand.Right ? -0.1f : -0.85f;
            var body = new Vector2((bodyX + contact.X + side * 0.35f) / 2f, -1f);
            var back = Vector2.Normalize(body - new Vector2(contact.X, contact.Y));

            // At a hit, the tip is exactly on the pad. When it rises, it turns around the hand.
            float reach = GetReach(BUTT_HEIGHT);
            float rise = BUTT_HEIGHT + height * BUTT_MOVEMENT;
            var butt = contact + new Vector3(back * reach, rise);
            var tip = butt - new Vector3(back * GetReach(rise - height), rise - height);
            return new DrumStickPose(tip, butt, contact.Z);

            static float GetReach(float drop) => (float) Math.Sqrt(STICK_LENGTH * STICK_LENGTH - drop * drop);
        }

        private static Vector3 GetContact(DrumHand hand, FourLaneDrumPad pad)
        {
            float side = hand == DrumHand.Right ? HALF_STICK_GAP : -HALF_STICK_GAP;
            return Contacts[pad] + new Vector3(side, 0f, 0f);
        }

        /// <summary>The index of the first hit after a time.</summary>
        private static int FindNext(Hit[] hits, double time)
        {
            int low = 0;
            int high = hits.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (hits[middle].Time <= time)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private static bool IsCymbal(FourLaneDrumPad pad) =>
            pad is FourLaneDrumPad.YellowCymbal or FourLaneDrumPad.BlueCymbal or FourLaneDrumPad.GreenCymbal;

        private static float GetHeight(DrumNoteType type) => type switch
        {
            DrumNoteType.Accent => ACCENT_HEIGHT,
            DrumNoteType.Ghost  => GHOST_HEIGHT,
            _                   => NORMAL_HEIGHT,
        };

        private static float GetFlash(DrumNoteType type) => type switch
        {
            DrumNoteType.Accent => 1f,
            DrumNoteType.Ghost  => 0.3f,
            _                   => 0.65f,
        };

        private static double GetProgress(double time, double start, double duration) =>
            Math.Clamp((time - start) / duration, 0, 1);

        private static double Smooth(double progress)
        {
            progress = Math.Clamp(progress, 0, 1);
            return progress * progress * (3 - 2 * progress);
        }
    }
}
