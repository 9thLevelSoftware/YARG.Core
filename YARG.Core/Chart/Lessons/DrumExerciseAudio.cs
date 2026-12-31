using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace YARG.Core.Chart
{
    /// <summary>
    /// Makes the sound of an exercise, with a click and a count-in, as a WAV file.
    /// </summary>
    /// <remarks>
    /// One file for all of it keeps the sounds exactly in time, no matter how smoothly the game runs.
    /// </remarks>
    public static class DrumExerciseAudio
    {
        private const int SAMPLE_RATE = 44100;
        private const int HEADER_SIZE = 44;
        private const double TAIL = 1.5;

        // How long before their note the grace notes are
        private const double FLAM_GRACE = 0.03;
        private const double DRAG_GRACE = 0.035;
        private const int BUZZ_HITS = 7;

        private static readonly Dictionary<FourLaneDrumPad, float[]> Drums = new()
        {
            { FourLaneDrumPad.Kick, CreateDrum(0.35, 48, 130, 0.12, 0.02, 0.05) },
            { FourLaneDrumPad.RedDrum, CreateDrum(0.25, 185, 240, 0.05, 0.6, 0.07) },
            { FourLaneDrumPad.YellowDrum, CreateDrum(0.4, 170, 210, 0.14, 0.05, 0.03) },
            { FourLaneDrumPad.BlueDrum, CreateDrum(0.45, 125, 160, 0.16, 0.05, 0.03) },
            { FourLaneDrumPad.GreenDrum, CreateDrum(0.5, 85, 110, 0.18, 0.05, 0.03) },
            { FourLaneDrumPad.YellowCymbal, CreateCymbal(0.12, 0.025, 0) },
            { FourLaneDrumPad.BlueCymbal, CreateCymbal(0.8, 0.2, 0.35) },
            { FourLaneDrumPad.GreenCymbal, CreateCymbal(1.4, 0.4, 0) },
        };
        private static readonly float[] OpenHiHat = CreateCymbal(0.5, 0.15, 0);
        private static readonly float[] HighClick = CreateClick(1760);
        private static readonly float[] LowClick = CreateClick(1175);
        private static readonly float[] SoftClick = CreateClick(880);

        /// <summary>How many beats to count before the exercise. At least a measure, and enough to feel the tempo.</summary>
        public static int GetCountInBeats(DrumExercise exercise)
        {
            uint beats = exercise.MeasureTicks / exercise.BeatTicks;
            return (int) (beats < 3 ? beats * 2 : beats);
        }

        /// <summary>When the exercise starts, in seconds from the start of the file.</summary>
        public static double GetCountInTime(DrumExercise exercise, double tempo)
        {
            return GetCountInBeats(exercise) * 60 / tempo;
        }

        /// <summary>How long before its note a grace note is, in seconds.</summary>
        internal static double GetGraceGap(DrumStroke stroke, int index)
        {
            double distance = stroke.Graces.Count == 1 ? FLAM_GRACE : DRAG_GRACE;
            return distance * (stroke.Graces.Count - index);
        }

        /// <param name="tempo">In beats per minute.</param>
        /// <param name="hasDrums">Whether to play the exercise, or only the click.</param>
        public static byte[] CreateWav(DrumExercise exercise, double tempo, bool hasDrums)
        {
            double start = GetCountInTime(exercise, tempo);
            var samples = new float[(int) ((start + exercise.GetTime(exercise.TickEnd, tempo) + TAIL) * SAMPLE_RATE)];

            // The parts of a beat in 6/8 are long enough to need a click too
            uint clickTicks = exercise.Denominator == 8 ? DrumExercise.RESOLUTION / 2 : exercise.BeatTicks;
            uint countInTicks = (uint) GetCountInBeats(exercise) * exercise.BeatTicks;
            for (uint tick = 0; tick < countInTicks + exercise.TickEnd; tick += clickTicks)
            {
                var click = tick % exercise.MeasureTicks == 0 ? HighClick
                    : tick % exercise.BeatTicks == 0 ? LowClick : SoftClick;
                Add(samples, click, exercise.GetTime(tick, tempo), hasDrums ? 0.25 : 0.5);
            }

            if (hasDrums)
            {
                foreach (var stroke in exercise.Strokes)
                {
                    AddStroke(samples, stroke, start + exercise.GetTime(stroke.Tick, tempo));
                }
            }

            return CreateWav(samples);
        }

        private static void AddStroke(float[] samples, DrumStroke stroke, double time)
        {
            var sound = stroke.IsOpenHiHat ? OpenHiHat : Drums[stroke.Pad];
            double volume = stroke.Type switch
            {
                DrumNoteType.Accent => 0.9,
                DrumNoteType.Ghost  => 0.15,
                _                   => 0.5,
            };
            if (stroke.Pad > FourLaneDrumPad.GreenDrum)
            {
                volume *= 0.5;
            }

            Add(samples, sound, time, volume);

            for (int i = 0; i < stroke.Graces.Count; i++)
            {
                Add(samples, sound, time - GetGraceGap(stroke, i), 0.2);
            }

            if (stroke.IsBuzz)
            {
                for (int i = 1; i <= BUZZ_HITS; i++)
                {
                    Add(samples, sound, time + i * 0.03, volume * Math.Pow(0.75, i));
                }
            }
        }

        private static void Add(float[] samples, float[] sound, double time, double volume)
        {
            int start = Math.Max(0, (int) Math.Round(time * SAMPLE_RATE));
            for (int i = 0; i < sound.Length && start + i < samples.Length; i++)
            {
                samples[start + i] += sound[i] * (float) volume;
            }
        }

        private static byte[] CreateWav(float[] samples)
        {
            int dataSize = samples.Length * sizeof(short);
            var stream = new MemoryStream(HEADER_SIZE + dataSize);
            using var writer = new BinaryWriter(stream);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(HEADER_SIZE - 8 + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short) 1); // PCM
            writer.Write((short) 1); // Mono
            writer.Write(SAMPLE_RATE);
            writer.Write(SAMPLE_RATE * sizeof(short));
            writer.Write((short) sizeof(short));
            writer.Write((short) (sizeof(short) * 8));
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            foreach (float sample in samples)
            {
                writer.Write((short) (Math.Tanh(sample) * short.MaxValue));
            }

            return stream.ToArray();
        }

        /// <summary>
        /// A tone that quickly falls to its pitch, mixed with noise.
        /// </summary>
        private static float[] CreateDrum(double length, double pitch, double startPitch, double decay, double noise,
            double noiseDecay)
        {
            var random = new Random(1);
            double phase = 0;
            return Create(length, time =>
            {
                phase += 2 * Math.PI * (pitch + (startPitch - pitch) * Math.Exp(-time / 0.03)) / SAMPLE_RATE;
                return Math.Sin(phase) * Math.Exp(-time / decay) * (1 - noise) +
                    (random.NextDouble() * 2 - 1) * Math.Exp(-time / noiseDecay) * noise;
            });
        }

        /// <summary>
        /// Noise without its low part, optionally with the ping of a ride.
        /// </summary>
        private static float[] CreateCymbal(double length, double decay, double ping)
        {
            var random = new Random(2);
            double previous = 0;
            double older = 0;
            return Create(length, time =>
            {
                double noise = random.NextDouble() * 2 - 1;
                double high = (noise - 2 * previous + older) / 4;
                older = previous;
                previous = noise;
                double tone = Math.Sin(2 * Math.PI * 3150 * time) + Math.Sin(2 * Math.PI * 4720 * time);
                return (high * (1 - ping) + tone * ping / 4) * Math.Exp(-time / decay);
            });
        }

        private static float[] CreateClick(double pitch)
        {
            return Create(0.05, time => Math.Sin(2 * Math.PI * pitch * time) * Math.Exp(-time / 0.01));
        }

        private static float[] Create(double length, Func<double, double> getSample)
        {
            const double FADE = 0.01;
            var sound = new float[(int) (length * SAMPLE_RATE)];
            for (int i = 0; i < sound.Length; i++)
            {
                double time = (double) i / SAMPLE_RATE;
                // Without a fade, the end would click
                sound[i] = (float) (getSample(time) * Math.Min(1, (length - time) / FADE));
            }

            return sound;
        }
    }
}
