using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    public enum DrumHand
    {
        /// <summary>A foot, or up to the player.</summary>
        None,
        Right,
        Left,
    }

    /// <summary>
    /// One note of an exercise, along with any grace notes right before it.
    /// </summary>
    public readonly struct DrumStroke
    {
        public readonly uint Tick;
        public readonly FourLaneDrumPad Pad;
        public readonly DrumNoteType Type;
        public readonly DrumHand Hand;
        /// <summary>The hands of the grace notes, one for each: none, one for a flam, or two for a drag.</summary>
        public readonly IReadOnlyList<DrumHand> Graces;
        /// <summary>Whether the stick is pressed into the head, so that it bounces many times.</summary>
        public readonly bool IsBuzz;
        public readonly bool IsOpenHiHat;

        public DrumStroke(uint tick, FourLaneDrumPad pad, DrumNoteType type, DrumHand hand = DrumHand.None,
            IReadOnlyList<DrumHand>? graces = null, bool isBuzz = false, bool isOpenHiHat = false)
        {
            Tick = tick;
            Pad = pad;
            Type = type;
            Hand = hand;
            Graces = graces ?? Array.Empty<DrumHand>();
            IsBuzz = isBuzz;
            IsOpenHiHat = isOpenHiHat;
        }
    }

    /// <summary>
    /// A short pattern to practice at different tempos.
    /// </summary>
    public class DrumExercise
    {
        public const uint RESOLUTION = 480;

        /// <summary>Identifies the exercise in the player's progress and in the language files.</summary>
        public string Id { get; }

        /// <summary>The tempo to begin at, in beats per minute.</summary>
        public int StartTempo { get; }
        /// <summary>The tempo at which the exercise is learned.</summary>
        public int GoalTempo { get; }

        public uint Numerator { get; }
        public uint Denominator { get; }

        /// <summary>In order of time.</summary>
        public IReadOnlyList<DrumStroke> Strokes { get; }
        public uint TickEnd { get; }

        private bool IsCompound => Denominator == 8;
        /// <summary>The length of what the tempo counts: a quarter note, or a dotted quarter note in 6/8.</summary>
        public uint BeatTicks => IsCompound ? RESOLUTION * 3 / 2 : RESOLUTION;
        public uint MeasureTicks => RESOLUTION * 4 / Denominator * Numerator;

        /// <summary>
        /// Whether it is all on one drum, so that it can just as well be played on any other.
        /// </summary>
        public bool IsForAnyPad { get; }
        public bool HasDynamics { get; }
        public bool HasBuzz { get; }

        internal DrumExercise(string id, int startTempo, int goalTempo, uint numerator, uint denominator,
            IEnumerable<DrumStroke> strokes, uint tickEnd)
        {
            Id = id;
            StartTempo = startTempo;
            GoalTempo = goalTempo;
            Numerator = numerator;
            Denominator = denominator;
            Strokes = strokes.OrderBy(i => i.Tick).ThenBy(i => i.Pad).ToList();
            TickEnd = tickEnd;
            IsForAnyPad = Strokes.All(i => i.Pad == FourLaneDrumPad.RedDrum);
            HasDynamics = Strokes.Any(i => i.Type != DrumNoteType.Neutral);
            HasBuzz = Strokes.Any(i => i.IsBuzz);
        }

        /// <summary>When a tick is, in seconds from the start of the exercise.</summary>
        public double GetTime(double tick, double tempo) => tick / BeatTicks * 60 / tempo;
        public double GetTick(double time, double tempo) => time * tempo / 60 * BeatTicks;

        public SyncTrack CreateSyncTrack(double tempo)
        {
            var syncTrack = new SyncTrack(RESOLUTION);
            syncTrack.Tempos.Add(new TempoChange((float) (tempo * BeatTicks / RESOLUTION), 0, 0));
            syncTrack.TimeSignatures.Add(new TimeSignatureChange(Numerator, Denominator, 0, 0, 0, 0, 0, 0));
            return syncTrack;
        }

        /// <summary>
        /// Creates a chart of the exercise, without grace notes since charts have no place for them.
        /// </summary>
        public InstrumentDifficulty<DrumNote> CreateChart(double tempo)
        {
            var notes = new List<DrumNote>();
            foreach (var stroke in Strokes)
            {
                var note = new DrumNote(stroke.Pad, stroke.Type,
                    stroke.IsOpenHiHat ? DrumNoteFlags.OpenHiHat : DrumNoteFlags.None, NoteFlags.None,
                    GetTime(stroke.Tick, tempo), stroke.Tick);
                if (notes.Count > 0 && notes[^1].Tick == stroke.Tick)
                {
                    notes[^1].AddChildNote(note);
                }
                else
                {
                    notes.Add(note);
                }
            }

            return new InstrumentDifficulty<DrumNote>(Instrument.ProDrums, Difficulty.Expert, notes, new(), new());
        }

        /// <summary>
        /// Gets what to write below the notes: which hand plays them, and their grace notes.
        /// </summary>
        public IReadOnlyDictionary<uint, DrumStroke> GetStickings()
        {
            return Strokes.Where(i => i.Hand != DrumHand.None).ToDictionary(i => i.Tick);
        }

        public override string ToString() => Id;

        /// <summary>
        /// Reads an exercise that is written as a row of strokes.
        /// </summary>
        /// <remarks>
        /// <c>R</c> and <c>L</c> are strokes, and <c>r</c> and <c>l</c> grace notes for the stroke after them.
        /// <c>-</c> is a rest. <c>></c> before a stroke accents it, <c>~</c> makes it a ghost note, and <c>*</c> after
        /// it a buzz. <c>/16</c> sets the length of what follows to a 16th note; triplets are 12 and 24.
        /// <c>@1</c> moves both hands to a pad, and <c>@HS</c> the right hand to one and the left hand to another.
        /// <c>|</c> must be at the end of a measure. Other lines are parts for the feet, as in <see cref="ParseGrid"/>.
        /// </remarks>
        internal static DrumExercise ParseStrokes(string id, int startTempo, int goalTempo, int repeats, string text,
            string? feet = null, uint numerator = 4, uint denominator = 4)
        {
            uint measureTicks = RESOLUTION * 4 / denominator * numerator;
            var strokes = new List<DrumStroke>();
            var graces = new List<DrumHand>();
            var type = DrumNoteType.Neutral;
            var (right, left) = ('S', 'S');
            uint length = 0;
            uint tick = 0;
            for (int i = 0; i < text.Length; i++)
            {
                switch (text[i])
                {
                    case ' ':
                        break;
                    case '|':
                        if (tick % measureTicks != 0)
                        {
                            throw new FormatException($"A measure of {id} has the wrong length.");
                        }
                        break;
                    case '/':
                        int end = i + 1;
                        while (end < text.Length && char.IsDigit(text[end]))
                        {
                            end++;
                        }

                        length = RESOLUTION * 4 / uint.Parse(text.Substring(i + 1, end - i - 1));
                        i = end - 1;
                        break;
                    case '@':
                        right = left = text[++i];
                        if (i + 1 < text.Length && text[i + 1] != ' ')
                        {
                            left = text[++i];
                        }
                        break;
                    case '>':
                        type = DrumNoteType.Accent;
                        break;
                    case '~':
                        type = DrumNoteType.Ghost;
                        break;
                    case 'r':
                        graces.Add(DrumHand.Right);
                        break;
                    case 'l':
                        graces.Add(DrumHand.Left);
                        break;
                    case '-':
                        tick += length;
                        break;
                    case 'R':
                    case 'L':
                        var hand = text[i] == 'R' ? DrumHand.Right : DrumHand.Left;
                        bool isBuzz = i + 1 < text.Length && text[i + 1] == '*';
                        if (isBuzz)
                        {
                            i++;
                        }

                        var (pad, isOpen) = ParsePad(hand == DrumHand.Right ? right : left);
                        strokes.Add(new DrumStroke(tick, pad, type, hand, graces.ToArray(), isBuzz, isOpen));
                        graces.Clear();
                        type = DrumNoteType.Neutral;
                        tick += length;
                        break;
                    default:
                        throw new FormatException($"Unknown character {text[i]} in {id}.");
                }
            }

            if (feet != null)
            {
                ParseLine(strokes, id, feet, tick, measureTicks);
            }

            return Create(id, startTempo, goalTempo, repeats, strokes, tick, measureTicks, numerator, denominator);
        }

        /// <summary>
        /// Reads an exercise that has a line of evenly spaced steps for each pad, such as <c>S ----x-------x---</c>.
        /// </summary>
        /// <remarks>
        /// <c>x</c> is a note, <c>X</c> an accent, <c>g</c> a ghost note, <c>o</c> an open hi-hat, and <c>-</c>
        /// nothing. <c>|</c> separates measures. Lines with fewer measures than the longest are repeated.
        /// </remarks>
        internal static DrumExercise ParseGrid(string id, int startTempo, int goalTempo, int repeats, string[] lines,
            uint numerator = 4, uint denominator = 4)
        {
            uint measureTicks = RESOLUTION * 4 / denominator * numerator;
            uint tickEnd = measureTicks * (uint) lines.Max(i => i.Count(j => j == '|') + 1);
            var strokes = new List<DrumStroke>();
            foreach (string line in lines)
            {
                ParseLine(strokes, id, line, tickEnd, measureTicks);
            }

            return Create(id, startTempo, goalTempo, repeats, strokes, tickEnd, measureTicks, numerator, denominator);
        }

        private static void ParseLine(List<DrumStroke> strokes, string id, string line, uint tickEnd, uint measureTicks)
        {
            var (pad, _) = ParsePad(line[0]);
            string[] measures = line.Substring(2).Split('|');
            for (uint measure = 0; measure * measureTicks < tickEnd; measure++)
            {
                string steps = measures[measure % measures.Length].Trim();
                if (measureTicks % steps.Length != 0)
                {
                    throw new FormatException($"A measure of {id} has the wrong length.");
                }

                for (int i = 0; i < steps.Length; i++)
                {
                    if (steps[i] == '-')
                    {
                        continue;
                    }

                    var type = steps[i] switch
                    {
                        'x' or 'o' => DrumNoteType.Neutral,
                        'X'        => DrumNoteType.Accent,
                        'g'        => DrumNoteType.Ghost,
                        _          => throw new FormatException($"Unknown character {steps[i]} in {id}."),
                    };
                    uint tick = measure * measureTicks + (uint) i * measureTicks / (uint) steps.Length;
                    strokes.Add(new DrumStroke(tick, pad, type, isOpenHiHat: steps[i] == 'o'));
                }
            }
        }

        private static DrumExercise Create(string id, int startTempo, int goalTempo, int repeats,
            List<DrumStroke> strokes, uint length, uint measureTicks, uint numerator, uint denominator)
        {
            if (length == 0 || length % measureTicks != 0)
            {
                throw new FormatException($"{id} doesn't end with its last measure.");
            }

            var all = Enumerable.Range(0, repeats).SelectMany(i => strokes.Select(j => new DrumStroke(
                j.Tick + (uint) i * length, j.Pad, j.Type, j.Hand, j.Graces, j.IsBuzz, j.IsOpenHiHat)));
            return new DrumExercise(id, startTempo, goalTempo, numerator, denominator, all, length * (uint) repeats);
        }

        private static (FourLaneDrumPad Pad, bool IsOpenHiHat) ParsePad(char pad) => pad switch
        {
            'K' => (FourLaneDrumPad.Kick, false),
            'S' => (FourLaneDrumPad.RedDrum, false),
            'H' => (FourLaneDrumPad.YellowCymbal, false),
            'O' => (FourLaneDrumPad.YellowCymbal, true),
            'D' => (FourLaneDrumPad.BlueCymbal, false),
            'C' => (FourLaneDrumPad.GreenCymbal, false),
            '1' => (FourLaneDrumPad.YellowDrum, false),
            '2' => (FourLaneDrumPad.BlueDrum, false),
            '3' => (FourLaneDrumPad.GreenDrum, false),
            _   => throw new FormatException($"Unknown pad {pad}."),
        };
    }
}
