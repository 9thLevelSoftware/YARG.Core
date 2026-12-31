using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.Chart;

public class DrumLessonTests
{
    private static IEnumerable<DrumExercise> Exercises => DrumLessonPlan.Exercises;

    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    private static DrumExercise Find(string id) => Exercises.Single(i => i.Id == id);

    [Test]
    public void Plan_HasEveryRudimentOnce()
    {
        Assert.That(Exercises.Select(i => i.Id), Is.Unique);
        Assert.That(Exercises.All(i => i.StartTempo < i.GoalTempo));

        // The 40 standard rudiments: 15 rolls, 4 paradiddles, 11 flams and 10 drags. Two exercises only prepare for them.
        int Count(string unit) => DrumLessonPlan.Units.Single(i => i.Id == unit).Exercises.Count;
        Assert.That(Count("Rolls") - 1, Is.EqualTo(15));
        Assert.That(Count("Paradiddles") - 1, Is.EqualTo(4));
        Assert.That(Count("Flams"), Is.EqualTo(11));
        Assert.That(Count("Drags"), Is.EqualTo(10));
    }

    // Written without the lengths of notes. Capital letters are notes, and small letters grace notes.
    [TestCase("SingleStrokeRoll", "RL")]
    [TestCase("SingleStrokeFour", "RLRL")]
    [TestCase("SingleStrokeSeven", "RLRLRLR LRLRLRL")]
    [TestCase("TripleStrokeRoll", "RRRLLL")]
    [TestCase("DoubleStrokeRoll", "RRLL")]
    [TestCase("FiveStrokeRoll", "RRLLR LLRRL")]
    [TestCase("SixStrokeRoll", "RLLRRL")]
    [TestCase("SevenStrokeRoll", "RRLLRRL")]
    [TestCase("NineStrokeRoll", "RRLLRRLLR LLRRLLRRL")]
    [TestCase("TenStrokeRoll", "RRLLRRLLRL")]
    [TestCase("ElevenStrokeRoll", "RRLLRRLLRRL LLRRLLRRLLR")]
    [TestCase("ThirteenStrokeRoll", "RRLLRRLLRRLLR LLRRLLRRLLRRL")]
    [TestCase("FifteenStrokeRoll", "RRLLRRLLRRLLRRL")]
    [TestCase("SeventeenStrokeRoll", "RRLLRRLLRRLLRRLLR LLRRLLRRLLRRLLRRL")]
    [TestCase("SingleParadiddle", "RLRR LRLL")]
    [TestCase("DoubleParadiddle", "RLRLRR LRLRLL")]
    [TestCase("TripleParadiddle", "RLRLRLRR LRLRLRLL")]
    [TestCase("ParadiddleDiddle", "RLRRLL")]
    [TestCase("Flam", "lR rL")]
    [TestCase("FlamAccent", "lRLR rLRL")]
    [TestCase("FlamTap", "lRR rLL")]
    [TestCase("Flamacue", "lRLRLlR rLRLRrL")]
    [TestCase("FlamParadiddle", "lRLRR rLRLL")]
    [TestCase("FlammedMill", "lRRLR rLLRL")]
    [TestCase("FlamParadiddleDiddle", "lRLRRLL rLRLLRR")]
    [TestCase("Pataflafla", "lRLRrL")]
    [TestCase("SwissArmyTriplet", "lRRL lRRL rLLR rLLR")]
    [TestCase("InvertedFlamTap", "lRL rLR")]
    [TestCase("FlamDrag", "lRLLR rLRRL")]
    [TestCase("Drag", "llR rrL")]
    [TestCase("SingleDragTap", "llRL rrLR")]
    [TestCase("DoubleDragTap", "llRllRL rrLrrLR")]
    [TestCase("LessonTwentyFive", "llRLR llRLR rrLRL rrLRL")]
    [TestCase("SingleDragadiddle", "RRLRR LLRLL")]
    [TestCase("DragParadiddleOne", "RllRLRR LrrLRLL")]
    [TestCase("DragParadiddleTwo", "RllRllRLRR LrrLrrLRLL")]
    [TestCase("SingleRatamacue", "llRLRL rrLRLR")]
    [TestCase("DoubleRatamacue", "llRllRLRL rrLrrLRLR")]
    [TestCase("TripleRatamacue", "llRllRllRLRL rrLrrLrrLRLR")]
    public void Rudiment_HasItsSticking(string id, string sticking)
    {
        string text = string.Concat(Find(id).Strokes.Select(i =>
            string.Concat(i.Graces.Select(j => j == DrumHand.Right ? 'r' : 'l')) + (i.Hand == DrumHand.Right ? 'R' : 'L')));
        sticking = sticking.Replace(" ", "");

        Assert.That(text.Length % sticking.Length, Is.Zero);
        Assert.That(text, Is.EqualTo(string.Concat(Enumerable.Repeat(sticking, text.Length / sticking.Length))));
    }

