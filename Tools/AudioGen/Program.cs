using System;
using System.IO;

class Program
{
    const int SampleRate = 44100;

    static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "AudioOut";
        Directory.CreateDirectory(outDir);

        GenerateChaseMusic(Path.Combine(outDir, "chase_music.wav"));
        GenerateHoverboardHum(Path.Combine(outDir, "hoverboard_hum.wav"));
        GenerateHoverboardThrow(Path.Combine(outDir, "hoverboard_throw.wav"));
        GenerateHoverboardLand(Path.Combine(outDir, "hoverboard_land.wav"));
        GenerateHoverboardMount(Path.Combine(outDir, "hoverboard_mount.wav"));
        GenerateSealCrawlSlap(Path.Combine(outDir, "seal_crawl_slap.wav"));
        GenerateSealBark(Path.Combine(outDir, "seal_bark.wav"));
        GenerateSealFlipperSlap(Path.Combine(outDir, "seal_flipper_slap.wav"));
        GenerateSealKnockoutSlam(Path.Combine(outDir, "seal_knockout_slam.wav"));
        GenerateSealPlushSqueak(Path.Combine(outDir, "seal_plush_squeak.wav"));
        GenerateSealPlushBounce(Path.Combine(outDir, "seal_plush_bounce.wav"));
        GenerateSealDriftWhoosh(Path.Combine(outDir, "seal_drift_whoosh.wav"));

