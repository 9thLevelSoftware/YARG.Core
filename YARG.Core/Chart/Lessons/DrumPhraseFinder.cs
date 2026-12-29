using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    public enum DrumPhraseType
    {
        /// <summary>A pattern that repeats from measure to measure.</summary>
        Groove,
        /// <summary>A break from the groove that leads into the next measure.</summary>
        Fill,
    }

    /// <summary>
    /// A part of a drum chart that is worth practicing by itself.
    /// </summary>
    public class DrumPhrase
    {
        public DrumPhraseType Type { get; }

        public uint Tick { get; }
        public uint TickEnd { get; }

        /// <summary>
        /// Where to practice it from and to. Fills are practiced with the measure before, and up to the note they lead to.
        /// </summary>
        public uint PracticeTick { get; }
        public uint PracticeTickEnd { get; }

        /// <summary>How many times the song has it. For a groove, the number of measures.</summary>
        public int Count { get; }

        /// <summary>How hard it is compared to others, from its speed and the number of different pads.</summary>
        public double Difficulty { get; }

        public DrumPhrase(DrumPhraseType type, uint tick, uint tickEnd, uint practiceTick, uint practiceTickEnd,
            int count, double difficulty)
        {
            Type = type;
            Tick = tick;
            TickEnd = tickEnd;
            PracticeTick = practiceTick;
            PracticeTickEnd = practiceTickEnd;
            Count = count;
            Difficulty = difficulty;
        }
    }

    /// <summary>
    /// Finds the grooves and fills of a Pro Drums or four-lane chart, by comparing its measures with each other.
    /// </summary>
    public static class DrumPhraseFinder
    {
        // Fine enough to keep 32nd notes and triplets apart, and coarse enough for notes that are slightly off
        private const int STEPS_PER_QUARTER = 12;

        // How much two patterns have in common, from 0 to 1
        private const double SAME_GROOVE = 0.75;
        private const double SAME_FILL = 0.85;
        private const double SAME_BEAT = 0.6;

        private const int MIN_GROOVE_MEASURES = 4;
        private const int MIN_GROOVE_NOTES = 4;
        private const int MAX_GROOVE_PRACTICE = 4;

        private const int MIN_FILL_DRUMS = 3;
        private const int MAX_FILL_MEASURES = 2;

        // One more pad is as hard as playing this many more notes each second
        private const double PAD_DIFFICULTY = 0.5;

        private readonly struct Hit : IEquatable<Hit>
        {
            public readonly int Step;
            public readonly int Pad;

            public Hit(int step, int pad)
            {
                Step = step;
                Pad = pad;
            }

            public bool Equals(Hit other) => Step == other.Step && Pad == other.Pad;
            public override bool Equals(object? obj) => obj is Hit other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Step, Pad);
        }

        private class Measure
        {
            public uint Tick;
            public uint TickEnd;
            public uint BeatLength;
            public int StepsPerBeat;
            public readonly HashSet<Hit> Hits = new();
            public Groove? Groove;

            public uint Length => TickEnd - Tick;
            public int Beats => (int) ((Length + BeatLength - 1) / BeatLength);
        }

        private class Groove
        {
            public readonly List<int> Measures = new();
            public HashSet<Hit> Hits = new();
        }

        private class Fill
        {
            public int Measure;
            public uint Tick;
            public uint TickEnd;
            public HashSet<Hit> Hits = new();
            public int Count = 1;
        }

        /// <returns>The different grooves and fills of a chart, in the order they first appear.</returns>
        public static List<DrumPhrase> Find(InstrumentDifficulty<DrumNote> chart, SyncTrack syncTrack)
        {
            var measures = GetMeasures(chart, syncTrack);
            var grooves = FindGrooves(measures);
            var phrases = new List<DrumPhrase>();
            foreach (var groove in grooves)
            {
                var (first, count) = FindBestRun(groove, measures);
                uint end = measures[first + count - 1].TickEnd;
                phrases.Add(new DrumPhrase(DrumPhraseType.Groove, measures[first].Tick, end, measures[first].Tick, end,
                    groove.Measures.Count, GetDifficulty(chart, syncTrack, measures[first].Tick, end)));
            }

            foreach (var fill in FindFills(measures))
            {
                var before = measures[Math.Max(0, fill.Measure - 1)];
                phrases.Add(new DrumPhrase(DrumPhraseType.Fill, fill.Tick, fill.TickEnd, before.Tick,
                    fill.TickEnd + measures[fill.Measure].BeatLength, fill.Count,
                    GetDifficulty(chart, syncTrack, fill.Tick, fill.TickEnd)));
            }

            return phrases.OrderBy(i => i.Tick).ToList();
        }

        private static List<Measure> GetMeasures(InstrumentDifficulty<DrumNote> chart, SyncTrack syncTrack)
        {
            var measures = new List<Measure>();
            if (chart.Notes.Count == 0)
            {
                return measures;
            }

            uint resolution = syncTrack.Resolution;
            uint lastTick = chart.Notes[^1].Tick;
            var timeSignatures = syncTrack.TimeSignatures;
            for (int i = 0; i < timeSignatures.Count; i++)
            {
                var timeSignature = timeSignatures[i];
                bool isCompound = timeSignature.Denominator >= 8 && timeSignature.Numerator > 3 && timeSignature.Numerator % 3 == 0;
                uint beatLength = Math.Max(1, resolution * 4 / timeSignature.Denominator * (isCompound ? 3u : 1u));
                uint length = Math.Max(1, resolution * 4 * timeSignature.Numerator / timeSignature.Denominator);
                uint end = i + 1 < timeSignatures.Count ? timeSignatures[i + 1].Tick : uint.MaxValue;
                for (uint tick = timeSignature.Tick; tick < end && tick <= lastTick; tick += length)
                {
                    measures.Add(new Measure { Tick = tick, TickEnd = Math.Min(end, tick + length), BeatLength = beatLength,
                        StepsPerBeat = GetStep(beatLength, resolution) });
                }
            }

            int current = 0;
            foreach (var note in chart.Notes.SelectMany(i => i.ChildNotes.Append(i)))
            {
                while (current < measures.Count && note.Tick >= measures[current].TickEnd)
                {
                    current++;
                }

                if (current == measures.Count || note.Tick < measures[current].Tick)
                {
                    continue;
                }

                var measure = measures[current];
                int step = GetStep(note.Tick - measure.Tick, resolution);
                if (step < GetStep(measure.Length, resolution))
                {
                    measure.Hits.Add(new Hit(step, note.Pad));
                }
                else if (current + 1 < measures.Count)
                {
                    // Just before a bar line
                    measures[current + 1].Hits.Add(new Hit(0, note.Pad));
                }
            }

            return measures;

            static int GetStep(uint ticks, uint resolution) =>
                (int) Math.Round((double) ticks * STEPS_PER_QUARTER / resolution, MidpointRounding.AwayFromZero);
        }

        private static List<Groove> FindGrooves(List<Measure> measures)
        {
            var candidates = new List<Groove>();
            for (int i = 0; i < measures.Count; i++)
            {
                var measure = measures[i];
                if (measure.Hits.Count < MIN_GROOVE_NOTES)
                {
                    continue;
                }

                var best = candidates
                    .Where(c => measures[c.Measures[0]].Length == measure.Length)
                    .Select(c => (Groove: c, Similarity: GetSimilarity(c.Hits, measure.Hits)))
                    .Where(c => c.Similarity >= SAME_GROOVE)
                    .OrderByDescending(c => c.Similarity)
                    .FirstOrDefault().Groove;
                if (best is null)
                {
                    best = new Groove { Hits = measure.Hits };
                    candidates.Add(best);
                }

                best.Measures.Add(i);
            }

            // A fill can come back many times too, but not right after itself
            var grooves = candidates
                .Where(c => c.Measures.Count >= MIN_GROOVE_MEASURES && c.Measures.Zip(c.Measures.Skip(1), (a, b) => b - a).Any(d => d == 1))
                .ToList();
            foreach (var groove in grooves)
            {
                // The first measure may have a crash or a small variation, so go by the most common one
                groove.Hits = groove.Measures
                    .GroupBy(i => measures[i].Hits, HashSet<Hit>.CreateSetComparer())
                    .OrderByDescending(i => i.Count())
                    .First().Key;
                foreach (int i in groove.Measures)
                {
                    measures[i].Groove = groove;
                }
            }

            return grooves;
        }

        /// <summary>
        /// Finds the stretch of a groove with the fewest variations.
        /// </summary>
        private static (int First, int Count) FindBestRun(Groove groove, List<Measure> measures)
        {
            var best = (First: groove.Measures[0], Count: 1);
            double bestScore = 0;
            foreach (int first in groove.Measures)
            {
                double score = 0;
                for (int count = 1; count <= MAX_GROOVE_PRACTICE; count++)
                {
                    int index = first + count - 1;
                    if (index >= measures.Count || measures[index].Groove != groove)
                    {
                        break;
                    }

                    score += GetSimilarity(measures[index].Hits, groove.Hits);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = (first, count);
                    }
                }
            }

            return best;
        }

        private static List<Fill> FindFills(List<Measure> measures)
        {
            var fills = new List<Fill>();
            for (int i = 1; i < measures.Count; i++)
            {
                var groove = measures[i - 1].Groove;
                if (groove is null || measures[i].Length != measures[i - 1].Length || TryGetFill(measures, i, groove) is not { } fill)
                {
                    continue;
                }

                var same = fills.Find(f => f.TickEnd - f.Tick == fill.TickEnd - fill.Tick && GetSimilarity(f.Hits, fill.Hits) >= SAME_FILL);
                if (same is not null)
                {
                    same.Count++;
                }
                else
                {
                    fills.Add(fill);
                }
            }

            return fills;
        }

        private static Fill? TryGetFill(List<Measure> measures, int index, Groove groove)
        {
            var measure = measures[index];
            int steps = measure.StepsPerBeat;

            // The fill is everything from where the groove stops to the end of the measure
            int firstBeat = measure.Beats;
            while (firstBeat > 0 &&
                GetSimilarity(GetBeat(measure.Hits, steps, firstBeat - 1), GetBeat(groove.Hits, steps, firstBeat - 1)) < SAME_BEAT)
            {
                firstBeat--;
            }

            if (firstBeat == measure.Beats || (firstBeat == 0 && measure.Groove is not null))
            {
                return null;
            }

            var fill = new Fill
            {
                Measure = index,
                Tick = measure.Tick + (uint) firstBeat * measure.BeatLength,
                TickEnd = measure.TickEnd,
                Hits = measure.Hits.Where(i => i.Step >= firstBeat * steps)
                    .Select(i => new Hit(i.Step - firstBeat * steps, i.Pad)).ToHashSet(),
            };

            if (!IsFill(fill.Hits))
            {
                return null;
            }

            // Long fills go on for another measure
            for (int next = index + 1; next < index + MAX_FILL_MEASURES && next < measures.Count; next++)
            {
                if (measures[next].Groove is not null || !IsFill(measures[next].Hits))
                {
                    break;
                }

                int offset = (measure.Beats - firstBeat + (next - index - 1) * measure.Beats) * steps;
                fill.Hits.UnionWith(measures[next].Hits.Select(i => new Hit(i.Step + offset, i.Pad)));
                fill.TickEnd = measures[next].TickEnd;
            }

            return fill;
        }

        /// <summary>Whether the hands are mostly on the drums, instead of keeping time on a cymbal.</summary>
        private static bool IsFill(HashSet<Hit> hits)
        {
            int drums = hits.Count(i => i.Pad is not (int) FourLaneDrumPad.Kick and < (int) FourLaneDrumPad.YellowCymbal);
            int cymbals = hits.Count(i => i.Pad >= (int) FourLaneDrumPad.YellowCymbal);
            return drums >= MIN_FILL_DRUMS && drums > cymbals;
        }

        private static HashSet<Hit> GetBeat(HashSet<Hit> hits, int steps, int beat)
        {
            return hits.Where(i => i.Step >= beat * steps && i.Step < (beat + 1) * steps).ToHashSet();
        }

        private static double GetSimilarity(HashSet<Hit> a, HashSet<Hit> b)
        {
            return a.Count + b.Count > 0 ? 2.0 * a.Count(b.Contains) / (a.Count + b.Count) : 1;
        }

        private static double GetDifficulty(InstrumentDifficulty<DrumNote> chart, SyncTrack syncTrack, uint tick, uint tickEnd)
        {
            var notes = chart.Notes.Where(i => i.Tick >= tick && i.Tick < tickEnd).ToList();
            if (notes.Count == 0)
            {
                return 0;
            }

            double seconds = syncTrack.TickToTime(tickEnd) - syncTrack.TickToTime(tick);
            int pads = notes.SelectMany(i => i.ChildNotes.Append(i)).Select(i => i.Pad).Distinct().Count();
            return notes.Count / Math.Max(0.1, seconds) + pads * PAD_DIFFICULTY;
        }
    }
}