    [TestCaseSource(nameof(Exercises))]
    public void Exercise_IsWrittenExactly(DrumExercise exercise)
    {
        var measures = DrumNotation.Create(exercise.CreateChart(60), exercise.CreateSyncTrack(60), exercise.TickEnd - 1);

        Assert.That(measures, Has.Count.EqualTo(exercise.TickEnd / exercise.MeasureTicks));
        var symbols = measures.SelectMany(i => i.Hands.Concat(i.Feet)).ToList();
        Assert.That(symbols.Any(i => i.IsApproximate), Is.False);
        Assert.That(symbols.Sum(i => i.Notes.Count), Is.EqualTo(exercise.Strokes.Count));

        var layout = DrumNotationLayout.Create(measures, DrumExercise.RESOLUTION, 80, exercise.GetStickings());
        Assert.That(layout.Systems.Sum(i => i.Letters.Count),
            Is.EqualTo(exercise.Strokes.Where(i => i.Hand != DrumHand.None).Sum(i => 1 + i.Graces.Count)));
        foreach (var system in layout.Systems)
        {
            // Nothing overlaps, and the lowest signs are above the letters
            var letters = system.Letters.Select(i => i.X).OrderBy(i => i).ToList();
            Assert.That(letters.Zip(letters.Skip(1), (first, second) => second - first), Is.All.GreaterThan(1f));
            Assert.That(system.Bars.Min(i => i.Bottom), Is.GreaterThan(layout.LetterY));
        }
        Assert.That(layout.Bottom, Is.LessThan(layout.MarkY));
    }

    [TestCaseSource(nameof(Exercises))]
    public void Exercise_PlayedPerfectly_IsPassedAtEveryTempo(DrumExercise exercise)
    {
        for (int tempo = exercise.StartTempo; tempo <= exercise.GoalTempo; tempo += DrumLessonProgress.TEMPO_STEP)
        {
            var result = Play(exercise, tempo);
            Assert.That(result.Hits, Is.EqualTo(exercise.Strokes.Count));
            Assert.That(result.Extras, Is.Zero);
            Assert.That(result.GracesHit, Is.EqualTo(result.Graces));
            Assert.That(result.Dynamics, Is.Null.Or.EqualTo(1));
            Assert.That(result.Advice, Is.EqualTo(DrumLessonAdvice.None));
        }
    }

    [TestCaseSource(nameof(Exercises))]
    public void Exercise_PlayedByLearner_IsNotPassedByChance(DrumExercise exercise)
    {
        // Hits at the right number of random moments must not pass
        var random = new Random(3);
        double tempo = exercise.StartTempo;
        var grader = new DrumExerciseGrader(exercise, tempo);
        double length = exercise.GetTime(exercise.TickEnd, tempo);
        var times = exercise.Strokes.Select(i => (Time: random.NextDouble() * length, i.Pad)).OrderBy(i => i.Time);
        foreach (var (time, pad) in times)
        {
            grader.AddHit(time, pad, 0.5f, out _);
        }

        Assert.That(grader.GetResult().IsPassed, Is.False);
    }

    [Test]
    public void Grader_JudgesTiming()
    {
        var grader = new DrumExerciseGrader(Find("SteadyEighths"), 60);

        Assert.That(grader.AddHit(-0.01, FourLaneDrumPad.RedDrum, 0.5f, out var tick), Is.EqualTo(DrumHitJudgement.OnTime));
        Assert.That(tick, Is.Zero);
        Assert.That(grader.AddHit(0.45, FourLaneDrumPad.RedDrum, 0.5f, out _), Is.EqualTo(DrumHitJudgement.Early));
        Assert.That(grader.AddHit(0.47, FourLaneDrumPad.RedDrum, 0.5f, out tick), Is.EqualTo(DrumHitJudgement.Extra));
        Assert.That(tick, Is.Null);
        Assert.That(grader.AddHit(1.06, FourLaneDrumPad.GreenDrum, 0.5f, out tick), Is.EqualTo(DrumHitJudgement.Late));
        Assert.That(tick, Is.EqualTo(480));
        Assert.That(grader.GetMissed(1.7), Is.EqualTo(new uint[] { 720 }));
        Assert.That(grader.AddHit(100, FourLaneDrumPad.RedDrum, 0.5f, out _), Is.EqualTo(DrumHitJudgement.Ignored));
    }

