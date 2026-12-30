using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace YARG.Core.Chart
{
    public enum DrumLessonStep
    {
        /// <summary>Try again at the same tempo.</summary>
        Same,
        Faster,
        Slower,
        /// <summary>The exercise was passed at its goal tempo for the first time.</summary>
        Learned,
    }

    /// <summary>
    /// How far the player is with one exercise.
    /// </summary>
    public class DrumExerciseProgress
    {
        /// <summary>The tempo to play at next.</summary>
        public int Tempo { get; set; }
        /// <summary>The highest tempo the exercise was passed at, or 0.</summary>
        public int BestTempo { get; set; }
        public int Attempts { get; set; }

        /// <summary>When the exercise was last passed at its goal tempo or faster, in UTC.</summary>
        public DateTime? LastReview { get; set; }
        /// <summary>How many times it was reviewed in time. The more, the longer until the next review.</summary>
        public int Reviews { get; set; }

        /// <summary>How many attempts in a row weren't good enough.</summary>
        [JsonIgnore]
        public int Failures { get; set; }
    }

    /// <summary>
    /// What the player has learned, and the tempo to go on with. Raises the tempo after good attempts, and lowers it
    /// when it's too fast.
    /// </summary>
    public class DrumLessonProgress
    {
        private const int VERSION = 1;

        public const int TEMPO_STEP = 5;
        public const int MIN_TEMPO = 30;
        public const int MAX_TEMPO = 240;

        private const int FAILURES_TO_SLOW_DOWN = 2;

        // The days until the first review, which double with every review up to a limit
        private const int FIRST_REVIEW_DAYS = 2;
        private const int MAX_REVIEW_DAYS = 64;

        [JsonProperty(Required = Required.Always)]
        public int Version { get; private set; } = VERSION;

        [JsonProperty(Required = Required.Always)]
        public Dictionary<string, DrumExerciseProgress> Exercises { get; private set; } = new();

        public DrumExerciseProgress Get(DrumExercise exercise)
        {
            if (!Exercises.TryGetValue(exercise.Id, out var progress))
            {
                progress = new DrumExerciseProgress { Tempo = exercise.StartTempo };
                Exercises.Add(exercise.Id, progress);
            }

            return progress;
        }

        public bool IsLearned(DrumExercise exercise)
        {
            return Exercises.TryGetValue(exercise.Id, out var progress) && progress.BestTempo >= exercise.GoalTempo;
        }

        /// <summary>
        /// Whether an exercise was learned long enough ago that it should be played again to keep it.
        /// </summary>
        public bool IsReviewDue(DrumExercise exercise, DateTime now)
        {
            // Progress from before there were reviews has no date
            return IsLearned(exercise) && (Exercises[exercise.Id] is not { LastReview: { } last } progress ||
                (now - last).TotalDays >= GetReviewDays(progress));
        }

        private static int GetReviewDays(DrumExerciseProgress progress)
        {
            int days = FIRST_REVIEW_DAYS;
            for (int i = 0; i < progress.Reviews && days < MAX_REVIEW_DAYS; i++)
            {
                days *= 2;
            }

            return days;
        }

        /// <summary>
        /// The exercise to go on with: one that is due for a review, or else the first that isn't learned yet.
        /// </summary>
        public DrumExercise GetNext(DateTime now)
        {
            return DrumLessonPlan.Exercises.FirstOrDefault(i => IsReviewDue(i, now)) ?? DrumLessonPlan.Exercises.FirstOrDefault(i => !IsLearned(i)) ?? DrumLessonPlan.Exercises[0];
        }

        public void ChangeTempo(DrumExercise exercise, int steps)
        {
            var progress = Get(exercise);
            progress.Tempo = Math.Clamp(progress.Tempo + steps * TEMPO_STEP, MIN_TEMPO, MAX_TEMPO);
            progress.Failures = 0;
        }

        /// <summary>
        /// Saves the result of an attempt at the current tempo, and chooses the next tempo.
        /// </summary>
        public DrumLessonStep AddAttempt(DrumExercise exercise, bool isPassed, DateTime now)
        {
            var progress = Get(exercise);
            progress.Attempts++;
            if (isPassed)
            {
                bool wasLearned = IsLearned(exercise);
                if (progress.Tempo >= exercise.GoalTempo)
                {
                    if (IsReviewDue(exercise, now))
                    {
                        progress.Reviews++;
                    }

                    progress.LastReview = now;
                }

                progress.BestTempo = Math.Max(progress.BestTempo, progress.Tempo);
                int previous = progress.Tempo;
                ChangeTempo(exercise, 1);
                return !wasLearned && IsLearned(exercise) ? DrumLessonStep.Learned
                    : progress.Tempo > previous ? DrumLessonStep.Faster
                    : DrumLessonStep.Same;
            }

            progress.Failures++;
            if (progress.Failures < FAILURES_TO_SLOW_DOWN || progress.Tempo <= MIN_TEMPO)
            {
                return DrumLessonStep.Same;
            }

            ChangeTempo(exercise, -1);
            return DrumLessonStep.Slower;
        }

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this, Formatting.Indented);
        }

        /// <exception cref="JsonException">The text isn't progress this version can read.</exception>
        public static DrumLessonProgress FromJson(string json)
        {
            var progress = JsonConvert.DeserializeObject<DrumLessonProgress>(json);
            if (progress is null || progress.Version != VERSION ||
                progress.Exercises.Values.Any(i => i is null || i.Reviews < 0 || i.Tempo < MIN_TEMPO || i.Tempo > MAX_TEMPO))
            {
                throw new JsonSerializationException("The lesson progress is damaged or from a newer version.");
            }

            return progress;
        }
    }
}
