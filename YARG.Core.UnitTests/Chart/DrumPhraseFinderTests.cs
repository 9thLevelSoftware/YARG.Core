using NUnit.Framework;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.Chart;

public class DrumPhraseFinderTests
{
    private const uint RESOLUTION = 480;

    // One character for each sixteenth note. A letter is a pad, or two at once in upper case.
    //   k kick, s snare, y/b/g toms, h hi-hat, c crash, r ride, H hi-hat and kick, S hi-hat and snare, C crash and kick
    private const string GROOVE  = "H.h.S.h.H.h.S.h.";
    private const string GROOVE2 = "R.r.S.r.r.R.S.r.";
    private const string CRASH   = "C.h.S.h.H.h.S.h.";
    private const string BEAT_FILL = "H.h.S.h.H.h.ssyy";
    private const string HALF_FILL = "H.h.S.h.ssssyybb";
    private const string LONG_FILL = "ssssyyyybbbbgggg";

    private static List<DrumPhrase> Find(uint numerator, uint denominator, params string[] measures)
    {
        var notes = new List<DrumNote>();
        uint tick = 0;
        foreach (char c in string.Concat(measures))
        {
            var pads = c switch
            {
                'k' => new[] { FourLaneDrumPad.Kick },
                's' => new[] { FourLaneDrumPad.RedDrum },
                'y' => new[] { FourLaneDrumPad.YellowDrum },
                'b' => new[] { FourLaneDrumPad.BlueDrum },
                'g' => new[] { FourLaneDrumPad.GreenDrum },
                'h' => new[] { FourLaneDrumPad.YellowCymbal },
                'r' => new[] { FourLaneDrumPad.BlueCymbal },
                'H' => new[] { FourLaneDrumPad.YellowCymbal, FourLaneDrumPad.Kick },
                'R' => new[] { FourLaneDrumPad.BlueCymbal, FourLaneDrumPad.Kick },
                'S' => new[] { FourLaneDrumPad.YellowCymbal, FourLaneDrumPad.RedDrum },
                'C' => new[] { FourLaneDrumPad.GreenCymbal, FourLaneDrumPad.Kick },
                _ => Array.Empty<FourLaneDrumPad>(),
            };

            DrumNote? chord = null;
            foreach (var pad in pads)
            {
                var note = new DrumNote(pad, DrumNoteType.Neutral, DrumNoteFlags.None, NoteFlags.None, tick / 960.0, tick);
                if (chord is null)
                {
                    chord = note;
                    notes.Add(note);
                }
                else
                {
                    chord.AddChildNote(note);
                }
            }

            tick += RESOLUTION / 4;
        }

        var syncTrack = new SyncTrack(RESOLUTION);
        syncTrack.Tempos.Add(new TempoChange(120, 0, 0));
        syncTrack.TimeSignatures.Add(new TimeSignatureChange(numerator, denominator, 0, 0, 0, 0, 0, 0));
        return DrumPhraseFinder.Find(new(Instrument.ProDrums, Difficulty.Expert, notes, new(), new()), syncTrack);
    }

    private static List<DrumPhrase> Find(params string[] measures) => Find(4, 4, measures);

    private static (DrumPhraseType, uint, uint, int) Describe(DrumPhrase phrase)
    {
        return (phrase.Type, phrase.Tick / RESOLUTION, phrase.TickEnd / RESOLUTION, phrase.Count);
    }

    [Test]
    public void EmptyChart_HasNoPhrases()
    {
        Assert.That(Find(), Is.Empty);
    }

    [Test]
    public void RepeatedMeasure_IsOneGroove()
    {
        var phrases = Find(CRASH, GROOVE, GROOVE, GROOVE, GROOVE, GROOVE);
        Assert.That(phrases.Select(Describe), Is.EqualTo(new[] { (DrumPhraseType.Groove, 4u, 20u, 6) }));
    }