    [Test]
    public void Grader_WrongPad_IsExtra()
    {
        var grader = new DrumExerciseGrader(Find("RockBeat"), 60);

        Assert.That(grader.AddHit(0, FourLaneDrumPad.GreenDrum, 0.5f, out _), Is.EqualTo(DrumHitJudgement.Extra));
        // Not every kit has cymbals
        Assert.That(grader.AddHit(0, FourLaneDrumPad.YellowDrum, 0.5f, out _), Is.EqualTo(DrumHitJudgement.OnTime));
        Assert.That(grader.AddHit(0, FourLaneDrumPad.Kick, 0.5f, out _), Is.EqualTo(DrumHitJudgement.OnTime));
    }

    [TestCase(nameof(DrumLessonAdvice.AlwaysLate), true)]
    [TestCase(nameof(DrumLessonAdvice.Loose), true)]
    [TestCase(nameof(DrumLessonAdvice.Uneven), false)]
    [TestCase(nameof(DrumLessonAdvice.Rushing), false)]
    [TestCase(nameof(DrumLessonAdvice.HandsApart), false)]
    [TestCase(nameof(DrumLessonAdvice.MissedNotes), false)]
    [TestCase(nameof(DrumLessonAdvice.ExtraHits), false)]
    [TestCase(nameof(DrumLessonAdvice.NothingPlayed), false)]
    [TestCase(nameof(DrumLessonAdvice.WeakLeft), true)]
    public void Grader_FindsWhatToWorkOn(string advice, bool isPassed)
    {
        var random = new Random(5);
        var exercise = Find("SingleStrokeRoll");
        double tempo = 80;
        double length = exercise.GetTime(exercise.TickEnd, tempo);
        var grader = new DrumExerciseGrader(exercise, tempo);
        for (int i = 0; i < exercise.Strokes.Count; i++)
        {
            var stroke = exercise.Strokes[i];
            double time = exercise.GetTime(stroke.Tick, tempo);
            bool isLeft = stroke.Hand == DrumHand.Left;
            double offset = advice switch
            {
                nameof(DrumLessonAdvice.AlwaysLate) => 0.03,
                nameof(DrumLessonAdvice.Loose)      => i % 3 == 0 ? 0.028 : -0.01,
                nameof(DrumLessonAdvice.Uneven)     => random.NextDouble() * 0.16 - 0.08,
                nameof(DrumLessonAdvice.Rushing)    => 0.06 - time / length * 0.14,
                nameof(DrumLessonAdvice.HandsApart) => isLeft ? 0.03 : -0.03,
                _                                   => 0,
            };
            if (advice == nameof(DrumLessonAdvice.NothingPlayed) || advice == nameof(DrumLessonAdvice.MissedNotes) && i % 5 == 0)
            {
                continue;
            }

            float velocity = advice == nameof(DrumLessonAdvice.WeakLeft) && isLeft ? 0.3f : 0.6f;
            grader.AddHit(time + offset, stroke.Pad, velocity, out _);
            if (advice == nameof(DrumLessonAdvice.ExtraHits) && i % 4 == 0)
            {
                grader.AddHit(time + offset + 0.02, stroke.Pad, velocity, out _);
            }
        }

        var result = grader.GetResult();
        Assert.That(result.Advice.ToString(), Is.EqualTo(advice));
        Assert.That(result.IsPassed, Is.EqualTo(isPassed));
    }

    [Test]
    public void Grader_Dynamics()
    {
        // All as loud as each other, but not exactly
        var result = Play(Find("AccentsAndTaps"), 60, _ => 0.6f, 0.03f);
        Assert.That(result.Advice, Is.EqualTo(DrumLessonAdvice.LouderAccents));
        Assert.That(result.IsPassed, Is.False);

        result = Play(Find("AccentsAndTaps"), 60);
        Assert.That(result.Dynamics, Is.EqualTo(1));

        // Other drums may be louder by themselves
        result = Play(Find("AccentsOnToms"), 60, _ => 0.6f, 0.03f);
        Assert.That(result.Dynamics, Is.Null);

        // Drums that don't tell how hard they are hit
        result = Play(Find("Shuffle"), 70, _ => 1f);
        Assert.That(result.Dynamics, Is.Null);
        Assert.That(result.IsPassed);
    }

