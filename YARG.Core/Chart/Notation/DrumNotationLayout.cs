using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    /// <summary>
    /// A character of a SMuFL music font, such as Bravura. Its origin goes at the position given.
    /// </summary>
    public readonly struct DrumNotationGlyph
    {
        public readonly char Character;
        public readonly float X;
        public readonly float Y;
        /// <summary>Whether this belongs to a note that isn't quite where it's written.</summary>
        public readonly bool IsApproximate;

        public DrumNotationGlyph(char character, float x, float y, bool isApproximate)
        {
            Character = character;
            X = x;
            Y = y;
            IsApproximate = isApproximate;
        }
    }

    /// <summary>
    /// A filled rectangle: a staff line, bar line, stem or beam.
    /// </summary>
    public readonly struct DrumNotationBar
    {
        public readonly float Left;
        public readonly float Bottom;
        public readonly float Right;
        public readonly float Top;

        public DrumNotationBar(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }
    }

    /// <summary>
    /// Where a note's head is, for finding the note that was clicked.
    /// </summary>
    public readonly struct DrumNotationHead
    {
        public readonly DrumNote Note;
        /// <summary>The middle of the head.</summary>
        public readonly float X;
        public readonly float Y;

        public DrumNotationHead(DrumNote note, float x, float y)
        {
            Note = note;
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// A letter below a note that tells which hand plays it.
    /// </summary>
    public readonly struct DrumNotationLetter
    {
        public readonly DrumHand Hand;
        public readonly bool IsGrace;
        /// <summary>The middle of the letter.</summary>
        public readonly float X;

        public DrumNotationLetter(DrumHand hand, bool isGrace, float x)
        {
            Hand = hand;
            IsGrace = isGrace;
            X = x;
        }
    }

    /// <summary>
    /// One line of sheet music. Positions are in staff spaces, the distance between two staff lines, from the left end
    /// of the bottom staff line.
    /// </summary>
    public class DrumNotationSystem
    {
        internal readonly List<DrumNotationGlyph> GlyphList = new();
        internal readonly List<DrumNotationBar> BarList = new();
        internal readonly List<DrumNotationHead> HeadList = new();
        internal readonly List<DrumNotationLetter> LetterList = new();
        internal readonly List<(uint Tick, float X)> Columns = new();

        public uint Tick { get; }
        public uint TickEnd { get; }
        /// <summary>The number of the first measure, counted from one.</summary>
        public int MeasureNumber { get; }

        public IReadOnlyList<DrumNotationGlyph> Glyphs => GlyphList;
        public IReadOnlyList<DrumNotationBar> Bars => BarList;
        public IReadOnlyList<DrumNotationHead> Heads => HeadList;

        /// <summary>The sticking, if it was given. All letters are at <see cref="DrumNotationLayout.LetterY"/>.</summary>
        public IReadOnlyList<DrumNotationLetter> Letters => LetterList;

        internal DrumNotationSystem(uint tick, uint tickEnd, int measureNumber)
        {
            Tick = tick;
            TickEnd = tickEnd;
            MeasureNumber = measureNumber;
        }

        /// <summary>Where the notes written at a tick are.</summary>
        internal float GetColumnX(uint tick) => Columns.FindLast(i => i.Tick == tick).X;

        /// <summary>Where a moment is on this line. Goes at an uneven speed, since close notes get extra space.</summary>
        public float GetX(double tick)
        {
            for (int i = 1; i < Columns.Count; i++)
            {
                if (tick <= Columns[i].Tick || i == Columns.Count - 1)
                {
                    var (startTick, startX) = Columns[i - 1];
                    var (endTick, endX) = Columns[i];
                    double progress = endTick > startTick ? (tick - startTick) / (endTick - startTick) : 1;
                    return startX + (endX - startX) * (float) Math.Clamp(progress, 0, 1);
                }
            }

            return 0f;
        }

        public double GetTick(float x)
        {
            for (int i = 1; i < Columns.Count; i++)
            {
                if (x <= Columns[i].X || i == Columns.Count - 1)
                {
                    var (startTick, startX) = Columns[i - 1];
                    var (endTick, endX) = Columns[i];
                    double progress = endX > startX ? (x - startX) / (endX - startX) : 1;
                    return startTick + (double) (endTick - startTick) * Math.Clamp(progress, 0, 1);
                }
            }

            return Tick;
        }
    }

    /// <summary>
    /// Arranges drum notation into lines of a given width, down to the position of every sign.
    /// </summary>
    public class DrumNotationLayout
    {
        private const char CLEF = '\uE069';
        private const char TIME_SIGNATURE_0 = '\uE080';
        private const char HEAD_WHOLE = '\uE0A2';
        private const char HEAD_HALF = '\uE0A3';
        private const char HEAD_BLACK = '\uE0A4';
        private const char HEAD_X_WHOLE = '\uE0A7';
        private const char HEAD_X_HALF = '\uE0A8';
        private const char HEAD_X_BLACK = '\uE0A9';
        private const char PARENTHESIS_LEFT = '\uE0F5';
        private const char PARENTHESIS_RIGHT = '\uE0F6';
        private const char DOT = '\uE1E7';
        private const char FLAG_8_UP = '\uE240';
        private const char FLAG_8_DOWN = '\uE241';
        private const char REST_WHOLE = '\uE4E3';
        private const char ACCENT_ABOVE = '\uE4A0';
        private const char ACCENT_BELOW = '\uE4A1';
        private const char OPEN = '\uE614';
        private const char CLOSED = '\uE633';
        private const char TRIPLET = '\uE883';
        private const char GRACE_NOTE = '\uE562';
        private const char BUZZ = '\uE22A';

        private const float HEAD_WIDTH = 1.18f;
        private const float LINE_THICKNESS = 0.13f;
        private const float STEM_THICKNESS = 0.12f;
        private const float STEM_LENGTH = 3f;
        private const float BEAM_THICKNESS = 0.5f;
        private const float BEAM_DISTANCE = 0.75f;

        private const float REST_Y = 2f;
        // Leaves room for the kick
        private const float RAISED_REST_Y = 3f;

        private const float CLEF_WIDTH = 3f;
        private const float TIME_SIGNATURE_WIDTH = 3f;
        private const float MEASURE_PADDING = 1.6f;
        private const float QUARTER_WIDTH = 6.5f;
        private const float MIN_COLUMN_WIDTH = 2.2f;
        private const float MAX_STRETCH = 1.8f;

        private const float MIN_TOP = 10.5f;
        private const float MIN_BOTTOM = -4.5f;
        private const float MIN_TOP_WITH_STICKING = 7.5f;
        private const float EDGE_SPACE = 0.3f;

        private const float GRACE_WIDTH = 1.35f;
        private const float GRACE_HEAD_WIDTH = 0.8f;
        private const float LETTER_HEIGHT = 2f;
        // Room for a mark under each letter
        private const float MARK_HEIGHT = 1f;
        // Makes clear which line of music a mark belongs to
        private const float MARK_DISTANCE = 1.5f;

        public IReadOnlyList<DrumNotationSystem> Systems { get; }

        /// <summary>How far above the bottom staff line to leave room. The same for every line of music.</summary>
        public float Top { get; }
        /// <summary>How far below the bottom staff line to leave room. Negative.</summary>
        public float Bottom { get; }
        /// <summary>The distance from one line of music to the next.</summary>
        public float Height => Top - Bottom;

        /// <summary>How much the tightest line is squeezed to fit the width. At least 1 if there's room for all of it.</summary>
        public float Stretch { get; }

        /// <summary>The middle of the letters that show the sticking.</summary>
        public float LetterY { get; }
        /// <summary>The middle of the space for marks below each note. Only there if a sticking was given.</summary>
        public float MarkY { get; }

        private DrumNotationLayout(List<DrumNotationSystem> systems, float stretch, bool hasStickings)
        {
            Systems = systems;
            Stretch = stretch;
            // A sticking takes the room that is otherwise kept free to tell the lines apart
            Top = hasStickings ? MIN_TOP_WITH_STICKING : MIN_TOP;
            Bottom = hasStickings ? 0f : MIN_BOTTOM;
            foreach (var system in systems)
            {
                foreach (var glyph in system.Glyphs)
                {
                    var (below, above) = GetMarkExtent(glyph.Character);
                    Top = Math.Max(Top, glyph.Y + above + EDGE_SPACE);
                    Bottom = Math.Min(Bottom, glyph.Y + below - EDGE_SPACE);
                }

                foreach (var bar in system.Bars)
                {
                    Top = Math.Max(Top, bar.Top + EDGE_SPACE);
                    Bottom = Math.Min(Bottom, bar.Bottom - EDGE_SPACE);
                }
            }

            if (hasStickings)
            {
                // As close to the staff as the lowest sign allows
                float lowest = -EDGE_SPACE;
                foreach (var system in systems)
                {
                    foreach (var bar in system.Bars)
                    {
                        lowest = Math.Min(lowest, bar.Bottom - EDGE_SPACE);
                    }

                    foreach (var glyph in system.Glyphs)
                    {
                        if (glyph.Character is ACCENT_BELOW or TRIPLET)
                        {
                            lowest = Math.Min(lowest, glyph.Y + GetMarkExtent(glyph.Character).Below - EDGE_SPACE);
                        }
                    }
                }

                LetterY = lowest - LETTER_HEIGHT / 2;
                MarkY = systems.Any(i => i.Letters.Count > 0)
                    ? LetterY - (LETTER_HEIGHT + MARK_HEIGHT) / 2
                    : lowest - MARK_HEIGHT / 2;
                Bottom = Math.Min(Bottom, MarkY - MARK_HEIGHT / 2 - MARK_DISTANCE);
            }
        }

        /// <summary>
        /// How far the signs that go outside the stems reach from their origin. No other sign gets past a stem.
        /// </summary>
        private static (float Below, float Above) GetMarkExtent(char character)
        {
            return character switch
            {
                ACCENT_ABOVE => (0f, 0.98f),
                ACCENT_BELOW => (-0.98f, 0f),
                OPEN         => (0f, 0.8f),
                CLOSED       => (0f, 1.09f),
                TRIPLET      => (-0.03f, 1.5f),
                _            => (0f, 0f),
            };
        }

        /// <param name="measures">What to lay out, from <see cref="DrumNotation.Create"/>.</param>
        /// <param name="resolution">Ticks for each quarter note.</param>
        /// <param name="width">The width of a line, in staff spaces.</param>
        /// <param name="stickings">
        /// Strokes to write the hand and the grace notes of, by their tick. Empty to only leave room for marks.
        /// </param>
        public static DrumNotationLayout Create(IReadOnlyList<DrumNotationMeasure> measures, uint resolution, float width,
            IReadOnlyDictionary<uint, DrumStroke>? stickings = null)
        {
            var systems = new List<DrumNotationSystem>();
            var columns = measures.Select(i => GetColumns(i, resolution)).ToList();
            float minStretch = MAX_STRETCH;
            for (int first = 0; first < measures.Count;)
            {
                float fixedWidth = CLEF_WIDTH;
                float columnWidth = 0f;
                int last = first;
                while (last < measures.Count)
                {
                    float nextFixed = fixedWidth + MEASURE_PADDING + (ShowsTimeSignature(last) ? TIME_SIGNATURE_WIDTH : 0f) +
                        columns[last].Sum(i => GetGraceWidth(i.Tick));
                    float nextColumns = columnWidth + columns[last].Sum(i => i.Width);
                    if (last > first && nextFixed + nextColumns > width)
                    {
                        break;
                    }

                    fixedWidth = nextFixed;
                    columnWidth = nextColumns;
                    last++;
                }

                // Fill the line, or squeeze a single measure that is too long for it
                float stretch = Math.Min(MAX_STRETCH, Math.Max(0.1f, (width - fixedWidth) / columnWidth));
                minStretch = Math.Min(minStretch, stretch);

                var system = new DrumNotationSystem(measures[first].Tick, measures[last - 1].TickEnd, first + 1);
                float x = CLEF_WIDTH;
                AddGlyph(system, CLEF, 0.7f, 2f);
                for (int i = first; i < last; i++)
                {
                    if (ShowsTimeSignature(i))
                    {
                        AddTimeSignature(system, measures[i].TimeSignature, x);
                        x += TIME_SIGNATURE_WIDTH;
                    }

                    x += MEASURE_PADDING;
                    foreach (var (tick, columnSpace) in columns[i])
                    {
                        x += GetGraceWidth(tick);
                        system.Columns.Add((tick, x));
                        x += columnSpace * stretch;
                    }

                    AddMeasure(system, measures[i], x);
                    AddStickings(system, columns[i], stickings);
                    AddBar(system, x - LINE_THICKNESS, 0f, x, 4f);
                }

                system.Columns.Add((system.TickEnd, x));
                for (int line = 0; line < 5; line++)
                {
                    AddBar(system, 0f, line - LINE_THICKNESS / 2, x, line + LINE_THICKNESS / 2);
                }

                systems.Add(system);
                first = last;
            }

            return new DrumNotationLayout(systems, minStretch, stickings is not null);

            float GetGraceWidth(uint tick) =>
                stickings is not null && stickings.TryGetValue(tick, out var stroke) ? stroke.Graces.Count * GRACE_WIDTH : 0f;

            bool ShowsTimeSignature(int index) => index == 0 ||
                measures[index].TimeSignature.Numerator != measures[index - 1].TimeSignature.Numerator ||
                measures[index].TimeSignature.Denominator != measures[index - 1].TimeSignature.Denominator;
        }

        /// <summary>
        /// Finds the line a moment is on.
        /// </summary>
        public int FindSystem(double tick)
        {
            for (int i = 0; i < Systems.Count; i++)
            {
                if (tick < Systems[i].TickEnd)
                {
                    return i;
                }
            }

            return Systems.Count - 1;
        }

        /// <summary>
        /// Everything that starts at the same time goes in one column, as wide as the time to the next one needs.
        /// </summary>
        private static List<(uint Tick, float Width)> GetColumns(DrumNotationMeasure measure, uint resolution)
        {
            var ticks = measure.Hands.Concat(measure.Feet).Select(i => i.Tick).Append(measure.Tick).Distinct().OrderBy(i => i).ToList();
            var columns = new List<(uint, float)>();
            for (int i = 0; i < ticks.Count; i++)
            {
                uint end = i + 1 < ticks.Count ? ticks[i + 1] : measure.TickEnd;
                float quarters = (float) (end - ticks[i]) / resolution;
                columns.Add((ticks[i], Math.Max(MIN_COLUMN_WIDTH, QUARTER_WIDTH * (float) Math.Sqrt(quarters))));
            }

            return columns;
        }

        private static void AddStickings(DrumNotationSystem system, List<(uint Tick, float Width)> columns,
            IReadOnlyDictionary<uint, DrumStroke>? stickings)
        {
            foreach (var (tick, _) in columns)
            {
                if (stickings is null || !stickings.TryGetValue(tick, out var stroke))
                {
                    continue;
                }

                float x = system.GetColumnX(tick);
                float y = DrumNotation.GetStaffPosition(stroke.Pad) / 2f;
                system.LetterList.Add(new DrumNotationLetter(stroke.Hand, false, x + HEAD_WIDTH / 2));
                for (int i = 0; i < stroke.Graces.Count; i++)
                {
                    float graceX = x - (stroke.Graces.Count - i) * GRACE_WIDTH;
                    AddGlyph(system, GRACE_NOTE, graceX, y);
                    system.LetterList.Add(new DrumNotationLetter(stroke.Graces[i], true, graceX + GRACE_HEAD_WIDTH / 2));
                }

                if (stroke.IsBuzz)
                {
                    AddGlyph(system, BUZZ, GetStemX(x, isFeet: false) + STEM_THICKNESS / 2, y + STEM_LENGTH / 2);
                }
            }
        }

        private static void AddTimeSignature(DrumNotationSystem system, TimeSignatureChange timeSignature, float x)
        {
            AddNumber(timeSignature.Numerator, 3f);
            AddNumber(timeSignature.Denominator, 1f);

            void AddNumber(uint number, float y)
            {
                const float DIGIT_WIDTH = 1.75f;
                string digits = number.ToString();
                for (int i = 0; i < digits.Length; i++)
                {
                    float left = x + TIME_SIGNATURE_WIDTH / 2 + (i - digits.Length / 2f) * DIGIT_WIDTH;
                    AddGlyph(system, (char) (TIME_SIGNATURE_0 + (digits[i] - '0')), left, y);
                }
            }
        }

        private static void AddMeasure(DrumNotationSystem system, DrumNotationMeasure measure, float end)
        {
            bool hasHands = !measure.Hands[0].IsMeasureRest;
            bool hasFeet = !measure.Feet[0].IsMeasureRest;
            if (!hasHands && !hasFeet)
            {
                AddGlyph(system, REST_WHOLE, (system.GetColumnX(measure.Tick) + end) / 2 - HEAD_WIDTH / 2, 3f);
                return;
            }

            // Drum music is easier to read with one line of rests, and the hands usually have it
            if (hasHands)
            {
                AddVoice(system, measure.Hands, isFeet: false, restY: hasFeet ? RAISED_REST_Y : REST_Y);
            }

            if (hasFeet)
            {
                AddVoice(system, measure.Feet, isFeet: true, restY: hasHands ? null : REST_Y);
            }
        }

        private static void AddVoice(DrumNotationSystem system, IReadOnlyList<DrumNotationSymbol> symbols, bool isFeet, float? restY)
        {
            for (int first = 0; first < symbols.Count;)
            {
                int last = first;
                while (last < symbols.Count && symbols[last].Beat == symbols[first].Beat)
                {
                    last++;
                }

                AddBeat(system, symbols.Skip(first).Take(last - first).ToList(), isFeet, restY);
                first = last;
            }
        }

        private static void AddBeat(DrumNotationSystem system, List<DrumNotationSymbol> symbols, bool isFeet, float? restY)
        {
            foreach (var rest in symbols.Where(i => i.IsRest && restY != null))
            {
                // Rests come in the order whole, half, quarter, and so on. A whole rest hangs from the line above.
                float x = system.GetColumnX(rest.Tick);
                float y = restY!.Value;
                int kind = GetPower(rest.Value);
                if (y == RAISED_REST_Y)
                {
                    // The shorter a rest, the further down it goes
                    y += rest.Value >= 64 ? 2f : rest.Value >= 16 ? 1f : 0f;
                }

                AddGlyph(system, (char) (REST_WHOLE + kind), x, kind == 0 ? y + 1f : y);
                if (rest.IsDotted)
                {
                    AddGlyph(system, DOT, x + 1.5f, y + 0.5f);
                }
            }

            var notes = symbols.Where(i => !i.IsRest).ToList();
            if (notes.Count == 0)
            {
                return;
            }

            var beamed = notes.Where(i => i.Value >= 8).ToList();
            bool hasBeam = beamed.Count > 1;

            // Beams are level, so all of the beat's stems end at the furthest one
            float beamY = isFeet ? beamed.Append(notes[0]).Min(GetStemEnd) : beamed.Append(notes[0]).Max(GetStemEnd);
            float outside = isFeet ? 0f : 4f;
            foreach (var note in notes)
            {
                float stemEnd = hasBeam && note.Value >= 8 ? beamY : GetStemEnd(note);
                AddNote(system, note, isFeet, stemEnd, hasFlag: !hasBeam && note.Value >= 8);
                outside = isFeet ? Math.Min(outside, stemEnd - GetMarkHeight(note)) : Math.Max(outside, stemEnd + GetMarkHeight(note));
            }

            if (hasBeam)
            {
                AddBeams(system, beamed, isFeet, beamY);
            }

            if (notes.Any(i => i.IsTriplet))
            {
                float left = system.GetColumnX(symbols[0].Tick);
                float right = system.GetColumnX(symbols[^1].Tick) + HEAD_WIDTH;
                float middle = (left + right) / 2;
                float y = isFeet ? outside - 1.9f : outside + 0.4f;
                AddGlyph(system, TRIPLET, middle - 0.55f, y);

                // The beam already shows which notes belong together, unless some aren't on it
                if (!hasBeam || beamed.Count < symbols.Count)
                {
                    AddBar(system, left, y + 0.6f, middle - 0.9f, y + 0.6f + LINE_THICKNESS);
                    AddBar(system, middle + 0.9f, y + 0.6f, right, y + 0.6f + LINE_THICKNESS);
                }
            }

            float GetStemEnd(DrumNotationSymbol symbol) => isFeet
                ? symbol.Notes.Min(GetY) - STEM_LENGTH - GetExtraStem(symbol)
                : symbol.Notes.Max(GetY) + STEM_LENGTH + GetExtraStem(symbol);

            static float GetExtraStem(DrumNotationSymbol symbol) => symbol.Value > 16 ? (GetPower(symbol.Value) - 4) * BEAM_DISTANCE : 0f;
        }

        private static void AddNote(DrumNotationSystem system, DrumNotationSymbol symbol, bool isFeet, float stemEnd, bool hasFlag)
        {
            float x = system.GetColumnX(symbol.Tick);

            // Notes too close together to write apart, such as flams, share a head
            var heads = symbol.Notes.GroupBy(i => i.Pad).OrderBy(i => GetY(i.First())).ToList();
            float previousY = float.MinValue;
            bool wasShifted = false;
            bool hasShifted = false;
            foreach (var head in heads)
            {
                var note = head.First();
                float y = GetY(note);

                // Heads on neighboring positions don't fit above each other
                bool isShifted = y - previousY < 0.75f && !wasShifted;
                float headX = isShifted ? x + HEAD_WIDTH - STEM_THICKNESS : x;
                AddGlyph(system, GetHead(note, symbol.Value), headX, y, symbol.IsApproximate);
                if (note.IsGhost)
                {
                    AddGlyph(system, PARENTHESIS_LEFT, headX - 0.6f, y, symbol.IsApproximate);
                    AddGlyph(system, PARENTHESIS_RIGHT, headX + HEAD_WIDTH + 0.1f, y, symbol.IsApproximate);
                }

                if (y >= 5f)
                {
                    AddBar(system, headX - 0.4f, 5f - LINE_THICKNESS / 2, headX + HEAD_WIDTH + 0.4f, 5f + LINE_THICKNESS / 2);
                }

                foreach (var same in head)
                {
                    system.HeadList.Add(new DrumNotationHead(same, headX + HEAD_WIDTH / 2, y));
                }

                previousY = y;
                wasShifted = isShifted;
                hasShifted |= isShifted;
            }

            if (symbol.IsDotted)
            {
                foreach (var head in heads)
                {
                    // Dots go in the spaces, not on the lines
                    float y = GetY(head.First());
                    y = y == Math.Floor(y) ? y + 0.5f : y;
                    float right = hasShifted ? x + HEAD_WIDTH * 2 : x + HEAD_WIDTH;
                    AddGlyph(system, DOT, right + (head.First().IsGhost ? 0.8f : 0.4f), y, symbol.IsApproximate);
                }
            }

            if (symbol.Value > 1)
            {
                float stemX = GetStemX(x, isFeet);
                float start = isFeet ? GetY(heads[^1].First()) : GetY(heads[0].First());
                AddBar(system, stemX, Math.Min(start, stemEnd), stemX + STEM_THICKNESS, Math.Max(start, stemEnd));
                if (hasFlag)
                {
                    int kind = GetPower(symbol.Value) - 3;
                    AddGlyph(system, (char) ((isFeet ? FLAG_8_DOWN : FLAG_8_UP) + kind * 2), stemX, stemEnd);
                }
            }

            AddMarks(system, symbol, isFeet, x, stemEnd);
        }

        private static void AddMarks(DrumNotationSystem system, DrumNotationSymbol symbol, bool isFeet, float x, float stemEnd)
        {
            float middle = GetStemX(x, isFeet) + STEM_THICKNESS / 2;
            if (isFeet)
            {
                if (symbol.Notes.Any(i => i.IsAccent))
                {
                    AddGlyph(system, ACCENT_BELOW, x, stemEnd - 0.4f, symbol.IsApproximate);
                }
                return;
            }

            float y = stemEnd + 0.4f;
            if (symbol.Notes.Any(i => i.IsOpenHiHat))
            {
                AddGlyph(system, OPEN, middle - 0.4f, y, symbol.IsApproximate);
                y += 1.1f;
            }
            else if (symbol.Notes.Any(i => i.IsClosedHiHat))
            {
                AddGlyph(system, CLOSED, middle - 0.55f, y, symbol.IsApproximate);
                y += 1.3f;
            }

            if (symbol.Notes.Any(i => i.IsAccent))
            {
                AddGlyph(system, ACCENT_ABOVE, middle - 0.68f, y, symbol.IsApproximate);
            }
        }

        private static float GetMarkHeight(DrumNotationSymbol symbol)
        {
            return (symbol.Notes.Any(i => i.IsOpenHiHat || i.IsClosedHiHat) ? 1.3f : 0f) +
                (symbol.Notes.Any(i => i.IsAccent) ? 1.3f : 0f);
        }

        private static void AddBeams(DrumNotationSystem system, List<DrumNotationSymbol> notes, bool isFeet, float beamY)
        {
            int levels = notes.Max(GetBeamCount);
            for (int level = 0; level < levels; level++)
            {
                float top = isFeet
                    ? beamY + level * BEAM_DISTANCE + BEAM_THICKNESS
                    : beamY - level * BEAM_DISTANCE;
                for (int i = 0; i < notes.Count; i++)
                {
                    if (GetBeamCount(notes[i]) <= level)
                    {
                        continue;
                    }

                    float left = GetStemX(system.GetColumnX(notes[i].Tick), isFeet);
                    if (i + 1 < notes.Count && GetBeamCount(notes[i + 1]) > level)
                    {
                        float right = GetStemX(system.GetColumnX(notes[i + 1].Tick), isFeet) + STEM_THICKNESS;
                        AddBar(system, left, top - BEAM_THICKNESS, right, top);
                    }
                    else if (i == 0)
                    {
                        AddBar(system, left, top - BEAM_THICKNESS, left + HEAD_WIDTH, top);
                    }
                    else if (GetBeamCount(notes[i - 1]) <= level)
                    {
                        AddBar(system, left + STEM_THICKNESS - HEAD_WIDTH, top - BEAM_THICKNESS, left + STEM_THICKNESS, top);
                    }
                }
            }

            static int GetBeamCount(DrumNotationSymbol symbol) => GetPower(symbol.Value) - 2;
        }

        private static char GetHead(DrumNote note, uint value)
        {
            bool isCymbal = note.Pad >= (int) FourLaneDrumPad.YellowCymbal;
            return value switch
            {
                1 => isCymbal ? HEAD_X_WHOLE : HEAD_WHOLE,
                2 => isCymbal ? HEAD_X_HALF : HEAD_HALF,
                _ => isCymbal ? HEAD_X_BLACK : HEAD_BLACK,
            };
        }

        private static float GetStemX(float x, bool isFeet)
        {
            return isFeet ? x : x + HEAD_WIDTH - STEM_THICKNESS;
        }

        private static float GetY(DrumNote note)
        {
            return DrumNotation.GetStaffPosition((FourLaneDrumPad) note.Pad) / 2f;
        }

        /// <summary>How many times a whole note is halved to get this value.</summary>
        private static int GetPower(uint value)
        {
            int power = 0;
            while (value > 1)
            {
                value /= 2;
                power++;
            }

            return power;
        }

        private static void AddGlyph(DrumNotationSystem system, char character, float x, float y, bool isApproximate = false)
        {
            system.GlyphList.Add(new DrumNotationGlyph(character, x, y, isApproximate));
        }

        private static void AddBar(DrumNotationSystem system, float left, float bottom, float right, float top)
        {
            system.BarList.Add(new DrumNotationBar(left, bottom, right, top));
        }
    }
}