        Console.WriteLine("All audio assets generated in: " + outDir);
    }

    static double MidiToFreq(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

    static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

    // Rich funny Benny-Hill / circus polka chase track, seamlessly loopable (32 beats at 168 BPM = ~11.43s, 64 beats = ~22.86s)
    static void GenerateChaseMusic(string path)
    {
        double bpm = 168.0;
        double beatDur = 60.0 / bpm;
        int totalBeats = 64; // 16 bars of 4/4 -> ~22.857 seconds seamless loop
        double totalSec = totalBeats * beatDur;
        int numSamples = (int)Math.Round(totalSec * SampleRate);

        double[] left = new double[numSamples];
        double[] right = new double[numSamples];

        // Helper to mix a sound into stereo buffers with wrap-around for seamless looping
        void AddSample(int idx, double l, double r)
        {
            int i = ((idx % numSamples) + numSamples) % numSamples;
            left[i] += l;
            right[i] += r;
        }

        // Brass/Tuba oom-pah bassline (C major / G7 / F / D7 / G7 / C circus progression)
        // Bar chords (16 bars):
        // 0:C, 1:C, 2:G7, 3:G7, 4:C, 5:F, 6:G7, 7:C
        // 8:F, 9:F, 10:C, 11:C, 12:D7, 13:G7, 14:G7, 15:C
        int[] barRoot = { 48, 48, 43, 43, 48, 41, 43, 48, 41, 41, 48, 48, 50, 43, 43, 48 };
        int[] barAlt  = { 43, 43, 50, 50, 43, 48, 50, 43, 48, 48, 43, 43, 45, 50, 50, 43 };
        int[][] barChords = {
            new[]{60,64,67}, new[]{60,64,67}, new[]{59,62,67,65}, new[]{59,62,67,65},
            new[]{60,64,67}, new[]{60,65,69}, new[]{59,62,65,67}, new[]{60,64,67},
            new[]{60,65,69}, new[]{60,65,69}, new[]{60,64,67},    new[]{60,64,67},
            new[]{62,66,69,72}, new[]{59,62,65,67}, new[]{59,62,65,67}, new[]{60,64,67}
        };

        Random rng = new Random(1337);

        // 1. Tuba + Drums + Banjo offbeat chords
        for (int beat = 0; beat < totalBeats; beat++)
        {
            int bar = beat / 4;
            int bInBar = beat % 4;
            double tStart = beat * beatDur;
            int sStart = (int)(tStart * SampleRate);

            // Tuba on beats 0 and 2
            if (bInBar == 0 || bInBar == 2)
            {
                int midi = (bInBar == 0) ? barRoot[bar] : barAlt[bar];
                double freq = MidiToFreq(midi);
                int len = (int)(beatDur * 0.85 * SampleRate);
                for (int i = 0; i < len; i++)
                {
                    double t = (double)i / SampleRate;
                    double env = Math.Min(1.0, t / 0.015) * Math.Exp(-t * 5.2);
                    // Punchy bouncy pitch drop on attack (classic cartoon tuba!)
                    double f = freq * (1.0 + 0.04 * Math.Exp(-t * 35.0));
                    double p = 2.0 * Math.PI * f * t;
                    double w = 0.65 * Math.Sin(p) + 0.35 * Math.Sin(2 * p) + 0.18 * Math.Sin(3 * p) + 0.08 * Math.Sin(4 * p);
                    w = Math.Tanh(w * 1.4) * env * 0.34;
                    AddSample(sStart + i, w * 0.95, w * 0.95);
                }

                // Kick drum
                int kLen = (int)(0.12 * SampleRate);
                for (int i = 0; i < kLen; i++)
                {
                    double t = (double)i / SampleRate;
                    double kFreq = 135.0 * Math.Exp(-t * 32.0) + 46.0;
                    double kEnv = Math.Exp(-t * 24.0);
                    double w = Math.Sin(2.0 * Math.PI * kFreq * t) * kEnv * 0.28;
                    AddSample(sStart + i, w, w);
                }
            }

            // Offbeat banjo/ukulele chord + crisp snare on beats 1 and 3
            if (bInBar == 1 || bInBar == 3)
            {
                var chord = barChords[bar];
                int cLen = (int)(beatDur * 0.55 * SampleRate);
                for (int n = 0; n < chord.Length; n++)
                {
                    double freq = MidiToFreq(chord[n]);
                    int strumOffset = n * 280; // quick banjo strum
                    for (int i = 0; i < cLen; i++)
                    {
                        double t = (double)i / SampleRate;
                        double env = Math.Min(1.0, t / 0.004) * Math.Exp(-t * 14.0);
                        double p = 2.0 * Math.PI * freq * t;
                        // Bright plucky banjo timbre
                        double w = (0.55 * Math.Sin(p) + 0.35 * Math.Sin(2 * p) + 0.25 * Math.Sin(3 * p) + 0.15 * Math.Sin(5 * p)) * env * 0.075;
                        double pan = (n % 2 == 0) ? 0.35 : 0.65;
                        AddSample(sStart + strumOffset + i, w * (1.0 - pan), w * pan);
                    }
                }

                // Crisp circus snare + woodblock pop
                int snLen = (int)(0.09 * SampleRate);
                for (int i = 0; i < snLen; i++)
                {
                    double t = (double)i / SampleRate;
                    double noise = (rng.NextDouble() * 2.0 - 1.0) * Math.Exp(-t * 36.0) * 0.14;
                    double body = Math.Sin(2.0 * Math.PI * (220.0 - 90.0 * t * 10.0) * t) * Math.Exp(-t * 42.0) * 0.12;
                    AddSample(sStart + i, (noise + body) * 0.9, (noise + body) * 1.1);
                }
            }

            // Hi-hat on every eighth note
            for (int e = 0; e < 2; e++)
            {
                int hStart = sStart + (int)(e * beatDur * 0.5 * SampleRate);
                int hLen = (int)(0.035 * SampleRate);
                double prev = 0;
                for (int i = 0; i < hLen; i++)
                {
                    double t = (double)i / SampleRate;
                    double raw = rng.NextDouble() * 2.0 - 1.0;
                    double hp = raw - prev; prev = raw; // high-pass crispness
                    double w = hp * Math.Exp(-t * 95.0) * (e == 0 ? 0.05 : 0.075);
                    AddSample(hStart + i, w * 1.1, w * 0.85);
                }
            }
        }

        // 2. Crazy Hilarious Goofy Saxophone / Kazoo-Clarinet Chase Melody!
        // Tuple: (startEighth, durationEighths, midiNote, slideFromMidiOrZero)
        // 16 bars = 128 eighth notes!
        var melody = new (double pos, double dur, int note, int slideFrom)[]
        {
            // Bars 0-1 (C): upbeat bouncy run!
            (0, 1, 72, 71), (1, 1, 76, 0), (2, 1, 79, 0), (3, 1, 81, 0),
            (4, 1, 79, 0), (5, 1, 76, 0), (6, 1, 72, 0), (7, 1, 74, 0),
            (8, 1, 76, 0), (9, 1, 79, 0), (10, 1, 84, 82), (11, 1, 81, 0),
            (12, 1.5, 79, 0), (14, 1, 76, 0), (15, 1, 72, 0),

            // Bars 2-3 (G7): chromatic goofy wiggle!
            (16, 1, 74, 73), (17, 1, 77, 0), (18, 1, 79, 0), (19, 1, 83, 0),
            (20, 1, 81, 0), (21, 1, 79, 0), (22, 1, 77, 0), (23, 1, 74, 0),
            (24, 0.5, 79, 0), (24.5, 0.5, 80, 0), (25, 0.5, 81, 0), (25.5, 0.5, 82, 0),
            (26, 1, 83, 0), (27, 1, 79, 0), (28, 1, 77, 0), (29, 1, 74, 0), (30, 1.5, 71, 0),

            // Bars 4-5 (C -> F): chaotic syncopated chase!
            (32, 1, 72, 0), (33, 1, 75, 0), (34, 1, 76, 0), (35, 1, 79, 0),
            (36, 1, 84, 0), (37, 1, 82, 0), (38, 1, 81, 0), (39, 1, 79, 0),
            (40, 1, 81, 80), (41, 1, 84, 0), (42, 1, 86, 0), (43, 1, 84, 0),
            (44, 1, 81, 0), (45, 1, 77, 0), (46, 1.5, 81, 0),

            // Bars 6-7 (G7 -> C): triumphant goofy turn-around!
            (48, 1, 79, 0), (49, 1, 83, 0), (50, 1, 86, 84), (51, 1, 83, 0),
            (52, 1, 79, 0), (53, 1, 77, 0), (54, 1, 74, 0), (55, 1, 71, 0),
            (56, 1, 72, 0), (57, 1, 76, 0), (58, 1, 79, 0), (59, 1, 84, 0),
            (60, 2, 84, 83), (62, 1, 79, 0), (63, 1, 82, 0),

            // Bars 8-9 (F): B-section high-energy circus frenzy!
            (64, 1, 81, 79), (65, 1, 81, 0), (66, 1, 84, 0), (67, 1, 81, 0),
            (68, 1, 86, 0), (69, 1, 84, 0), (70, 1, 81, 0), (71, 1, 77, 0),
            (72, 0.5, 77, 0), (72.5, 0.5, 79, 0), (73, 0.5, 81, 0), (73.5, 0.5, 82, 0),
            (74, 1, 84, 0), (75, 1, 86, 0), (76, 2, 89, 86), (78, 1, 86, 0), (79, 1, 84, 0),

            // Bars 10-11 (C): bouncy yakety-sax runs!
            (80, 1, 84, 83), (81, 1, 79, 0), (82, 1, 76, 0), (83, 1, 72, 0),
            (84, 1, 75, 0), (85, 1, 76, 0), (86, 1, 79, 0), (87, 1, 84, 0),
            (88, 1, 88, 86), (89, 1, 86, 0), (90, 1, 84, 0), (91, 1, 81, 0),
            (92, 1, 79, 0), (93, 1, 76, 0), (94, 1.5, 79, 0),

            // Bars 12-13 (D7 -> G7): escalating panic chromatic climb!
            (96, 1, 78, 77), (97, 1, 81, 0), (98, 1, 84, 0), (99, 1, 86, 0),
            (100, 1, 84, 0), (101, 1, 81, 0), (102, 1, 78, 0), (103, 1, 74, 0),
            (104, 1, 79, 0), (105, 1, 80, 0), (106, 1, 81, 0), (107, 1, 82, 0),
            (108, 1, 83, 0), (109, 1, 84, 0), (110, 1, 85, 0), (111, 1, 86, 0),

            // Bars 14-15 (G7 -> C): manic finale & loop setup!
            (112, 1, 86, 0), (113, 1, 83, 0), (114, 1, 79, 0), (115, 1, 77, 0),
            (116, 1, 83, 0), (117, 1, 79, 0), (118, 1, 77, 0), (119, 1, 74, 0),
            (120, 1, 72, 71), (121, 1, 76, 0), (122, 1, 79, 0), (123, 1, 84, 0),
            (124, 1.5, 84, 0), (126, 0.5, 79, 0), (126.5, 0.5, 77, 0), (127, 0.5, 74, 0), (127.5, 0.5, 71, 0)
        };

        double eighthDur = beatDur * 0.5;
        foreach (var m in melody)
        {
            int sStart = (int)(m.pos * eighthDur * SampleRate);
            double durSec = m.dur * eighthDur * 0.92;
            int len = (int)(durSec * SampleRate);
            double fTarget = MidiToFreq(m.note);
            double fStart = m.slideFrom > 0 ? MidiToFreq(m.slideFrom) : fTarget;
            double phase = 0;

            for (int i = 0; i < len; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / Math.Max(0.001, durSec);
                // Fast cheeky pitch scoop + goofy vibrato
                double slideT = Math.Min(1.0, t / 0.045);
                double freq = fStart + (fTarget - fStart) * slideT;
                freq *= 1.0 + 0.014 * Math.Sin(2.0 * Math.PI * 7.5 * t) * Math.Min(1.0, t / 0.08);

                phase += 2.0 * Math.PI * freq / SampleRate;

                // Honky cheerful saxophone/reed waveform
                double env = Math.Min(1.0, t / 0.012) * (u > 0.82 ? (1.0 - (u - 0.82) / 0.18) : 1.0);
                double raw = 0.55 * Math.Sin(phase)
                           + 0.42 * Math.Sin(2 * phase)
                           + 0.30 * Math.Sin(3 * phase)
                           + 0.22 * Math.Sin(4 * phase)
                           + 0.12 * Math.Sin(5 * phase)
                           + 0.08 * Math.Sin(7 * phase);
                // Slight reed buzz saturation
                double w = Math.Tanh(raw * 1.45) * env * 0.25;

                // Add a sparkly xylophone double an octave higher on staccato attack!
                double xyloEnv = Math.Exp(-t * 28.0);
                double xylo = Math.Sin(phase * 2.0) * xyloEnv * 0.08;

                AddSample(sStart + i, (w + xylo) * 1.05, (w + xylo) * 0.95);
            }
        }

        // 3. Goofy Cartoon Accents! Slide whistle on bar 4 & 12, and silly seal honk/quack on bar 7 & 15!
        void AddSlideWhistle(double beatPos, double durBeats, double f0, double f1)
        {
            int sStart = (int)(beatPos * beatDur * SampleRate);
            double dur = durBeats * beatDur;
            int len = (int)(dur * SampleRate);
            double phase = 0;
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / dur;
                double f = f0 * Math.Pow(f1 / f0, u);
                phase += 2.0 * Math.PI * f / SampleRate;
                double env = Math.Sin(Math.PI * u) * 0.16;
                double w = (Math.Sin(phase) + 0.15 * Math.Sin(2 * phase)) * env;
                AddSample(sStart + i, w * 0.7, w * 1.3);
            }
        }
        AddSlideWhistle(14.5, 1.2, 650, 1950);
        AddSlideWhistle(30.5, 1.2, 1850, 520);
        AddSlideWhistle(46.5, 1.2, 600, 2200);
        AddSlideWhistle(62.0, 1.5, 900, 2400);

        // Silly clown-horn / seal-honk double-toot at end of phrase
        void AddHonk(double beatPos, double baseFreq)
        {
            int sStart = (int)(beatPos * beatDur * SampleRate);
            int len = (int)(0.14 * SampleRate);
            double phase = 0;
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / SampleRate;
                double u = (double)i / len;
                double f = baseFreq * (1.0 + 0.12 * Math.Sin(Math.PI * u) - 0.15 * u);
                phase += 2.0 * Math.PI * f / SampleRate;
                double env = Math.Min(1.0, t / 0.01) * (1.0 - u) * 0.22;
                double w = Math.Tanh((Math.Sin(phase) + 0.7 * Math.Sin(2 * phase) + 0.6 * Math.Sin(3 * phase) + 0.4 * Math.Sin(5 * phase)) * 1.6) * env;
                AddSample(sStart + i, w * 1.2, w * 0.8);
            }
        }
        AddHonk(30.0, 390); AddHonk(30.5, 480);
        AddHonk(61.0, 420); AddHonk(61.5, 523);

        NormalizeAndWriteStereoWav(path, left, right, 0.88);
    }

    // Hoverboard electric motor hum (seamless 2.0s loop)
    static void GenerateHoverboardHum(string path)
    {
        double dur = 2.0;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            // Brushless hub motor whine + subtle wheel rumble
            double w = 0.35 * Math.Sin(2 * Math.PI * 110.0 * t)
                     + 0.25 * Math.Sin(2 * Math.PI * 220.0 * t)
                     + 0.18 * Math.Sin(2 * Math.PI * 330.0 * t)
                     + 0.12 * Math.Sin(2 * Math.PI * 660.0 * t)
                     + 0.07 * Math.Sin(2 * Math.PI * 1320.0 * t);
            double lfo = 0.85 + 0.15 * Math.Sin(2 * Math.PI * 3.0 * t);
            mono[i] = w * lfo * 0.45;
        }
        NormalizeAndWriteMonoWav(path, mono, 0.55);
    }

    // Cartoon throw whoosh + comical pitch whistle
    static void GenerateHoverboardThrow(string path)
    {
        double dur = 0.55;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(42);
        double phase = 0;
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double u = t / dur;
            double f = 260.0 + 950.0 * Math.Sin(Math.PI * Math.Pow(u, 0.7));
            phase += 2 * Math.PI * f / SampleRate;
            double whistle = Math.Sin(phase) * Math.Sin(Math.PI * u) * 0.45;
            double noise = rng.NextDouble() * 2 - 1;
            lp = lp * 0.82 + noise * 0.18;
            double whoosh = lp * Math.Sin(Math.PI * u) * 0.9;
            mono[i] = whistle + whoosh;
        }
        NormalizeAndWriteMonoWav(path, mono, 0.85);
    }

    // Clatter + bounce when thrown hoverboard lands at top/bottom of stairs!
    static void GenerateHoverboardLand(string path)
    {
        double dur = 0.7;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(99);

        void AddHit(double t0, double amp, double pitch)
        {
            int s0 = (int)(t0 * SampleRate);
            int len = (int)(0.18 * SampleRate);
            for (int i = 0; i < len && s0 + i < n; i++)
            {
                double t = (double)i / SampleRate;
                double thud = Math.Sin(2 * Math.PI * (pitch * Math.Exp(-t * 25) + 55) * t) * Math.Exp(-t * 24);
                double clack = (Math.Sin(2 * Math.PI * 520 * t) + 0.6 * Math.Sin(2 * Math.PI * 870 * t)) * Math.Exp(-t * 48) * 0.5;
                double rattle = (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 38) * 0.55;
                mono[s0 + i] += (thud + clack + rattle) * amp;
            }
        }
        AddHit(0.00, 1.0, 180);
        AddHit(0.18, 0.55, 220);
        AddHit(0.32, 0.30, 260);
        AddHit(0.43, 0.16, 310);

        NormalizeAndWriteMonoWav(path, mono, 0.90);
    }

    // Hoverboard power-on / balance beep-beep!
    static void GenerateHoverboardMount(string path)
    {
        double dur = 0.38;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];

        void AddBeep(double t0, double lenSec, double freq)
        {
            int s0 = (int)(t0 * SampleRate);
            int len = (int)(lenSec * SampleRate);
            for (int i = 0; i < len && s0 + i < n; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Min(1.0, t / 0.005) * Math.Min(1.0, (lenSec - t) / 0.01);
                mono[s0 + i] += (Math.Sin(2 * Math.PI * freq * t) + 0.25 * Math.Sin(4 * Math.PI * freq * t)) * env;
            }
        }
        AddBeep(0.00, 0.09, 1320);
        AddBeep(0.12, 0.14, 1760);

        NormalizeAndWriteMonoWav(path, mono, 0.78);
    }

    // Wet funny belly/flipper slap when seal crawls up/down stairs
    static void GenerateSealCrawlSlap(string path)
    {
        double dur = 0.22;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(7);
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double f = 210 * Math.Exp(-t * 38) + 65;
            double plop = Math.Sin(2 * Math.PI * f * t) * Math.Exp(-t * 28);
            double nRaw = rng.NextDouble() * 2 - 1;
            lp = lp * 0.7 + nRaw * 0.3;
            double slap = lp * Math.Exp(-t * 52) * 0.85;
            mono[i] = plop * 0.85 + slap;
        }
        NormalizeAndWriteMonoWav(path, mono, 0.82);
    }

    // Hilarious loud seal "ARF! ARF!" bark when spotting player or attacking!
    static void GenerateSealBark(string path)
    {
        double dur = 0.65;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(55);

        void AddBark(double t0, double durB, double baseF)
        {
            int s0 = (int)(t0 * SampleRate);
            int len = (int)(durB * SampleRate);
            double phase = 0;
            for (int i = 0; i < len && s0 + i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durB;
                // Rising then falling husky seal vocal pitch with throat rasp
                double f = baseF * (0.85 + 0.45 * Math.Sin(Math.PI * Math.Pow(u, 0.65)));
                // Rasp modulation ~38 Hz
                double rasp = 1.0 + 0.18 * Math.Sin(2 * Math.PI * 42.0 * t);
                phase += 2 * Math.PI * f / SampleRate;
                double glottal = Math.Sin(phase) + 0.8 * Math.Sin(2 * phase) + 0.65 * Math.Sin(3 * phase)
                               + 0.45 * Math.Sin(4 * phase) + 0.3 * Math.Sin(5 * phase);
                double noise = (rng.NextDouble() * 2 - 1) * 0.25;
                double env = Math.Min(1.0, t / 0.025) * Math.Pow(1.0 - u, 0.7);
                mono[s0 + i] += Math.Tanh((glottal * rasp + noise) * 1.5) * env;
            }
        }
        AddBark(0.00, 0.25, 240);
        AddBark(0.30, 0.29, 275);

        NormalizeAndWriteMonoWav(path, mono, 0.90);
    }

    // Punchy wet heavy flipper cross-slap ("WHOOSH-THWACK!") for knockout combo hits 1 & 2!
    static void GenerateSealFlipperSlap(string path)
    {
        double dur = 0.38;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(9011);

        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double rawNoise = rng.NextDouble() * 2.0 - 1.0;

            // 1. Fast air whoosh right before impact (0.00..0.055s)
            double whoosh = 0;
            if (t < 0.065)
            {
                double wu = t / 0.065;
                lp = lp * 0.85 + rawNoise * 0.15;
                whoosh = (rawNoise - lp) * Math.Sin(Math.PI * wu) * 0.35;
            }

            // 2. Razor-sharp wet flipper SLAP crack at t = 0.055s!
            double impact = 0;
            if (t >= 0.052)
            {
                double dt = t - 0.052;
                // Crisp high-mid slap crack
                double crack = rawNoise * Math.Exp(-dt * 42.0) * 0.95;
                // Wet resonant flipper resonance (~380->140 Hz)
                double wetFreq = 145.0 + 260.0 * Math.Exp(-dt * 34.0);
                double wetBody = Math.Sin(2.0 * Math.PI * wetFreq * dt) * Math.Exp(-dt * 26.0) * 0.85;
                // Deep punchy thump (~110->48 Hz)
                double subFreq = 48.0 + 75.0 * Math.Exp(-dt * 28.0);
                double thump = Math.Sin(2.0 * Math.PI * subFreq * dt) * Math.Exp(-dt * 18.0) * 0.70;
                impact = Math.Tanh((crack + wetBody + thump) * 1.45);
            }

            mono[i] = whoosh + impact;
        }

        NormalizeAndWriteMonoWav(path, mono, 0.95);
    }

    // Epic Double-Flipper Mega-Smack KO impact (heavy double-slap + sub-bass boom + dizzy knockout stars!)
    static void GenerateSealKnockoutSlam(string path)
    {
        double dur = 1.15;
        int n = (int)(dur * SampleRate);
        double[] left = new double[n];
        double[] right = new double[n];
        Random rng = new Random(9022);

        double phaseBoom = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double noiseL = rng.NextDouble() * 2.0 - 1.0;
            double noiseR = rng.NextDouble() * 2.0 - 1.0;

            // Stereo twin flipper clap (slight 14ms stereo spread for MASSIVE width!)
            double clapL = noiseL * Math.Exp(-t * 32.0) * 1.05;
            double dtR = Math.Max(0.0, t - 0.014);
            double clapR = (t >= 0.014 ? noiseR * Math.Exp(-dtR * 32.0) * 1.05 : 0.0);

            // Wet comic double-smack body + massive cinematic sub-bass KO drop
            double boomFreq = 38.0 + 140.0 * Math.Exp(-t * 14.0);
            phaseBoom += 2.0 * Math.PI * boomFreq / SampleRate;
            double boom = Math.Sin(phaseBoom) * Math.Exp(-t * 4.5) * 1.15;
            double punch = Math.Sin(2.0 * Math.PI * (220.0 * Math.Exp(-t * 22.0) + 90.0) * t) * Math.Exp(-t * 15.0) * 0.65;

            // Brief comedic knockout dizzy ring / boxing-bell shimmer (0.06s..1.10s)
            double ring = 0;
            if (t > 0.05)
            {
                double rt = t - 0.05;
                double wob = 1.0 + 0.025 * Math.Sin(2.0 * Math.PI * 11.0 * rt);
                double env = Math.Min(1.0, rt / 0.02) * Math.Exp(-rt * 2.8) * 0.28;
                ring = (Math.Sin(2.0 * Math.PI * 988.0 * wob * rt) * 0.6
                      + Math.Sin(2.0 * Math.PI * 1480.0 * wob * rt) * 0.35
                      + Math.Sin(2.0 * Math.PI * 2217.0 * rt) * 0.2) * env;
            }

            left[i] = Math.Tanh((clapL + boom + punch) * 1.35) + ring * (0.8 + 0.2 * Math.Sin(2.0 * Math.PI * 6.0 * t));
            right[i] = Math.Tanh((clapR + boom + punch) * 1.35) + ring * (0.8 - 0.2 * Math.Sin(2.0 * Math.PI * 6.0 * t));
        }

        NormalizeAndWriteStereoWav(path, left, right, 0.96);
    }

    // Adorable squeaky baby-seal plush toy sound ("Squeak-Arf!") when picking up the Plush Baby Seal!
    static void GenerateSealPlushSqueak(string path)
    {
        double dur = 0.44;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(9033);

        void AddSqueak(double startSec, double durS, double fStart, double fPeak, double fEnd)
        {
            int s0 = (int)(startSec * SampleRate);
            int len = (int)(durS * SampleRate);
            double phase = 0;
            for (int i = 0; i < len && s0 + i < n; i++)
            {
                double t = (double)i / SampleRate;
                double u = t / durS;
                double f = u < 0.45
                    ? fStart + (fPeak - fStart) * Math.Sin((u / 0.45) * Math.PI * 0.5)
                    : fPeak + (fEnd - fPeak) * ((u - 0.45) / 0.55);
                phase += 2.0 * Math.PI * f / SampleRate;
                double env = Math.Min(1.0, t / 0.012) * Math.Sin(Math.PI * Math.Pow(u, 0.85));
                double tone = 0.65 * Math.Sin(phase) + 0.25 * Math.Sin(2 * phase) + 0.12 * Math.Sin(3 * phase);
                double breath = (rng.NextDouble() * 2.0 - 1.0) * 0.06;
                mono[s0 + i] += (tone + breath) * env * 0.85;
            }
        }
        // Cute double plushie squeak ("Pee-eep!")
        AddSqueak(0.00, 0.17, 780, 1480, 1020);
        AddSqueak(0.19, 0.22, 920, 1740, 1180);

        NormalizeAndWriteMonoWav(path, mono, 0.88);
    }

    // Cute rubbery plushie bounce-squeak ("Boing-Peep!") when thrown onto stairs or floor!
    static void GenerateSealPlushBounce(string path)
    {
        double dur = 0.26;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double u = t / dur;
            double f = 560.0 + 980.0 * Math.Sin(Math.PI * Math.Pow(u, 0.65));
            phase += 2.0 * Math.PI * f / SampleRate;
            double env = Math.Min(1.0, t / 0.008) * Math.Exp(-t * 11.0);
            double thump = Math.Sin(2.0 * Math.PI * (140.0 * Math.Exp(-t * 25.0) + 65.0) * t) * Math.Exp(-t * 30.0) * 0.45;
            double squeak = (0.7 * Math.Sin(phase) + 0.25 * Math.Sin(2 * phase)) * env * 0.80;
            mono[i] = thump + squeak;
        }
        NormalizeAndWriteMonoWav(path, mono, 0.86);
    }

    // Futuristic hoverboard turbo drift screech/boost whoosh when Mama Seal corners hard!
    static void GenerateSealDriftWhoosh(string path)
    {
        double dur = 0.48;
        int n = (int)(dur * SampleRate);
        double[] mono = new double[n];
        Random rng = new Random(9044);
        double phase = 0;
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double u = t / dur;
            double f = 320.0 + 460.0 * Math.Sin(Math.PI * u);
            phase += 2.0 * Math.PI * f / SampleRate;
            double raw = rng.NextDouble() * 2.0 - 1.0;
            lp = lp * 0.78 + raw * 0.22;
            double env = Math.Sin(Math.PI * u);
            double whine = (0.45 * Math.Sin(phase) + 0.25 * Math.Sin(2 * phase)) * env * 0.55;
            double tire = (raw - lp) * env * 0.40;
            mono[i] = whine + tire;
        }
        NormalizeAndWriteMonoWav(path, mono, 0.84);
    }

    static void NormalizeAndWriteMonoWav(string path, double[] samples, double targetPeak)
    {
        double peak = 1e-9;
        for (int i = 0; i < samples.Length; i++) peak = Math.Max(peak, Math.Abs(samples[i]));
        double scale = targetPeak / peak;

        using var fs = new FileStream(path, FileMode.Create);
        using var bw = new BinaryWriter(fs);
        int dataBytes = samples.Length * 2;
        WriteWavHeader(bw, 1, SampleRate, 16, dataBytes);
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)Math.Round(Clamp(samples[i] * scale, -1.0, 1.0) * 32767.0);
            bw.Write(s);
        }
    }

    static void NormalizeAndWriteStereoWav(string path, double[] left, double[] right, double targetPeak)
    {
        double peak = 1e-9;
        for (int i = 0; i < left.Length; i++)
        {
            peak = Math.Max(peak, Math.Abs(left[i]));
            peak = Math.Max(peak, Math.Abs(right[i]));
        }
        double scale = targetPeak / peak;

        using var fs = new FileStream(path, FileMode.Create);
        using var bw = new BinaryWriter(fs);
        int dataBytes = left.Length * 4;
        WriteWavHeader(bw, 2, SampleRate, 16, dataBytes);
        for (int i = 0; i < left.Length; i++)
        {
            short sl = (short)Math.Round(Clamp(left[i] * scale, -1.0, 1.0) * 32767.0);
            short sr = (short)Math.Round(Clamp(right[i] * scale, -1.0, 1.0) * 32767.0);
            bw.Write(sl);
            bw.Write(sr);
        }
    }

    static void WriteWavHeader(BinaryWriter bw, short channels, int sampleRate, short bitsPerSample, int dataBytes)
    {
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(sampleRate * channels * bitsPerSample / 8);
        bw.Write((short)(channels * bitsPerSample / 8));
        bw.Write(bitsPerSample);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
    }
}