    [Test]
    public void Grader_FlamWithoutGraces_IsPassed()
    {
        // Many drums don't notice two hits that close together
        var result = Play(Find("Flam"), 60, hasGraces: false);
        Assert.That(result.GracesHit, Is.Zero);
        Assert.That(result.Extras, Is.Zero);
        Assert.That(result.Advice, Is.EqualTo(DrumLessonAdvice.MissedGraces));
        Assert.That(result.IsPassed);
    }

    [TestCase("SteadyEighths", 60, 4)]
    [TestCase("WaltzBeat", 80, 3)]
    [TestCase("SixEightBeat", 50, 4)]
    public void Audio_IsAsLongAsTheExercise(string id, int tempo, int countIn)
    {
        var exercise = Find(id);
        Assert.That(DrumExerciseAudio.GetCountInBeats(exercise), Is.EqualTo(countIn));

        var wav = DrumExerciseAudio.CreateWav(exercise, tempo, hasDrums: true);
        double length = (wav.Length - 44) / 2 / 44100.0;
        double beats = countIn + exercise.TickEnd / exercise.BeatTicks;
        Assert.That(length, Is.EqualTo(beats * 60 / tempo + 1.5).Within(0.01));
        Assert.That(BitConverter.ToInt32(wav, 4), Is.EqualTo(wav.Length - 8));
        Assert.That(BitConverter.ToInt32(wav, 40), Is.EqualTo(wav.Length - 44));

        // The first click is at the very start, and there is silence before the second
        Assert.That(GetPeak(0, 0.03), Is.GreaterThan(1000));
        Assert.That(GetPeak(0.1, 0.15), Is.Zero);

        int GetPeak(double from, double to) => Enumerable.Range((int) (from * 44100), (int) ((to - from) * 44100))
            .Max(i => Math.Abs((int) BitConverter.ToInt16(wav, 44 + i * 2)));
    }

    [Test]
    public void Progress_ChangesTempo()
    {
        var progress = new DrumLessonProgress();
        var exercise = Find("SteadyEighths");
        Assert.That(progress.GetNext(Now), Is.EqualTo(exercise));
        Assert.That(progress.Get(exercise).Tempo, Is.EqualTo(60));

        Assert.That(progress.AddAttempt(exercise, true, Now), Is.EqualTo(DrumLessonStep.Faster));
        Assert.That(progress.AddAttempt(exercise, false, Now), Is.EqualTo(DrumLessonStep.Same));
        Assert.That(progress.AddAttempt(exercise, false, Now), Is.EqualTo(DrumLessonStep.Slower));
        Assert.That(progress.Get(exercise).Tempo, Is.EqualTo(60));
        Assert.That(progress.Get(exercise).BestTempo, Is.EqualTo(60));

        progress.ChangeTempo(exercise, 8);
        Assert.That(progress.IsLearned(exercise), Is.False);
        Assert.That(progress.AddAttempt(exercise, true, Now), Is.EqualTo(DrumLessonStep.Learned));
        Assert.That(progress.AddAttempt(exercise, true, Now), Is.EqualTo(DrumLessonStep.Faster));
        Assert.That(progress.GetNext(Now), Is.EqualTo(DrumLessonPlan.Exercises[1]));

        var loaded = DrumLessonProgress.FromJson(progress.ToJson());
        Assert.That(loaded.Get(exercise).BestTempo, Is.EqualTo(105));
        Assert.That(loaded.Get(exercise).Tempo, Is.EqualTo(110));
        Assert.That(loaded.Get(exercise).Attempts, Is.EqualTo(5));
    }

