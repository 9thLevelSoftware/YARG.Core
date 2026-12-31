using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    public enum DrumHitJudgement
    {
        OnTime,
        Early,
        Late,
        /// <summary>Part of a flam, drag or buzz, or outside of the exercise.</summary>
        Ignored,
        /// <summary>Not a note of the exercise.</summary>
        Extra,
    }

    /// <summary>
    /// The one thing that would help the player the most, from most to least important.
    /// </summary>
    public enum DrumLessonAdvice
    {
        NothingPlayed,
        MissedNotes,
        ExtraHits,
        Rushing,
        Dragging,
        HandsApart,
        Uneven,
        LouderAccents,
        SofterGhosts,
        // The exercise is passed with any of these
        MissedGraces,
        WeakRight,
        WeakLeft,
        AlwaysEarly,
        AlwaysLate,
        /// <summary>Even enough to pass, but many hits were visibly off.</summary>
        Loose,
        /// <summary>Good, apart from one drum: <see cref="DrumExerciseResult.WeakestPad"/>.</summary>
        WeakPad,
        None,
    }

    /// <summary>
    /// How an exercise was played. All times are in seconds, and all velocities from 0 to 1.
    /// </summary>
    public class DrumExerciseResult
    {
        public int Notes { get; internal set; }
        public int Hits { get; internal set; }
        public int Extras { get; internal set; }
        public int Graces { get; internal set; }
        public int GracesHit { get; internal set; }

        /// <summary>How many of the notes were hit, with extra hits counted against them. From 0 to 1.</summary>
        public double Accuracy => Notes + Extras > 0 ? (double) Hits / (Notes + Extras) : 0;

        /// <summary>The average distance from the click. Positive is late.</summary>
        /// <remarks>
        /// This includes any delay of the drum kit and the speakers, so it isn't held against the player.
        /// </remarks>
        public double AverageOffset { get; internal set; }

        /// <summary>How far hits usually are from the average: the lower, the steadier.</summary>
        public double Spread { get; internal set; }
        /// <summary>The highest spread to pass with.</summary>
        public double SpreadLimit { get; internal set; }

        /// <summary>How much later the last notes were than the first ones. Negative if the player sped up.</summary>
        public double Drift { get; internal set; }

        /// <summary>
        /// How many of the accents and ghost notes stood out, from 0 to 1. Null if there is nothing to compare
        /// them with, or if the drums don't tell how hard they are hit.
        /// </summary>
        public double? Dynamics { get; internal set; }

        /// <summary>
        /// The drum that most needs work: the one with the most missed notes, or the least even one if none were
        /// missed. Null if the exercise is all on one drum, or if none stands out.
        /// </summary>
        public FourLaneDrumPad? WeakestPad { get; internal set; }

        public DrumLessonAdvice Advice { get; internal set; }
        public bool IsPassed => Advice >= DrumLessonAdvice.MissedGraces;
    }

    /// <summary>
    /// Compares what the player hits with an exercise.
    /// </summary>
    public class DrumExerciseGrader
    {
        private const double MAX_WINDOW = 0.13;
        // Hits closer than this to the click are shown as on time
        private const double ON_TIME = 0.025;
        // The longest a flam or drag may take
        private const double GRACE_LENGTH = 0.1;

        private const double PASS_ACCURACY = 0.9;
        private const double PASS_DYNAMICS = 0.6;

        // How uneven playing may be, as a part of the shortest time between two notes
        private const double SPREAD_PART = 0.15;
        private const double MIN_SPREAD_LIMIT = 0.018;
        private const double MAX_SPREAD_LIMIT = 0.03;

        // How many of the hits may be shown as early or late before it is worth mentioning
        private const double MAX_OFF_PART = 0.2;

        private const double DRIFT_LIMIT = 0.06;
        private const double CONTRAST = 0.1;
        private const double HAND_CONTRAST = 0.15;

        private class Note
        {
            public DrumStroke Stroke;
            public double Time;
            public double Window;
            public double? HitTime;
            public float Velocity;
            public int GracesHit;

            public double Offset => HitTime!.Value - Time;
        }

        private readonly DrumExercise _exercise;
        private readonly double _length;
        private readonly double _shortestGap;
        private readonly List<Note> _notes = new();
        private int _extras;

        public DrumExerciseGrader(DrumExercise exercise, double tempo)
        {
            _exercise = exercise;
            _length = exercise.GetTime(exercise.TickEnd, tempo);
            foreach (var stroke in exercise.Strokes)
            {
                _notes.Add(new Note { Stroke = stroke, Time = exercise.GetTime(stroke.Tick, tempo) });
            }

            foreach (var note in _notes)
            {
                double gap = _notes.Where(i => i.Time != note.Time && IsSamePad(i.Stroke.Pad, note.Stroke.Pad))
                    .Select(i => Math.Abs(i.Time - note.Time)).DefaultIfEmpty(double.MaxValue).Min();
                note.Window = Math.Min(MAX_WINDOW, gap / 2);
            }

            var times = _notes.Select(i => i.Time).Distinct().ToList();
            _shortestGap = times.Zip(times.Skip(1), (first, second) => second - first).DefaultIfEmpty(_length).Min();
        }

        /// <summary>
        /// Adds a hit. Hits must be added in order.
        /// </summary>
        /// <param name="time">When it was, in seconds from the start of the exercise.</param>
        /// <param name="tick">The note that was hit, if any.</param>
        public DrumHitJudgement AddHit(double time, FourLaneDrumPad pad, float velocity, out uint? tick)
        {
            tick = null;
            Note? nearest = null;
            foreach (var note in _notes)
            {
                double distance = Math.Abs(time - note.Time);
                if (distance <= note.Window && IsRightPad(note.Stroke.Pad, pad) &&
                    (note.HitTime is null || IsGraceBefore(note, time)) &&
                    (nearest is null || distance < Math.Abs(time - nearest.Time)))
                {
                    nearest = note;
                }
            }

            if (nearest is null)
            {
                if (_exercise.HasBuzz || time < -MAX_WINDOW || time > _length - _shortestGap / 2)
                {
                    return DrumHitJudgement.Ignored;
                }

                _extras++;
                return DrumHitJudgement.Extra;
            }

            if (nearest.HitTime is not null)
            {
                // What seemed to be the note was the grace note before it
                nearest.GracesHit++;
            }

            nearest.HitTime = time;
            nearest.Velocity = velocity;
            tick = nearest.Stroke.Tick;
            return nearest.Offset < -ON_TIME ? DrumHitJudgement.Early
                : nearest.Offset > ON_TIME ? DrumHitJudgement.Late
                : DrumHitJudgement.OnTime;

            static bool IsGraceBefore(Note note, double time) =>
                note.GracesHit < note.Stroke.Graces.Count && time - note.HitTime < GRACE_LENGTH;
        }

        /// <summary>
        /// Finds the notes that can't be hit anymore.
        /// </summary>
        public IEnumerable<uint> GetMissed(double time)
        {
            return _notes.Where(i => i.HitTime is null && i.Time + i.Window < time).Select(i => i.Stroke.Tick).Distinct();
        }

        public DrumExerciseResult GetResult()
        {
            var hits = _notes.Where(i => i.HitTime is not null).ToList();
            var result = new DrumExerciseResult
            {
                Notes = _notes.Count,
                Hits = hits.Count,
                Extras = _extras,
                Graces = _notes.Sum(i => i.Stroke.Graces.Count),
                GracesHit = hits.Sum(i => i.GracesHit),
                SpreadLimit = Math.Clamp(_shortestGap * SPREAD_PART, MIN_SPREAD_LIMIT, MAX_SPREAD_LIMIT),
            };

            if (hits.Count > 0)
            {
                result.AverageOffset = hits.Average(i => i.Offset);
                result.Spread = Math.Sqrt(hits.Average(i => Math.Pow(i.Offset - result.AverageOffset, 2)));
                result.Drift = GetSlope(hits) * _length;
                result.Dynamics = GetDynamics(hits);
            }

            result.WeakestPad = GetWeakestPad(hits);
            result.Advice = GetAdvice(result, hits);
            return result;
        }

        private DrumLessonAdvice GetAdvice(DrumExerciseResult result, List<Note> hits)
        {
            if (result.Hits == 0)
            {
                return DrumLessonAdvice.NothingPlayed;
            }

            if (result.Hits < result.Notes * PASS_ACCURACY)
            {
                return DrumLessonAdvice.MissedNotes;
            }

            if (result.Accuracy < PASS_ACCURACY)
            {
                return DrumLessonAdvice.ExtraHits;
            }

            var right = hits.Where(i => i.Stroke.Hand == DrumHand.Right).ToList();
            var left = hits.Where(i => i.Stroke.Hand == DrumHand.Left).ToList();
            bool hasHands = right.Count > 1 && left.Count > 1;
            if (result.Spread > result.SpreadLimit)
            {
                // Whatever is behind most of the unevenness
                double drift = Math.Abs(result.Drift) / Math.Sqrt(12);
                double hands = hasHands ? Math.Abs(right.Average(i => i.Offset) - left.Average(i => i.Offset)) / 2 : 0;
                if (drift > result.Spread / 2 && drift >= hands && Math.Abs(result.Drift) > DRIFT_LIMIT)
                {
                    return result.Drift < 0 ? DrumLessonAdvice.Rushing : DrumLessonAdvice.Dragging;
                }

                return hands > result.Spread / 2 ? DrumLessonAdvice.HandsApart : DrumLessonAdvice.Uneven;
            }

            if (result.Dynamics < PASS_DYNAMICS)
            {
                bool hasAccents = _notes.Any(i => i.Stroke.Type == DrumNoteType.Accent);
                return hasAccents ? DrumLessonAdvice.LouderAccents : DrumLessonAdvice.SofterGhosts;
            }

            if (result.GracesHit < result.Graces / 2.0)
            {
                return DrumLessonAdvice.MissedGraces;
            }

            if (hasHands)
            {
                double difference = GetPlainVelocity(right) - GetPlainVelocity(left);
                if (Math.Abs(difference) > HAND_CONTRAST)
                {
                    return difference < 0 ? DrumLessonAdvice.WeakRight : DrumLessonAdvice.WeakLeft;
                }
            }

            // The advice has to agree with how the hits were shown
            var advice = result.AverageOffset > ON_TIME ? DrumLessonAdvice.AlwaysLate
                : result.AverageOffset < -ON_TIME ? DrumLessonAdvice.AlwaysEarly
                : hits.Count(i => Math.Abs(i.Offset) > ON_TIME) > hits.Count * MAX_OFF_PART ? DrumLessonAdvice.Loose
                : DrumLessonAdvice.None;
            return advice == DrumLessonAdvice.None && result.WeakestPad is not null ? DrumLessonAdvice.WeakPad : advice;

            static double GetPlainVelocity(List<Note> notes) =>
                notes.Where(i => i.Stroke.Type == DrumNoteType.Neutral).Select(i => (double) i.Velocity).DefaultIfEmpty(0).Average();
        }

        private FourLaneDrumPad? GetWeakestPad(List<Note> hits)
        {
            // How much worse than the others a drum has to be, so that it isn't just chance
            const double MISSED_PART = 0.1;
            const double SPREAD_FACTOR = 1.5;

            var pads = _notes.GroupBy(i => i.Stroke.Pad).ToList();
            if (pads.Count < 2 || hits.Count == 0)
            {
                return null;
            }

            var worst = pads.OrderByDescending(GetMissed).First();
            if (GetMissed(worst) >= MISSED_PART)
            {
                return pads.All(i => i == worst || GetMissed(i) < GetMissed(worst)) ? worst.Key : null;
            }

            double average = hits.Average(i => i.Offset);
            var spreads = pads.Select(i => (Pad: i.Key, Error: GetError(i))).OrderByDescending(i => i.Error).ToList();
            return spreads[0].Error > ON_TIME / 2 && spreads[0].Error > spreads[1].Error * SPREAD_FACTOR ? spreads[0].Pad : null;

            static double GetMissed(IEnumerable<Note> notes) => notes.Average(i => i.HitTime is null ? 1.0 : 0.0);

            double GetError(IEnumerable<Note> notes) => Math.Sqrt(notes.Where(i => i.HitTime is not null)
                .Select(i => Math.Pow(i.Offset - average, 2)).DefaultIfEmpty(0).Average());
        }

        private double? GetDynamics(List<Note> hits)
        {
            // Keyboards and some older drums only tell that they were hit
            if (!_exercise.HasDynamics || hits.Max(i => i.Velocity) - hits.Min(i => i.Velocity) < 0.02f)
            {
                return null;
            }

            int count = 0;
            int right = 0;
            foreach (var note in hits.Where(i => i.Stroke.Type != DrumNoteType.Neutral))
            {
                // Drums differ in how hard a hit seems to them, so only compare with the same one
                var others = hits.Where(i => i.Stroke.Type != note.Stroke.Type && IsSamePad(i.Stroke.Pad, note.Stroke.Pad)).ToList();
                if (others.Count == 0)
                {
                    continue;
                }

                double average = others.Average(i => i.Velocity);
                double contrast = note.Stroke.Type == DrumNoteType.Accent ? note.Velocity - average : average - note.Velocity;
                count++;
                if (contrast >= CONTRAST)
                {
                    right++;
                }
            }

            return count > 0 ? (double) right / count : null;
        }

        /// <summary>How much later each second is played than the one before.</summary>
        private static double GetSlope(List<Note> hits)
        {
            double time = hits.Average(i => i.Time);
            double offset = hits.Average(i => i.Offset);
            double variance = hits.Sum(i => (i.Time - time) * (i.Time - time));
            return variance > 0 ? hits.Sum(i => (i.Time - time) * (i.Offset - offset)) / variance : 0;
        }

        private bool IsRightPad(FourLaneDrumPad expected, FourLaneDrumPad pad)
        {
            return _exercise.IsForAnyPad ? pad != FourLaneDrumPad.Kick : IsSamePad(expected, pad);
        }

        /// <summary>
        /// Four-lane drums without cymbals have one pad for the drum and the cymbal of a color.
        /// </summary>
        private static bool IsSamePad(FourLaneDrumPad first, FourLaneDrumPad second)
        {
            return GetColor(first) == GetColor(second);

            static FourLaneDrumPad GetColor(FourLaneDrumPad pad) => pad switch
            {
                FourLaneDrumPad.YellowCymbal => FourLaneDrumPad.YellowDrum,
                FourLaneDrumPad.BlueCymbal   => FourLaneDrumPad.BlueDrum,
                FourLaneDrumPad.GreenCymbal  => FourLaneDrumPad.GreenDrum,
                _                            => pad,
            };
        }
    }
}