    [TestCase(BEAT_FILL, 15u)]
    [TestCase(HALF_FILL, 14u)]
    [TestCase(LONG_FILL, 12u)]
    public void Fill_StartsWhereTheGrooveStops(string fill, uint start)
    {
        var phrase = Find(GROOVE, GROOVE, GROOVE, fill, CRASH, GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(Describe(phrase), Is.EqualTo((DrumPhraseType.Fill, start, 16u, 1)));
        // With the measure before, and the first beat after
        Assert.That(phrase.PracticeTick, Is.EqualTo(8 * RESOLUTION));
        Assert.That(phrase.PracticeTickEnd, Is.EqualTo(17 * RESOLUTION));
    }

    [Test]
    public void Fill_CanTakeTwoMeasures()
    {
        var phrase = Find(GROOVE, GROOVE, GROOVE, GROOVE, HALF_FILL, LONG_FILL, CRASH, GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(Describe(phrase), Is.EqualTo((DrumPhraseType.Fill, 18u, 24u, 1)));
    }

    [Test]
    public void SameFill_IsCountedOnce()
    {
        var phrases = Find(GROOVE, GROOVE, GROOVE, LONG_FILL, GROOVE, GROOVE, GROOVE, HALF_FILL,
            GROOVE, GROOVE, GROOVE, LONG_FILL, GROOVE, GROOVE, GROOVE, LONG_FILL, GROOVE, GROOVE, GROOVE, LONG_FILL, GROOVE);
        var fills = phrases.Where(i => i.Type == DrumPhraseType.Fill).ToList();
        Assert.That(fills.Select(i => i.Count), Is.EqualTo(new[] { 4, 1 }));
        Assert.That(phrases.Count(i => i.Type == DrumPhraseType.Groove), Is.EqualTo(1));
    }

    [Test]
    public void NewGroove_IsNotAFill()
    {
        var phrases = Find(GROOVE, GROOVE, GROOVE, GROOVE, GROOVE2, GROOVE2, GROOVE2, GROOVE2);
        Assert.That(phrases.Select(Describe), Is.EqualTo(new[]
        {
            (DrumPhraseType.Groove, 0u, 16u, 4),
            (DrumPhraseType.Groove, 16u, 32u, 4),
        }));
    }

    [Test]
    public void Break_IsNotAFill()
    {
        Assert.That(Find(GROOVE, GROOVE, GROOVE, GROOVE, "C...............", GROOVE).All(i => i.Type == DrumPhraseType.Groove));
    }

    [Test]
    public void Fill_IsFoundAfterAVariation()
    {
        const string VARIATION = "rrsrrrsrkrkrsrrr";
        var phrase = Find(GROOVE, GROOVE, GROOVE, GROOVE, VARIATION, LONG_FILL, GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(Describe(phrase), Is.EqualTo((DrumPhraseType.Fill, 20u, 24u, 1)));
    }

    [Test]
    public void Fill_IsFoundWithoutAGroove()
    {
        var phrase = Find(GROOVE, GROOVE2, LONG_FILL, CRASH).Single();
        Assert.That(Describe(phrase), Is.EqualTo((DrumPhraseType.Fill, 8u, 12u, 1)));
    }

    [Test]
    public void ExtraKicks_DontStartAFill()
    {
        var phrase = Find(GROOVE, GROOVE, GROOVE, GROOVE, "H.h.S.hkHkhkssyy", GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(phrase.Tick, Is.EqualTo(19 * RESOLUTION));
    }

    [Test]
    public void TomPatternThatGoesOn_IsNotAFill()
    {
        const string TOMS = "g.g.s.g.g.g.s.g.";
        Assert.That(Find(GROOVE, GROOVE, GROOVE, GROOVE, TOMS, TOMS, GROOVE).All(i => i.Type == DrumPhraseType.Groove));
    }

    [Test]
    public void CompoundTime_HasLongBeats()
    {
        const string SIX = "H.h.h.S.h.h.";
        var phrase = Find(6, 8, SIX, SIX, SIX, SIX, "H.h.h.ssyybb", SIX).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(phrase.TickEnd - phrase.Tick, Is.EqualTo(RESOLUTION * 3 / 2));
    }

    [Test]
    public void FasterFill_IsHarder()
    {
        var slow = Find(GROOVE, GROOVE, GROOVE, GROOVE, "s.s.y.y.b.b.g.g.", GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        var fast = Find(GROOVE, GROOVE, GROOVE, GROOVE, LONG_FILL, GROOVE).Single(i => i.Type == DrumPhraseType.Fill);
        Assert.That(fast.Difficulty, Is.GreaterThan(slow.Difficulty));
    }
}