    [Test]
    public void Progress_ReviewsAreFurtherAndFurtherApart()
    {
        var progress = new DrumLessonProgress();
        var exercise = Find("SteadyEighths");
        progress.ChangeTempo(exercise, 8);
        progress.AddAttempt(exercise, true, Now);
        Assert.That(progress.IsReviewDue(exercise, Now.AddDays(1.9)), Is.False);
        Assert.That(progress.GetNext(Now.AddDays(1.9)), Is.EqualTo(DrumLessonPlan.Exercises[1]));
        Assert.That(progress.GetNext(Now.AddDays(2)), Is.EqualTo(exercise));

        // Too slow to count, and too soon to count
        var later = Now.AddDays(2);
        progress.ChangeTempo(exercise, -5);
        progress.AddAttempt(exercise, true, later);
        Assert.That(progress.IsReviewDue(exercise, later));
        progress.ChangeTempo(exercise, 5);
        progress.AddAttempt(exercise, true, later);
        progress.AddAttempt(exercise, true, later.AddHours(1));

        // Learned before there were reviews
        progress.Get(exercise).LastReview = null;
        Assert.That(progress.IsReviewDue(exercise, later));
        progress.Get(exercise).LastReview = later.AddHours(1);

        var loaded = DrumLessonProgress.FromJson(progress.ToJson());
        Assert.That(loaded.Get(exercise).Reviews, Is.EqualTo(1));
        Assert.That(loaded.IsReviewDue(exercise, later.AddDays(3.9)), Is.False);
        Assert.That(loaded.IsReviewDue(exercise, later.AddDays(4.1)));
    }

    [Test]
    public void Grader_FindsWeakestPad()
    {
        Assert.That(Play(Find("RockBeat"), 60).WeakestPad, Is.Null);
        Assert.That(Play(Find("Flam"), 60).WeakestPad, Is.Null);

        var exercise = Find("RockBeat");
        var missed = new DrumExerciseGrader(exercise, 60);
        var uneven = new DrumExerciseGrader(exercise, 60);
        int kicks = 0;
        foreach (var stroke in exercise.Strokes)
        {
            double time = exercise.GetTime(stroke.Tick, 60);
            bool isOff = stroke.Pad == FourLaneDrumPad.Kick && kicks++ % 2 == 0;
            uneven.AddHit(isOff ? time + 0.05 : time, stroke.Pad, 0.5f, out _);
            if (!isOff)
            {
                missed.AddHit(time, stroke.Pad, 0.5f, out _);
            }
        }

        Assert.That(missed.GetResult().WeakestPad, Is.EqualTo(FourLaneDrumPad.Kick));
        Assert.That(uneven.GetResult().WeakestPad, Is.EqualTo(FourLaneDrumPad.Kick));
    }

    [Test]
    public void Grader_AdviceNamesWeakestPad()
    {
        var exercise = Find("HalfTimeShuffle");
        var grader = new DrumExerciseGrader(exercise, 60);
        foreach (var stroke in exercise.Strokes)
        {
            float velocity = stroke.Type == DrumNoteType.Ghost ? 0.2f : 0.8f;
            double offset = stroke.Pad == FourLaneDrumPad.Kick ? 0.045 : 0;
            grader.AddHit(exercise.GetTime(stroke.Tick, 60) + offset, stroke.Pad, velocity, out _);
        }

        var result = grader.GetResult();
        Assert.That(result.IsPassed);
        Assert.That(result.WeakestPad, Is.EqualTo(FourLaneDrumPad.Kick));
        Assert.That(result.Advice, Is.EqualTo(DrumLessonAdvice.WeakPad));
    }

    [TestCase("{}")]
    [TestCase("{\"Version\":2,\"Exercises\":{}}")]
    [TestCase("{\"Version\":1,\"Exercises\":{\"Flam\":null}}")]
    [TestCase("")]
    public void Progress_Damaged_IsRejected(string json)
    {
        Assert.That(() => DrumLessonProgress.FromJson(json), Throws.InstanceOf<JsonException>());
    }

    private static DrumExerciseResult Play(DrumExercise exercise, double tempo, Func<DrumStroke, float>? getVelocity = null,
        float variation = 0f, bool hasGraces = true)
    {
        var random = new Random(7);
        getVelocity ??= stroke => stroke.Type switch
        {
            DrumNoteType.Accent => 0.9f,
            DrumNoteType.Ghost  => 0.2f,
            _                   => 0.55f,
        };

        var grader = new DrumExerciseGrader(exercise, tempo);
        var hits = new List<(double Time, FourLaneDrumPad Pad, float Velocity)>();
        foreach (var stroke in exercise.Strokes)
        {
            double time = exercise.GetTime(stroke.Tick, tempo);
            for (int i = 1; hasGraces && i <= stroke.Graces.Count; i++)
            {
                hits.Add((time - i * 0.03, stroke.Pad, 0.2f));
            }

            hits.Add((time, stroke.Pad, getVelocity(stroke) + (float) random.NextDouble() * variation));
        }

        foreach (var hit in hits.OrderBy(i => i.Time))
        {
            grader.AddHit(hit.Time, hit.Pad, hit.Velocity, out _);
        }

        return grader.GetResult();
    }
}
