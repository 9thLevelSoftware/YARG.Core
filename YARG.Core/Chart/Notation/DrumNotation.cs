using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    /// <summary>
    /// A note or rest on a drum staff.
    /// </summary>
    public class DrumNotationSymbol
    {
        /// <summary>
        /// Where the symbol is written. The notes may be slightly off this, since sheet music has a coarser grid.
        /// </summary>
        public uint Tick { get; }

        /// <summary>The written length as a fraction of a whole note: 4 is a quarter note, 8 an eighth, and so on.</summary>
        public uint Value { get; }
        public bool IsDotted { get; }
        /// <summary>Whether three of these take the time of two.</summary>
        public bool IsTriplet { get; }
        /// <summary>Whether this is a rest for a whole measure, however long the measure is.</summary>
        public bool IsMeasureRest { get; }

        /// <summary>The beat within the measure. Notes in the same beat are beamed together.</summary>
        public int Beat { get; }

        /// <summary>The notes of the chart, as they are. Empty for a rest.</summary>
        public IReadOnlyList<DrumNote> Notes { get; }
        public bool IsRest => Notes.Count == 0;

        /// <summary>Whether the notes are too far off the written position for it to be exact.</summary>
        public bool IsApproximate { get; }

        public DrumNotationSymbol(uint tick, uint value, bool isDotted, bool isTriplet, int beat,
            IReadOnlyList<DrumNote>? notes = null, bool isApproximate = false, bool isMeasureRest = false)
        {
            Tick = tick;
            Value = value;
            IsDotted = isDotted;
            IsTriplet = isTriplet;
            Beat = beat;
            Notes = notes ?? Array.Empty<DrumNote>();
            IsApproximate = isApproximate;
            IsMeasureRest = isMeasureRest;
        }
    }

    public class DrumNotationMeasure
    {
        public uint Tick { get; }
        public uint TickEnd { get; }
        public TimeSignatureChange TimeSignature { get; }

        /// <summary>Everything but the kick, written with stems up.</summary>
        public IReadOnlyList<DrumNotationSymbol> Hands { get; }
        /// <summary>The kick, written with stems down.</summary>
        public IReadOnlyList<DrumNotationSymbol> Feet { get; }

        public DrumNotationMeasure(uint tick, uint tickEnd, TimeSignatureChange timeSignature,
            IReadOnlyList<DrumNotationSymbol> hands, IReadOnlyList<DrumNotationSymbol> feet)
        {
            Tick = tick;
            TickEnd = tickEnd;
            TimeSignature = timeSignature;
            Hands = hands;
            Feet = feet;
        }
    }

    /// <summary>
    /// Works out how a Pro Drums or four-lane chart is written as sheet music. Only the written positions are rounded;
    /// every note of the chart is kept once, unchanged.
    /// </summary>
    public static class DrumNotation
    {
        // How many parts a beat can be split into, simplest first. Multiples of three are triplets.
        private static readonly uint[] SIMPLE_DIVISIONS = { 1, 2, 4, 3, 6, 8, 12 };
        // Beats of three eighth notes, as in 6/8
        private static readonly uint[] COMPOUND_DIVISIONS = { 3, 6, 12 };

        // As a part of a beat. Less than half the distance between the closest positions of different divisions.
        private const double TOLERANCE = 1 / 96.0;

        /// <param name="chart">The notes to write.</param>
        /// <param name="syncTrack">The song's measures.</param>
        /// <param name="songEnd">Where to write empty measures up to, if the song goes on after the last note.</param>
        public static List<DrumNotationMeasure> Create(InstrumentDifficulty<DrumNote> chart, SyncTrack syncTrack, uint songEnd = 0)
        {
            var measures = new List<DrumNotationMeasure>();
            var hands = new Voice(chart, isFeet: false);
            var feet = new Voice(chart, isFeet: true);
            uint lastTick = Math.Max(songEnd, chart.Notes.Count > 0 ? chart.Notes[^1].Tick : 0);

            var timeSignatures = syncTrack.TimeSignatures;
            for (int i = 0; i < timeSignatures.Count; i++)
            {
                var timeSignature = timeSignatures[i];
                uint end = i + 1 < timeSignatures.Count ? timeSignatures[i + 1].Tick : uint.MaxValue;
                uint length = Math.Max(1, syncTrack.Resolution * 4 * timeSignature.Numerator / timeSignature.Denominator);
                for (uint tick = timeSignature.Tick; tick < end; tick += length)
                {
                    // A note just before a bar line can end up in the measure after the last one
                    if (tick > lastTick && hands.IsDone && feet.IsDone)
                    {
                        return measures;
                    }

                    uint tickEnd = Math.Min(end, tick + length);
                    measures.Add(new DrumNotationMeasure(tick, tickEnd, timeSignature,
                        hands.WriteMeasure(tick, tickEnd, timeSignature, syncTrack.Resolution),
                        feet.WriteMeasure(tick, tickEnd, timeSignature, syncTrack.Resolution)));
                }
            }

            return measures;
        }

        /// <summary>
        /// Where a pad is written, in steps up from the bottom line of the staff.
        /// </summary>
        public static int GetStaffPosition(FourLaneDrumPad pad)
        {
            return pad switch
            {
                FourLaneDrumPad.Kick         => 1,
                FourLaneDrumPad.GreenDrum    => 3,
                FourLaneDrumPad.RedDrum      => 5,
                FourLaneDrumPad.BlueDrum     => 6,
                FourLaneDrumPad.YellowDrum   => 7,
                FourLaneDrumPad.BlueCymbal   => 8,
                FourLaneDrumPad.YellowCymbal => 9,
                FourLaneDrumPad.GreenCymbal  => 10,
                _ => throw new ArgumentOutOfRangeException(nameof(pad), pad, "The pad has no place on a drum staff."),
            };
        }

        /// <summary>
        /// Finds the pad that is written at a position, or null if there is none.
        /// </summary>
        public static FourLaneDrumPad? GetPad(int staffPosition)
        {
            for (var pad = FourLaneDrumPad.Kick; pad <= FourLaneDrumPad.GreenCymbal; pad++)
            {
                if (GetStaffPosition(pad) == staffPosition)
                {
                    return pad;
                }
            }

            return null;
        }

        private class Voice
        {
            private readonly List<(uint Tick, List<DrumNote> Notes)> _chords = new();
            private int _next;

            public bool IsDone => _next == _chords.Count;

            public Voice(InstrumentDifficulty<DrumNote> chart, bool isFeet)
            {
                foreach (var chord in chart.Notes)
                {
                    var notes = new List<DrumNote>();
                    foreach (var note in chord.AllNotes)
                    {
                        if (note.Pad == (int) FourLaneDrumPad.Kick == isFeet)
                        {
                            notes.Add(note);
                        }
                    }

                    if (notes.Count > 0)
                    {
                        _chords.Add((chord.Tick, notes));
                    }
                }
            }

            public List<DrumNotationSymbol> WriteMeasure(uint tick, uint tickEnd, TimeSignatureChange timeSignature, uint resolution)
            {
                bool isCompound = timeSignature.Denominator >= 8 && timeSignature.Numerator > 3 && timeSignature.Numerator % 3 == 0;
                double beatLength = resolution * 4.0 / timeSignature.Denominator * (isCompound ? 3 : 1);
                int beatCount = Math.Max(1, (int) Math.Ceiling((tickEnd - tick) / beatLength - TOLERANCE));

                var symbols = new List<DrumNotationSymbol>();
                for (int beat = 0; beat < beatCount; beat++)
                {
                    double start = tick + beat * beatLength;
                    // A new time signature can cut a measure short
                    double length = Math.Min(1, (tickEnd - start) / beatLength);
                    WriteBeat(symbols, beat, start, beatLength, length, timeSignature.Denominator, isCompound);
                }

                if (symbols.All(i => i.IsRest))
                {
                    return new List<DrumNotationSymbol> { new(tick, 1, false, false, 0, isMeasureRest: true) };
                }

                if (!isCompound)
                {
                    JoinRests(symbols, timeSignature);
                }

                return symbols;
            }

            private void WriteBeat(List<DrumNotationSymbol> symbols, int beat, double start, double beatLength, double length,
                uint denominator, bool isCompound)
            {
                int first = _next;
                int last = first;
                var positions = new List<double>();
                while (last < _chords.Count && (_chords[last].Tick - start) / beatLength < length - TOLERANCE)
                {
                    // A little early for this beat still counts as being on it
                    positions.Add(Math.Max(0, (_chords[last].Tick - start) / beatLength));
                    last++;
                }

                uint division = FindDivision(positions, length, isCompound ? COMPOUND_DIVISIONS : SIMPLE_DIVISIONS);
                bool isTriplet = !isCompound && division % 3 == 0;
                uint slotValue = isCompound ? denominator * division / 3
                    : isTriplet ? denominator * division * 2 / 3
                    : denominator * division;
                uint end = Math.Max(1, (uint) Math.Round(length * division));

                // Notes that would be written in the same place, such as a flam, share a symbol
                var groups = new SortedDictionary<uint, (List<DrumNote> Notes, bool IsApproximate)>();
                for (int i = 0; i < positions.Count; i++)
                {
                    uint slot = (uint) Math.Round(positions[i] * division);
                    if (slot >= end)
                    {
                        // Closer to the next beat, so it and whatever follows it are written there
                        last = first + i;
                        break;
                    }

                    double exact = (_chords[first + i].Tick - start) / beatLength;
                    bool isApproximate = Math.Abs(exact - (double) slot / division) > TOLERANCE;
                    if (!groups.TryGetValue(slot, out var group))
                    {
                        group = (new List<DrumNote>(), false);
                    }

                    group.Notes.AddRange(_chords[first + i].Notes);
                    groups[slot] = (group.Notes, group.IsApproximate || isApproximate);
                }

                _next = last;

                uint position = 0;
                var slots = groups.Keys.ToList();
                for (int i = 0; i < slots.Count; i++)
                {
                    WriteRests(position, slots[i]);

                    uint space = (i + 1 < slots.Count ? slots[i + 1] : end) - slots[i];
                    uint noteLength = GetLongestNote(space);
                    Write(slots[i], noteLength, groups[slots[i]].Notes, groups[slots[i]].IsApproximate);
                    position = slots[i] + noteLength;
                }

                WriteRests(position, end);

                void WriteRests(uint from, uint to)
                {
                    while (from < to)
                    {
                        uint restLength = to - from;
                        if (!isCompound || restLength != division)
                        {
                            // Only a whole beat of silence in compound time is a dotted rest, since others would
                            // hide the stronger parts of the beat
                            restLength = 1;
                            while (from % (restLength * 2) == 0 && from + restLength * 2 <= to)
                            {
                                restLength *= 2;
                            }
                        }

                        Write(from, restLength, null, false);
                        from += restLength;
                    }
                }

                void Write(uint slot, uint slotLength, List<DrumNote>? notes, bool isApproximate)
                {
                    // Lengths of three are the next longer note without its last quarter
                    bool isDotted = slotLength % 3 == 0;
                    uint value = isDotted ? slotValue * 3 / (slotLength * 2) : slotValue / slotLength;
                    uint tick = (uint) Math.Round(start + slot * beatLength / division);
                    symbols.Add(new DrumNotationSymbol(tick, value, isDotted, isTriplet, beat, notes, isApproximate));
                }
            }

            /// <summary>
            /// Finds the simplest division that has all the positions, or the one that comes closest.
            /// </summary>
            private static uint FindDivision(List<double> positions, double length, uint[] divisions)
            {
                uint best = divisions[0];
                (int Shared, double Error) bestFit = (int.MaxValue, double.MaxValue);
                foreach (uint division in divisions)
                {
                    double error = GetError(length);
                    foreach (double position in positions)
                    {
                        error = Math.Max(error, GetError(position));
                    }

                    // Keep notes apart where possible, even if that means a finer grid than they need
                    int shared = positions.Count - positions.Select(i => Math.Round(i * division)).Distinct().Count();
                    if (shared == 0 && error <= TOLERANCE)
                    {
                        return division;
                    }

                    if ((shared, error).CompareTo(bestFit) < 0)
                    {
                        best = division;
                        bestFit = (shared, error);
                    }

                    double GetError(double position) => Math.Abs(position - Math.Round(position * division) / division);
                }

                return best;
            }

            /// <summary>
            /// The longest single note, plain or dotted, that fits.
            /// </summary>
            private static uint GetLongestNote(uint space)
            {
                uint length = 1;
                while (length * 2 <= space)
                {
                    length *= 2;
                }

                return length >= 2 && length / 2 * 3 <= space ? length / 2 * 3 : length;
            }

            /// <summary>
            /// Writes two beats of silence as one rest, unless that would hide the middle of the measure.
            /// </summary>
            private static void JoinRests(List<DrumNotationSymbol> symbols, TimeSignatureChange timeSignature)
            {
                if (timeSignature.Numerator % 2 != 0 || timeSignature.Denominator < 2)
                {
                    return;
                }

                for (int i = 0; i + 1 < symbols.Count; i++)
                {
                    if (symbols[i].Beat % 2 == 0 && IsBeatRest(symbols[i]) && IsBeatRest(symbols[i + 1]))
                    {
                        symbols[i] = new DrumNotationSymbol(symbols[i].Tick, timeSignature.Denominator / 2, false, false, symbols[i].Beat);
                        symbols.RemoveAt(i + 1);
                    }
                }

                bool IsBeatRest(DrumNotationSymbol symbol) =>
                    symbol.IsRest && !symbol.IsDotted && !symbol.IsTriplet && symbol.Value == timeSignature.Denominator;
            }
        }
    }
}
