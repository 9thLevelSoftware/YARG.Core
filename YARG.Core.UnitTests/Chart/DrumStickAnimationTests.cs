using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.Chart;

public class DrumStickAnimationTests
{
    private const double FRAME = 1 / 120.0;

    private static IEnumerable<DrumExercise> Exercises => DrumLessonPlan.Exercises;

    private static DrumExercise Find(string id) => Exercises.Single(i => i.Id == id);

    private static string GetHands(string id, int count) => string.Concat(
        DrumStickAnimation.GetHands(Find(id)).Take(count).Select(i => i.Hand == DrumHand.Right ? 'R' : 'L'));

    [TestCaseSource(nameof(Exercises))]
    public void Sticks_HitEveryNoteOnTime(DrumExercise exercise)
    {
        var animation = new DrumStickAnimation(exercise, exercise.GoalTempo);
        foreach (var (stroke, hand) in DrumStickAnimation.GetHands(exercise))
        {
            // All notes of a pad are hit at the same place, apart from the distance between the hands
            double time = exercise.GetTime(stroke.Tick, exercise.GoalTempo);
            var first = DrumStickAnimation.GetHands(exercise).First(i => i.Stroke.Pad == stroke.Pad);
            var expected = animation.GetStick(first.Hand, exercise.GetTime(first.Stroke.Tick, exercise.GoalTempo)).Tip;
            var tip = animation.GetStick(hand, time).Tip;
            float gap = hand == first.Hand ? 0f : 0.07f;
            Assert.That(Math.Abs(tip.X - expected.X), Is.EqualTo(gap).Within(0.001), $"{stroke.Tick}");
            Assert.That(tip.Y, Is.EqualTo(expected.Y).Within(0.001), $"{stroke.Tick}");
            Assert.That(tip.Z, Is.EqualTo(expected.Z).Within(0.001), $"{stroke.Tick}");

            // It comes from above
            Assert.That(animation.GetStick(hand, time - 0.008).Tip.Z, Is.GreaterThan(tip.Z), $"{stroke.Tick}");
        }
    }

    [TestCaseSource(nameof(Exercises))]
    public void Sticks_NeverJump(DrumExercise exercise)
    {
        // Faster than any drummer would have to move for these exercises
        const float MAX_SPEED = 12f;

        foreach (int tempo in new[] { exercise.StartTempo, exercise.GoalTempo })
        {
            var animation = new DrumStickAnimation(exercise, tempo);
            foreach (var hand in new[] { DrumHand.Right, DrumHand.Left })
            {
                var last = animation.GetStick(hand, -3);
                for (double time = -3 + FRAME; time < exercise.GetTime(exercise.TickEnd, tempo) + 1; time += FRAME)
                {
                    var pose = animation.GetStick(hand, time);
                    Assert.That(Vector3.Distance(pose.Tip, last.Tip) / FRAME, Is.LessThan(MAX_SPEED), $"{hand} at {time}");
                    Assert.That(Vector3.Distance(pose.Butt, last.Butt) / FRAME, Is.LessThan(MAX_SPEED), $"{hand} at {time}");
                    Assert.That(Vector3.Distance(pose.Tip, pose.Butt),
                        Is.EqualTo(DrumStickAnimation.STICK_LENGTH).Within(0.001), $"{hand} at {time}");
                    last = pose;
                }
            }
        }
    }

    [Test]
    public void Sticks_StartHigherForLouderNotes()
    {
        var exercise = Find("AccentsAndTaps");
        var animation = new DrumStickAnimation(exercise, 60);
        float surface = animation.GetStick(DrumHand.Right, 0).Tip.Z;
        float beforeAccent = animation.GetStick(DrumHand.Right, exercise.GetTime(4 * 240, 60) - 0.09).Tip.Z - surface;
        float beforeTap = animation.GetStick(DrumHand.Right, exercise.GetTime(240, 60) - 0.09).Tip.Z - surface;
        Assert.That(beforeAccent, Is.EqualTo(0.3).Within(0.01));
        Assert.That(beforeTap, Is.EqualTo(0.15).Within(0.01));
    }

    [Test]
    public void Hands_AreFoundForGrooves()
    {
        Assert.That(GetHands("RockBeat", 10), Is.EqualTo("RRLRRRRLRR"));
        Assert.That(GetHands("SingleParadiddle", 8), Is.EqualTo("RLRRLRLL"));

        // Three measures of a groove, and then a fill
        string fill = GetHands("SixteenthNoteFill", 46);
        Assert.That(fill.Substring(30), Is.EqualTo("RLRLRLRLRLRLRLRL"));
        Assert.That(GetHands("QuarterNoteFill", 34).Substring(30), Is.EqualTo("RRRR"));

        // No hand has two notes at once
        foreach (var exercise in Exercises)
        {
            Assert.That(DrumStickAnimation.GetHands(exercise).Select(i => (i.Stroke.Tick, i.Hand)), Is.Unique, exercise.Id);
        }
    }

    [Test]
    public void Feet_FollowTheNotes()
    {
        var exercise = Find("DiscoBeat");
        var animation = new DrumStickAnimation(exercise, 60);
        Assert.That(animation.GetBeater(0), Is.EqualTo(1).Within(0.001));
        Assert.That(animation.GetBeater(0.5), Is.Zero);
        Assert.That(animation.GetBeater(1), Is.EqualTo(1).Within(0.001));
        Assert.That(animation.GetBeater(-1), Is.Zero);

        Assert.That(animation.GetHiHatOpening(0), Is.Zero);
        Assert.That(animation.GetHiHatOpening(0.5), Is.EqualTo(1).Within(0.001));
        Assert.That(animation.GetHiHatOpening(0.8), Is.EqualTo(1).Within(0.001));
        Assert.That(animation.GetHiHatOpening(1), Is.Zero.Within(0.001));

        Assert.That(animation.GetFlash(FourLaneDrumPad.Kick, -0.1, out _), Is.Zero);
        Assert.That(animation.GetFlash(FourLaneDrumPad.Kick, 0, out _), Is.GreaterThan(0.5));
        Assert.That(animation.GetFlash(FourLaneDrumPad.Kick, 0.5, out _), Is.Zero);
        Assert.That(animation.GetFlash(FourLaneDrumPad.BlueDrum, 0, out _), Is.Zero);
    }
}
