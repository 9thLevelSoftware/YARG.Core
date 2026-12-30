using System.Collections.Generic;
using System.Linq;

namespace YARG.Core.Chart
{
    /// <summary>
    /// A group of exercises about one thing, from easy to hard.
    /// </summary>
    public class DrumLessonUnit
    {
        /// <summary>Identifies the unit in the language files.</summary>
        public string Id { get; }
        public IReadOnlyList<DrumExercise> Exercises { get; }

        internal DrumLessonUnit(string id, params DrumExercise[] exercises)
        {
            Id = id;
            Exercises = exercises;
        }
    }

    /// <summary>
    /// The lessons on drum technique. The rudiments are the 40 standard ones, and the exercises are our own.
    /// </summary>
    public static class DrumLessonPlan
    {
        public static IReadOnlyList<DrumLessonUnit> Units { get; } = new DrumLessonUnit[]
        {
            new("FirstStrokes",
                Strokes("SteadyEighths", 60, 100, 4, "/8 RLRLRLRL"),
                Strokes("CountingLadder", 60, 90, 2, "/4 RLRL | /8 RLRLRLRL | /16 RLRLRLRLRLRLRLRL | /8 RLRLRLRL"),
                Strokes("EachHand", 60, 100, 2, "/8 RRRRRRRR | LLLLLLLL"),
                Strokes("AccentsAndTaps", 60, 100, 2, "/8 >RRRR>RRRR | >LLLL>LLLL"),
                Strokes("LoudAndSoft", 50, 80, 4, "/16 >R~L~R~L>R~L~R~L>R~L~R~L>R~L~R~L")),

            new("FirstGrooves",
                Grid("SteadyHiHat", 60, 100, 4, "H xxxxxxxx"),
                Grid("HiHatAndKick", 60, 100, 4, "H xxxxxxxx", "K x---x---"),
                Grid("RockBeat", 60, 110, 4, "H xxxxxxxx", "S --x---x-", "K x---x---"),
                Grid("RockBeatDoubleKick", 60, 110, 4, "H xxxxxxxx", "S --x---x-", "K x---xx--"),
                Grid("SyncopatedKick", 60, 105, 4, "H xxxxxxxx", "S --x---x-", "K x--x-x--"),
                Grid("FourOnTheFloor", 80, 120, 4, "H -x-x-x-x", "S --x---x-", "K x-x-x-x-"),
                Grid("DiscoBeat", 80, 120, 4, "H xoxoxoxo", "S --x---x-", "K x-x-x-x-"),
                Grid("WaltzBeat", 80, 130, 4, 3, 4, "H xxxxxx", "S --x-x-", "K x-----"),
                Grid("SixEightBeat", 50, 75, 4, 6, 8, "H xxxxxx", "S ---x--", "K x-----")),

            new("Rolls",
                Strokes("SingleStrokeRoll", 60, 110, 4, "/16 RLRLRLRLRLRLRLRL"),
                Strokes("DoubleStrokeRoll", 50, 100, 4, "/16 RRLLRRLLRRLLRRLL"),
                Strokes("InvertedDoubles", 50, 90, 4, "/16 RLLRRLLRRLLRRLLR"),
                Strokes("FiveStrokeRoll", 60, 110, 4, "/16 RRLL /4 >R /16 LLRR /4 >L"),
                Strokes("SingleStrokeFour", 60, 110, 4, "/12 RLR /4 >L /12 RLR /4 >L"),
                Strokes("SixStrokeRoll", 60, 120, 4, "/12 >RLLRR>L>RLLRR>L"),
                Strokes("SevenStrokeRoll", 60, 120, 4, "/12 RRLLRR /4 >L-"),
                Strokes("NineStrokeRoll", 60, 110, 2, "/16 RRLLRRLL /4 >R- | /16 LLRRLLRR /4 >L-"),
                Strokes("TripleStrokeRoll", 60, 110, 4, "/12 RRRLLLRRRLLL"),
                Strokes("SingleStrokeSeven", 50, 80, 4, "/24 RLRLRL /4 >R /24 LRLRLR /4 >L"),
                Strokes("TenStrokeRoll", 60, 110, 4, "/16 RRLLRRLL /8 >R>L /4 -"),
                Strokes("ElevenStrokeRoll", 60, 110, 2, "/16 RRLLRRLLRR /8 >L /4 - | /16 LLRRLLRRLL /8 >R /4 -"),
                Strokes("ThirteenStrokeRoll", 60, 110, 2, "/16 RRLLRRLLRRLL /4 >R | /16 LLRRLLRRLLRR /4 >L"),
                Strokes("FifteenStrokeRoll", 60, 110, 4, "/16 RRLLRRLLRRLLRR /8 >L"),
                Strokes("SeventeenStrokeRoll", 60, 110, 1,
                    "/16 RRLLRRLLRRLLRRLL | /4 >R--- | /16 LLRRLLRRLLRRLLRR | /4 >L---"),
                Strokes("MultipleBounceRoll", 60, 90, 4, "/8 R*L*R*L*R*L*R*L*")),

            new("Paradiddles",
                Strokes("SingleParadiddle", 60, 110, 4, "/16 >RLRR>LRLL>RLRR>LRLL"),
                Strokes("DoubleParadiddle", 60, 110, 4, "/12 >RLRLRR>LRLRLL"),
                Strokes("ParadiddleDiddle", 60, 120, 4, "/12 >RLRRLL>RLRRLL"),
                Strokes("TripleParadiddle", 60, 110, 4, "/16 >RLRLRLRR>LRLRLRLL"),
                Strokes("MovingAccents", 50, 90, 1,
                    "/16 >RLRR>LRLL>RLRR>LRLL | R>LRRL>RLLR>LRRL>RLL | RL>RRLR>LLRL>RRLR>LL | RLR>RLRL>LRLR>RLRL>L")),

            new("Flams",
                Strokes("Flam", 60, 100, 4, "/4 lRrLlRrL"),
                Strokes("FlamTap", 50, 90, 4, "/8 lRRrLLlRRrLL"),
                Strokes("FlamAccent", 60, 110, 4, "/12 >lRLR>rLRL>lRLR>rLRL"),
                Strokes("Flamacue", 50, 85, 4, "/16 lR>LRL /4 lR /16 rL>RLR /4 rL"),
                Strokes("FlamParadiddle", 50, 90, 4, "/16 >lRLRR>rLRLL>lRLRR>rLRLL"),
                Strokes("FlammedMill", 50, 90, 4, "/16 >lRRLR>rLLRL>lRRLR>rLLRL"),
                Strokes("FlamParadiddleDiddle", 50, 100, 4, "/12 >lRLRRLL>rLRLLRR"),
                Strokes("SwissArmyTriplet", 50, 100, 4, "/12 >lRRL>lRRL>rLLR>rLLR"),
                Strokes("InvertedFlamTap", 50, 90, 4, "/8 lRLrLRlRLrLR"),
                Strokes("Pataflafla", 45, 75, 4, "/16 >lRLR>rL>lRLR>rL>lRLR>rL>lRLR>rL"),
                Strokes("FlamDrag", 45, 75, 4,
                    "/12 >lR /24 LL /12 R /12 >rL /24 RR /12 L /12 >lR /24 LL /12 R /12 >rL /24 RR /12 L")),

            new("Drags",
                Strokes("Drag", 60, 90, 4, "/4 llRrrLllRrrL"),
                Strokes("SingleDragTap", 50, 90, 4, "/8 llR>LrrL>RllR>LrrL>R"),
                Strokes("DoubleDragTap", 40, 70, 4, "/8 llRllR>LrrLrrL>R", numerator: 6, denominator: 8),
                Strokes("LessonTwentyFive", 45, 80, 4, "/16 llRL /8 >R /16 llRL /8 >R /16 rrLR /8 >L /16 rrLR /8 >L"),
                Strokes("SingleDragadiddle", 40, 70, 4,
                    "/32 >RR /16 LRR /32 >LL /16 RLL /32 >RR /16 LRR /32 >LL /16 RLL"),
                Strokes("DragParadiddleOne", 40, 70, 4, "/8 >R /16 llRLRR /8 >L /16 rrLRLL", numerator: 6, denominator: 8),
                Strokes("DragParadiddleTwo", 45, 75, 4, "/8 >RllR /16 llRLRR /8 >LrrL /16 rrLRLL"),
                Strokes("SingleRatamacue", 50, 90, 4, "/12 llRLR /4 >L /12 rrLRL /4 >R"),
                Strokes("DoubleRatamacue", 50, 90, 2, "/4 llR /12 llRLR /4 >L | /4 rrL /12 rrLRL /4 >R", numerator: 3),
                Strokes("TripleRatamacue", 50, 90, 2, "/4 llRllR /12 llRLR /4 >L | /4 rrLrrL /12 rrLRL /4 >R")),

            new("MoreGrooves",
                Grid("HalfTime", 60, 100, 4, "H xxxxxxxx", "S ----x---", "K x-----x-"),
                Strokes("SixteenthHiHat", 60, 95, 4, "/16 @H RLRL @SH R @H LRLRLRL @SH R @H LRL", "K x-------x-------"),
                Grid("GhostNotes", 50, 90, 4, "H x-x-x-x-x-x-x-x-", "S ----X--g-g--X---", "K x-------x-x-----"),
                Grid("FunkBeat", 50, 90, 4, "H x-x-x-x-x-x-x-o-", "S ----X--g-g-gX--g", "K x-x-------x-----"),
                Grid("Shuffle", 70, 120, 4, "H x-xx-xx-xx-x", "S ---x-----x--", "K x-----x-----"),
                Grid("HalfTimeShuffle", 60, 90, 4, "H x-xx-xx-xx-x", "S -g--g-Xg--g-", "K x-------x---"),
                Grid("SwingRide", 80, 140, 4, "D x--x-xx--x-x", "S -----g-----g", "K x--x--x--x--"),
                Grid("BossaNova", 70, 120, 2, "H xxxxxxxx", "S x--x--x-|--x--x--", "K x--xx--x")),

            new("AroundTheKit",
                Strokes("ParadiddleGroove", 50, 95, 4, "/16 @HS >RLRR>LRLL>RLRR>LRLL", "K x-------x-------"),
                Strokes("SinglesOverKick", 60, 110, 4, "/16 RLRLRLRLRLRLRLRL", "K x---x---x---x---"),
                Strokes("DoublesOverKick", 50, 100, 4, "/16 RRLLRRLLRRLLRRLL", "K x---x---x---x---"),
                Grid("QuarterNoteFill", 70, 120, 2,
                    "H xxxxxxxx|xxxxxxxx|xxxxxxxx|--------",
                    "S --x---x-|--x---x-|--x---x-|x-------",
                    "1 --------|--------|--------|--x-----",
                    "2 --------|--------|--------|----x---",
                    "3 --------|--------|--------|------x-",
                    "K x---x---|x---x---|x---x---|x---x---"),
                Grid("SixteenthNoteFill", 60, 100, 2,
                    "C x-------|--------|--------|----------------",
                    "H -xxxxxxx|xxxxxxxx|xxxxxxxx|----------------",
                    "S --x---x-|--x---x-|--x---x-|xxxx------------",
                    "1 --------|--------|--------|----xxxx--------",
                    "2 --------|--------|--------|--------xxxx----",
                    "3 --------|--------|--------|------------xxxx",
                    "K x---x---|x---x---|x---x---|x-------x-------"),
                Strokes("ParadiddlesAroundTheKit", 50, 95, 4,
                    "/16 @S >RLRR @1 >LRLL @2 >RLRR @3 >LRLL", "K x---x---x---x---"),
                Strokes("SixStrokeFill", 60, 110, 4, "/12 @3 >R @S LLRR @1 >L @3 >R @S LLRR @1 >L", "K x---x---x---x---"),
                Strokes("AccentsOnToms", 50, 90, 4,
                    "/16 @1 >R @S LRL @2 >R @S LRL @3 >R @S LRL @1 >R @S L @2 >R @S L", "K x---x---x---x---"),
                Strokes("HandsAndFeet", 60, 110, 4, "/12 RL- RL- RL- RL-", "K --x--x--x--x"),
                Strokes("FlamsAroundTheKit", 50, 90, 4, "/8 @S >lRR @1 >rLL @2 >lRR @3 >rLL", "K x---x---")),
        };

        public static IReadOnlyList<DrumExercise> Exercises { get; } = Units.SelectMany(i => i.Exercises).ToList();

        private static DrumExercise Strokes(string id, int startTempo, int goalTempo, int repeats, string text,
            string? feet = null, uint numerator = 4, uint denominator = 4)
        {
            return DrumExercise.ParseStrokes(id, startTempo, goalTempo, repeats, text, feet, numerator, denominator);
        }

        private static DrumExercise Grid(string id, int startTempo, int goalTempo, int repeats, params string[] lines)
        {
            return DrumExercise.ParseGrid(id, startTempo, goalTempo, repeats, lines);
        }

        private static DrumExercise Grid(string id, int startTempo, int goalTempo, int repeats,
            uint numerator, uint denominator, params string[] lines)
        {
            return DrumExercise.ParseGrid(id, startTempo, goalTempo, repeats, lines, numerator, denominator);
        }
    }
}
