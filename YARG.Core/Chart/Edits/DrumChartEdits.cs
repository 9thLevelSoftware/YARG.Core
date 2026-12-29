using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace YARG.Core.Chart
{
    public enum HiHatState
    {
        /// <summary>The chart doesn't say.</summary>
        Unmarked,
        Open,
        Closed,
    }

    /// <summary>
    /// How a note is played. Applies to every difficulty that has the note.
    /// </summary>
    public class DrumDynamicsEdit
    {
        public uint Tick;

        [JsonConverter(typeof(StringEnumConverter))]
        public FourLaneDrumPad Pad;

        /// <summary>Null to keep what the chart has.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        [JsonConverter(typeof(StringEnumConverter))]
        public DrumNoteType? Type;

        /// <summary>Null to keep what the chart has. Only has an effect on the hi-hat.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        [JsonConverter(typeof(StringEnumConverter))]
        public HiHatState? HiHat;
    }

    /// <summary>
    /// A note that was added to or removed from one difficulty. Changes to Expert also apply to Expert+.
    /// </summary>
    public class DrumNoteEdit
    {
        [JsonConverter(typeof(StringEnumConverter))]
        public Difficulty Difficulty;

        public uint Tick;

        [JsonConverter(typeof(StringEnumConverter))]
        public FourLaneDrumPad Pad;

        public bool Removed;
    }

    /// <summary>
    /// A player's changes to a song's drum chart. They are kept apart from the song and applied to the loaded chart, so
    /// the song's own files, and the hash that identifies it, never change.
    /// </summary>
    /// <remarks>
    /// Pads are those of Pro Drums. Four-lane drums get the same changes on the matching pads; five-lane and Elite Drums
    /// are left as they are.
    /// </remarks>
    public class DrumChartEdits
    {
        public const int CURRENT_VERSION = 1;

        public int Version = CURRENT_VERSION;

        public List<DrumDynamicsEdit> Dynamics = new();
        public List<DrumNoteEdit> Notes = new();

        [JsonIgnore]
        public bool IsEmpty => Dynamics.Count == 0 && Notes.Count == 0;

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this, Formatting.Indented);
        }

        /// <exception cref="JsonException">The text isn't a set of edits this version can read.</exception>
        public static DrumChartEdits FromJson(string json)
        {
            var edits = JsonConvert.DeserializeObject<DrumChartEdits>(json);
            if (edits is null || edits.Version is < 1 or > CURRENT_VERSION || edits.Dynamics is null || edits.Notes is null ||
                edits.Dynamics.Any(i => i is null || !IsValidPad(i.Pad)) ||
                edits.Notes.Any(i => i is null || !IsValidPad(i.Pad)))
            {
                throw new JsonSerializationException("The drum chart edits are damaged or from a newer version.");
            }

            return edits;
        }

        /// <summary>
        /// Sets how a note is played. Values that are null keep their earlier setting.
        /// </summary>
        public void SetDynamics(uint tick, FourLaneDrumPad pad, DrumNoteType? type, HiHatState? hiHat = null)
        {
            var edit = Dynamics.Find(i => i.Tick == tick && i.Pad == pad);
            if (edit is null)
            {
                edit = new DrumDynamicsEdit { Tick = tick, Pad = pad };
                Dynamics.Add(edit);
            }

            edit.Type = type ?? edit.Type;
            edit.HiHat = hiHat ?? edit.HiHat;
        }

        public void AddNote(Difficulty difficulty, uint tick, FourLaneDrumPad pad)
        {
            SetNote(difficulty, tick, pad, removed: false);
        }

        public void RemoveNote(Difficulty difficulty, uint tick, FourLaneDrumPad pad)
        {
            SetNote(difficulty, tick, pad, removed: true);
        }

        private void SetNote(Difficulty difficulty, uint tick, FourLaneDrumPad pad, bool removed)
        {
            // Undoing an earlier change is kept as a change, since it's harmless if the chart already agrees
            Notes.RemoveAll(i => i.Difficulty == difficulty && i.Tick == tick && i.Pad == pad);
            Notes.Add(new DrumNoteEdit { Difficulty = difficulty, Tick = tick, Pad = pad, Removed = removed });
        }

        /// <summary>
        /// Changes the chart. Edits for notes the chart doesn't have are skipped.
        /// </summary>
        public void ApplyTo(SongChart chart)
        {
            ApplyTo(chart.ProDrums, chart.SyncTrack);
            ApplyTo(chart.FourLaneDrums, chart.SyncTrack, ToFourLane);
        }

        /// <summary>
        /// Changes a Pro Drums track on its own.
        /// </summary>
        public void ApplyTo(InstrumentTrack<DrumNote> proDrums, SyncTrack syncTrack)
        {
            ApplyTo(proDrums, syncTrack, pad => pad);
        }

        /// <summary>
        /// Finds unmarked snare notes that the song's drummer animation plays softly. Only some charts have these
        /// animations, but where they do, they mostly agree with ghost notes charted by hand.
        /// </summary>
        public static List<uint> FindSoftSnares(SongChart chart)
        {
            if (!chart.ProDrums.TryGetDifficulty(Difficulty.Expert, out var expert))
            {
                return new List<uint>();
            }

            var softTicks = chart.ProDrums.Animations.AnimationEvents
                .Where(i => i.Type is AnimationEvent.AnimationType.SnareLhSoft or AnimationEvent.AnimationType.SnareRhSoft)
                .Select(i => i.Tick)
                .ToHashSet();

            return expert.Notes
                .Where(i => softTicks.Contains(i.Tick))
                .Where(i => FindNote(i, (int) FourLaneDrumPad.RedDrum) is { IsNeutral: true })
                .Select(i => i.Tick)
                .ToList();
        }

        private void ApplyTo(InstrumentTrack<DrumNote> track, SyncTrack syncTrack, Func<FourLaneDrumPad, FourLaneDrumPad> getPad)
        {
            foreach (var difficulty in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard, Difficulty.Expert, Difficulty.ExpertPlus })
            {
                if (!track.TryGetDifficulty(difficulty, out var chart))
                {
                    continue;
                }

                var editedDifficulty = difficulty == Difficulty.ExpertPlus ? Difficulty.Expert : difficulty;
                foreach (var edit in Notes.Where(i => i.Difficulty == editedDifficulty))
                {
                    if (edit.Removed)
                    {
                        RemoveNote(chart, edit.Tick, getPad(edit.Pad));
                    }
                    else
                    {
                        AddNote(chart, syncTrack, edit.Tick, getPad(edit.Pad));
                    }
                }

                LinkNotes(chart.Notes);

                foreach (var edit in Dynamics)
                {
                    int index = FindTick(chart.Notes, edit.Tick);
                    if (index >= 0 && FindNote(chart.Notes[index], (int) getPad(edit.Pad)) is { } note)
                    {
                        ApplyDynamics(note, edit);
                    }
                }
            }
        }

        private static void ApplyDynamics(DrumNote note, DrumDynamicsEdit edit)
        {
            note.Type = edit.Type ?? note.Type;

            if (edit.HiHat is not { } hiHat || edit.Pad != FourLaneDrumPad.YellowCymbal)
            {
                return;
            }

            note.ClearFlag(DrumNoteFlags.OpenHiHat);
            note.ClearFlag(DrumNoteFlags.ClosedHiHat);
            if (hiHat != HiHatState.Unmarked)
            {
                note.ActivateFlag(hiHat == HiHatState.Open ? DrumNoteFlags.OpenHiHat : DrumNoteFlags.ClosedHiHat);
            }
        }

        private static void AddNote(InstrumentDifficulty<DrumNote> chart, SyncTrack syncTrack, uint tick, FourLaneDrumPad pad)
        {
            var notes = chart.Notes;
            int index = FindTick(notes, tick);
            if (index >= 0)
            {
                var chord = notes[index];
                if (FindNote(chord, (int) pad) is null)
                {
                    // Phrases and activations cover the whole chord, while lanes belong to a single pad
                    var flags = chord.Flags & ~LANE_FLAGS;
                    var drumFlags = chord.DrumFlags & DrumNoteFlags.StarPowerActivator;
                    chord.AddChildNote(new DrumNote(pad, DrumNoteType.Neutral, drumFlags, flags, chord.Time, tick,
                        drumStem: GetStem(pad)));
                }

                return;
            }

            index = ~index;
            var note = new DrumNote(pad, DrumNoteType.Neutral, DrumNoteFlags.None, NoteFlags.None,
                syncTrack.TickToTime(tick), tick, drumStem: GetStem(pad));
            foreach (var (type, inside, start, end) in PHRASE_FLAGS)
            {
                var phrase = chart.Phrases.Find(i => i.Type == type && i.Tick <= tick && tick < i.TickEnd);
                if (phrase is null)
                {
                    continue;
                }

                note.ActivateFlag(inside);

                // The phrase starts and ends at its outermost notes, which this may now be
                var previous = index > 0 && notes[index - 1].Tick >= phrase.Tick ? notes[index - 1] : null;
                var next = index < notes.Count && (notes[index].Flags & inside) != 0 && notes[index].Tick <= phrase.TickEnd
                    ? notes[index]
                    : null;
                if (previous is null)
                {
                    note.ActivateFlag(start);
                    ClearFlag(next, start);
                }

                if (next is null)
                {
                    note.ActivateFlag(end);
                    ClearFlag(previous, end);
                }
            }

            notes.Insert(index, note);
        }

        private static void RemoveNote(InstrumentDifficulty<DrumNote> chart, uint tick, FourLaneDrumPad pad)
        {
            var notes = chart.Notes;
            int index = FindTick(notes, tick);
            if (index < 0 || FindNote(notes[index], (int) pad) is null)
            {
                return;
            }

            var chord = notes[index];
            if (chord.IsChord)
            {
                DrumNote? remaining = null;
                foreach (var note in chord.AllNotes)
                {
                    if (note.Pad == (int) pad)
                    {
                        continue;
                    }

                    var copy = note.CloneWithoutChildNotes();
                    if (remaining is null)
                    {
                        remaining = copy;
                    }
                    else
                    {
                        remaining.AddChildNote(copy);
                    }
                }

                notes[index] = remaining!;
                return;
            }

            notes.RemoveAt(index);

            // The phrase now starts or ends at the note beside this one, unless this was its only note
            var previous = index > 0 ? notes[index - 1] : null;
            var next = index < notes.Count ? notes[index] : null;
            foreach (var (_, inside, start, end) in PHRASE_FLAGS.Append(LANE))
            {
                bool isStart = (chord.Flags & start) != 0;
                bool isEnd = (chord.Flags & end) != 0;
                if (isStart && !isEnd && next is not null && (next.Flags & inside) != 0)
                {
                    ActivateFlag(next, start);
                }
                else if (isEnd && !isStart && previous is not null && (previous.Flags & inside) != 0)
                {
                    ActivateFlag(previous, end);
                }
            }
        }

        private const NoteFlags LANE_FLAGS = NoteFlags.Tremolo | NoteFlags.Trill | NoteFlags.LaneStart | NoteFlags.LaneEnd;

        private static readonly (PhraseType Type, NoteFlags Inside, NoteFlags Start, NoteFlags End) LANE =
            (PhraseType.TremoloLane, NoteFlags.Tremolo | NoteFlags.Trill, NoteFlags.LaneStart, NoteFlags.LaneEnd);

        private static readonly (PhraseType Type, NoteFlags Inside, NoteFlags Start, NoteFlags End)[] PHRASE_FLAGS =
        {
            (PhraseType.StarPower, NoteFlags.StarPower, NoteFlags.StarPowerStart, NoteFlags.StarPowerEnd),
            (PhraseType.Solo, NoteFlags.Solo, NoteFlags.SoloStart, NoteFlags.SoloEnd),
        };

        private static void ActivateFlag(DrumNote chord, NoteFlags flag)
        {
            foreach (var note in chord.AllNotes)
            {
                note.ActivateFlag(flag);
            }
        }

        private static void ClearFlag(DrumNote? chord, NoteFlags flag)
        {
            if (chord is null)
            {
                return;
            }

            foreach (var note in chord.AllNotes)
            {
                note.ClearFlag(flag);
            }
        }

        private static void LinkNotes(List<DrumNote> notes)
        {
            for (int i = 0; i < notes.Count; i++)
            {
                foreach (var note in notes[i].AllNotes)
                {
                    note.PreviousNote = i > 0 ? notes[i - 1] : null;
                    note.NextNote = i + 1 < notes.Count ? notes[i + 1] : null;
                }
            }
        }

        /// <returns>The index of the chord at the tick, or the complement of where it would go.</returns>
        private static int FindTick(List<DrumNote> notes, uint tick)
        {
            int low = 0;
            int high = notes.Count - 1;
            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                if (notes[middle].Tick == tick)
                {
                    return middle;
                }

                if (notes[middle].Tick < tick)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return ~low;
        }

        private static DrumNote? FindNote(DrumNote chord, int pad)
        {
            foreach (var note in chord.AllNotes)
            {
                if (note.Pad == pad)
                {
                    return note;
                }
            }

            return null;
        }

        private static bool IsValidPad(FourLaneDrumPad pad)
        {
            return pad is >= FourLaneDrumPad.Kick and <= FourLaneDrumPad.GreenCymbal;
        }

        private static FourLaneDrumPad ToFourLane(FourLaneDrumPad pad)
        {
            return pad switch
            {
                FourLaneDrumPad.YellowCymbal => FourLaneDrumPad.YellowDrum,
                FourLaneDrumPad.BlueCymbal   => FourLaneDrumPad.BlueDrum,
                FourLaneDrumPad.GreenCymbal  => FourLaneDrumPad.GreenDrum,
                _                            => pad,
            };
        }

        private static DrumStem GetStem(FourLaneDrumPad pad)
        {
            return pad switch
            {
                FourLaneDrumPad.Kick    => DrumStem.Kick,
                FourLaneDrumPad.RedDrum => DrumStem.Snare,
                FourLaneDrumPad.YellowDrum or FourLaneDrumPad.BlueDrum or FourLaneDrumPad.GreenDrum => DrumStem.Toms,
                _ => DrumStem.Else,
            };
        }
    }
}
