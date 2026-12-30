using System;
using System.IO;
using UnityEngine;

namespace AlpineShred
{
    public struct ClipAuditMetrics
    {
        public string Name;
        public float LengthSeconds;
        public int Channels;
        public int Frequency;
        public float Rms;
        public float Peak;
        public bool HasInvalidSamples;
    }

    /// <summary>
    /// Zero-dependency, studio-quality procedural 44.1 kHz DSP sound bank for Alpine Shred.
    /// Generates seamless snow carving, alpine wind, metallic rail grind, seismic avalanche rumble,
    /// an energizing 132 BPM SSX-style arcade soundtrack loop, and punchy one-shot arcade SFX.
    /// </summary>
    public static class AlpineSoundSynth
    {
        public const int SampleRate = 44100;

        // ============================================================ CONTINUOUS LOOPS
        public static AudioClip CreateSnowCarveLoop()
        {
            int len = Mathf.RoundToInt(SampleRate * 2.5f);
            float[] data = new float[len];
            var rng = new System.Random(101);
            float b0 = 0, b1 = 0, b2 = 0;
            Biquad bp = Biquad.BandPass(2200f, 1.3f, SampleRate);
            Biquad lp = Biquad.LowPass(420f, 0.8f, SampleRate);

            for (int i = 0; i < len; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Pink-ish snow spectrum
                b0 = 0.997f * b0 + w * 0.029f;
                b1 = 0.985f * b1 + w * 0.032f;
                b2 = 0.950f * b2 + w * 0.048f;
                float pink = b0 + b1 + b2 + w * 0.14f;

                float t = (float)i / SampleRate;
                float grain = 0.86f + 0.14f * Mathf.Sin(t * 2f * Mathf.PI * 3.2f) * Mathf.Cos(t * 2f * Mathf.PI * 7.6f);
                float crispEdge = bp.Process(w) * 0.65f;
                float snowBody = lp.Process(pink) * 0.95f;
                data[i] = SoftClip((crispEdge + snowBody) * grain * 1.15f);
            }
            MakeSeamlessLoop(data, SampleRate / 10);
            NormalizePeak(data, 0.78f);
            return BuildMonoClip("SnowCarveLoop", data);
        }

        public static AudioClip CreateWindRushLoop()
        {
            int len = Mathf.RoundToInt(SampleRate * 3.0f);
            float[] data = new float[len];
            var rng = new System.Random(202);
            Biquad bpLow = Biquad.BandPass(420f, 1.1f, SampleRate);
            Biquad bpHigh = Biquad.BandPass(1150f, 1.6f, SampleRate);

            for (int i = 0; i < len; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float t = (float)i / SampleRate;
                float swell = 0.72f + 0.28f * Mathf.Sin(t * 2f * Mathf.PI * (2f / 3f));
                float shimmer = 0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * 1.0f + 1.1f);
                float s = bpLow.Process(w) * 1.15f * swell + bpHigh.Process(w) * 0.38f * shimmer;
                data[i] = SoftClip(s * 1.25f);
            }
            MakeSeamlessLoop(data, SampleRate / 8);
            NormalizePeak(data, 0.72f);
            return BuildMonoClip("WindRushLoop", data);
        }

        public static AudioClip CreateRailGrindLoop()
        {
            int len = Mathf.RoundToInt(SampleRate * 1.6f);
            float[] data = new float[len];
            var rng = new System.Random(303);
            Biquad bp = Biquad.BandPass(3100f, 2.4f, SampleRate);
            Biquad hp = Biquad.BandPass(1450f, 3.2f, SampleRate);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float scrape = bp.Process(w) * 0.85f + hp.Process(w) * 0.55f;
                // Subtle metallic steel resonance
                float ring = Mathf.Sin(2f * Mathf.PI * 980f * t + 0.5f * Mathf.Sin(2f * Mathf.PI * 245f * t)) * 0.14f
                           + Mathf.Sin(2f * Mathf.PI * 1840f * t) * 0.08f;
                float grit = 0.84f + 0.16f * Mathf.Sin(2f * Mathf.PI * 17.5f * t);
                data[i] = SoftClip((scrape + ring) * grit * 1.3f);
            }
            MakeSeamlessLoop(data, SampleRate / 12);
            NormalizePeak(data, 0.76f);
            return BuildMonoClip("RailGrindLoop", data);
        }

        public static AudioClip CreateAvalancheRumbleLoop()
        {
            int len = Mathf.RoundToInt(SampleRate * 3.0f);
            float[] data = new float[len];
            var rng = new System.Random(404);
            Biquad subLp = Biquad.LowPass(105f, 0.9f, SampleRate);
            Biquad roarBp = Biquad.BandPass(380f, 0.75f, SampleRate);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sub = subLp.Process(w) * 2.2f + Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.22f
                          + Mathf.Sin(2f * Mathf.PI * 63f * t + 0.7f) * 0.16f;
                float roar = roarBp.Process(w) * 1.15f;
                float surge = 0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * (2f / 3f) * t);
                data[i] = SoftClip((sub + roar) * surge * 1.15f);
            }
            MakeSeamlessLoop(data, SampleRate / 8);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("AvalancheRumbleLoop", data);
        }

        /// <summary>
        /// High-energy 132 BPM, 8-bar stereo SSX-style big-beat / electronic snowboarding soundtrack loop.
        /// Warm detuned synth bass, punchy kick/snare/hi-hat breakbeat, uplifting arpeggios & chord stabs.
        /// </summary>
        public static AudioClip CreateSoundtrackLoop()
        {
            const float bpm = 132f;
            const float secPerBeat = 60f / bpm;
            const float secPer16th = secPerBeat * 0.25f;
            const int totalBars = 8;
            const int total16ths = totalBars * 16; // 128 steps
            float totalSec = total16ths * secPer16th;
            int totalFrames = Mathf.RoundToInt(totalSec * SampleRate);

            float[] left = new float[totalFrames];
            float[] right = new float[totalFrames];
            var rng = new System.Random(1337);

            // Upbeat D minor / F major SSX progression (2 bars each): Dm -> Bb -> F -> C
            float[] bassRoots = { 73.42f, 73.42f, 58.27f, 58.27f, 87.31f, 87.31f, 65.41f, 65.41f }; // D2, Bb1, F2, C2
            float[][] chordNotes =
            {
                new[] { 293.66f, 349.23f, 440.00f, 523.25f }, // Dm7
                new[] { 233.08f, 293.66f, 349.23f, 440.00f }, // Bbmaj7
                new[] { 261.63f, 349.23f, 440.00f, 523.25f }, // F
                new[] { 261.63f, 329.63f, 392.00f, 493.88f }  // Cmaj7
            };
            int[] arpOrder = { 0, 1, 2, 3, 2, 1, 3, 2, 0, 2, 1, 3, 2, 3, 1, 2 };

            // 1. Drums (Punchy Big-Beat Breakbeat)
            for (int step = 0; step < total16ths; step++)
            {
                int sInBar = step % 16;
                int startFrame = Mathf.RoundToInt(step * secPer16th * SampleRate);

                // Kick on 0, 6, 10 (classic driving big-beat bounce!) + fill on bar 8 step 14
                if (sInBar == 0 || sInBar == 6 || sInBar == 10 || (step == total16ths - 2))
                {
                    AddKick(left, right, startFrame, sInBar == 0 ? 0.88f : 0.72f);
                }
                // Crisp snare on 4, 12 + ghost snare on 15
                if (sInBar == 4 || sInBar == 12)
                {
                    AddSnare(left, right, startFrame, 0.62f, rng);
                }
                else if (sInBar == 15 && (step / 16) % 2 == 1)
                {
                    AddSnare(left, right, startFrame, 0.28f, rng);
                }
                // Driving 16th hi-hats with open-hat shimmer on off-beats (2, 10, 14)
                bool openHat = (sInBar == 2 || sInBar == 14);
                float hatAmp = openHat ? 0.22f : ((sInBar % 2 == 0) ? 0.16f : 0.10f);
                AddHiHat(left, right, startFrame, hatAmp, openHat ? 0.11f : 0.035f, rng, (sInBar % 2 == 0) ? -0.18f : 0.18f);
            }

            // 2. Bouncy Octave Synth Bassline
            for (int step = 0; step < total16ths; step++)
            {
                int bar = step / 16;
                int sInBar = step % 16;
                // Syncopated pumping octave pattern
                if (sInBar == 1 || sInBar == 5 || sInBar == 9 || sInBar == 13) continue;
                float root = bassRoots[bar];
                bool octaveUp = (sInBar == 2 || sInBar == 7 || sInBar == 10 || sInBar == 14);
                float freq = octaveUp ? root * 2f : root;
                int startFrame = Mathf.RoundToInt(step * secPer16th * SampleRate);
                float dur = (sInBar % 4 == 0) ? secPer16th * 1.65f : secPer16th * 0.92f;
                AddBassNote(left, right, startFrame, freq, dur, 0.42f);
            }

            // 3. Uplifting Stereo Arpeggio Synth + Warm Chord Stabs
            for (int step = 0; step < total16ths; step++)
            {
                int bar = step / 16;
                int sInBar = step % 16;
                float[] chord = chordNotes[bar / 2];
                int startFrame = Mathf.RoundToInt(step * secPer16th * SampleRate);

                // Warm stereo chord stab on beat 1 & upbeat syncopation on step 6
                if (sInBar == 0 || sInBar == 6)
                {
                    float stabDur = (sInBar == 0) ? secPer16th * 4.2f : secPer16th * 2.5f;
                    for (int n = 0; n < chord.Length; n++)
                    {
                        float pan = (n % 2 == 0) ? -0.35f : 0.35f;
                        AddWarmPadVoice(left, right, startFrame, chord[n], stabDur, 0.11f, pan);
                    }
                }

                // Bright energetic 16th arpeggio lead (with gentle filter sweep across the 8 bars!)
                if (sInBar != 4 && sInBar != 12) // leave clean pocket for snare punch
                {
                    float noteFreq = chord[arpOrder[sInBar]] * ((bar % 2 == 1 && sInBar >= 8) ? 2f : 1f);
                    float sweep = 0.55f + 0.45f * Mathf.Sin((float)step / total16ths * Mathf.PI);
                    float pan = Mathf.Sin(step * 0.85f) * 0.42f;
                    AddArpPluck(left, right, startFrame, noteFreq, secPer16th * 0.95f, 0.17f * sweep, pan);
                }
            }

            // Gentle master warmth & safe headroom (zero clipping!)
            Biquad warmL = Biquad.LowPass(10500f, 0.707f, SampleRate);
            Biquad warmR = Biquad.LowPass(10500f, 0.707f, SampleRate);
            for (int i = 0; i < totalFrames; i++)
            {
                left[i] = SoftClip(warmL.Process(left[i]) * 0.88f);
                right[i] = SoftClip(warmR.Process(right[i]) * 0.88f);
            }
            MakeSeamlessLoop(left, SampleRate / 25);
            MakeSeamlessLoop(right, SampleRate / 25);

            float[] stereo = new float[totalFrames * 2];
            float peak = 0.0001f;
            for (int i = 0; i < totalFrames; i++)
            {
                float a = Mathf.Abs(left[i]);
                float b = Mathf.Abs(right[i]);
                if (a > peak) peak = a;
                if (b > peak) peak = b;
            }
            float scale = 0.86f / peak;
            for (int i = 0; i < totalFrames; i++)
            {
                stereo[i * 2] = left[i] * scale;
                stereo[i * 2 + 1] = right[i] * scale;
            }

            AudioClip clip = AudioClip.Create("SoundtrackLoop", totalFrames, 2, SampleRate, false);
            clip.SetData(stereo, 0);
            return clip;
        }

        // ============================================================ ONE-SHOT ARCADE SFX
        public static AudioClip CreateOlliePop()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.22f);
            float[] data = new float[len];
            var rng = new System.Random(501);
            Biquad bp = Biquad.BandPass(1600f, 1.4f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 24f);
                float freq = Mathf.Lerp(260f, 95f, Mathf.Clamp01(t / 0.09f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float pop = Mathf.Sin(phase) * env * 0.85f;
                float snap = bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-t * 38f) * 0.7f;
                data[i] = SoftClip(pop + snap);
            }
            ApplyFadeEdges(data, 64, 400);
            NormalizePeak(data, 0.86f);
            return BuildMonoClip("OlliePop", data);
        }

        public static AudioClip CreateBigAirWhoosh()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.65f);
            float[] data = new float[len];
            var rng = new System.Random(502);
            Biquad lp = Biquad.LowPass(1800f, 0.9f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float env = Mathf.Sin(u * Mathf.PI);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float freq = Mathf.Lerp(240f, 760f, u * u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float air = lp.Process(w) * env * 0.8f;
                float lift = Mathf.Sin(phase) * env * 0.25f;
                data[i] = SoftClip(air + lift);
            }
            ApplyFadeEdges(data, 128, 600);
            NormalizePeak(data, 0.82f);
            return BuildMonoClip("BigAirWhoosh", data);
        }

        public static AudioClip CreateLandingThump()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.34f);
            float[] data = new float[len];
            var rng = new System.Random(503);
            Biquad lp = Biquad.LowPass(550f, 0.9f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(130f, 44f, Mathf.Clamp01(t / 0.14f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 14f) * 1.1f;
                float puff = lp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-t * 11f) * 0.75f;
                data[i] = SoftClip(thud + puff);
            }
            ApplyFadeEdges(data, 64, 500);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("LandingThump", data);
        }

        public static AudioClip CreateTrickChime()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.58f);
            float[] data = new float[len];
            float[] notes = { 587.33f, 880.00f, 1174.66f, 1318.51f }; // D5, A5, D6, E6 bright arcade sparkle
            for (int n = 0; n < notes.Length; n++)
            {
                int offset = Mathf.RoundToInt(n * 0.042f * SampleRate);
                float f = notes[n];
                for (int i = offset; i < len; i++)
                {
                    float t = (float)(i - offset) / SampleRate;
                    float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 6.5f);
                    float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f
                               + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.22f * Mathf.Exp(-t * 9f);
                    data[i] += tone * env * 0.42f;
                }
            }
            for (int i = 0; i < len; i++) data[i] = SoftClip(data[i]);
            ApplyFadeEdges(data, 64, 800);
            NormalizePeak(data, 0.85f);
            return BuildMonoClip("TrickChime", data);
        }

        public static AudioClip CreateGrabLock()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.20f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 19f);
                float s = Mathf.Sin(2f * Mathf.PI * 740f * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * 1108.73f * t) * 0.45f;
                data[i] = SoftClip(s * env);
            }
            ApplyFadeEdges(data, 48, 300);
            NormalizePeak(data, 0.80f);
            return BuildMonoClip("GrabLock", data);
        }

        public static AudioClip CreateBoostIgnite()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.72f);
            float[] data = new float[len];
            var rng = new System.Random(504);
            Biquad bp = Biquad.BandPass(900f, 0.9f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / len;
                float env = Mathf.Min(1f, t / 0.03f) * Mathf.Exp(-t * 3.8f);
                float subFreq = Mathf.Lerp(110f, 52f, Mathf.Clamp01(t / 0.25f));
                phase += 2f * Mathf.PI * subFreq / SampleRate;
                float sub = Mathf.Sin(phase) * Mathf.Exp(-t * 8f) * 0.85f;
                float jet = bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * env * 1.1f;
                float turbine = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 920f, u) * t) * env * 0.28f;
                data[i] = SoftClip(sub + jet + turbine);
            }
            ApplyFadeEdges(data, 64, 900);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("BoostIgnite", data);
        }

        public static AudioClip CreateUberFanfare()
        {
            int len = Mathf.RoundToInt(SampleRate * 1.15f);
            float[] data = new float[len];
            float[] freqs = { 293.66f, 440.00f, 587.33f, 880.00f }; // D4 -> A4 -> D5 -> A5 heroic brass fanfare!
            float[] starts = { 0.00f, 0.09f, 0.18f, 0.28f };
            Biquad lp = Biquad.LowPass(3200f, 0.8f, SampleRate);

            for (int n = 0; n < freqs.Length; n++)
            {
                int start = Mathf.RoundToInt(starts[n] * SampleRate);
                float f = freqs[n];
                for (int i = start; i < len; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * (n == 3 ? 2.4f : 4.2f));
                    float saw1 = Saw(f * t);
                    float saw2 = Saw(f * 1.006f * t);
                    data[i] += (saw1 + saw2) * 0.22f * env;
                }
            }
            for (int i = 0; i < len; i++) data[i] = SoftClip(lp.Process(data[i]) * 1.35f);
            ApplyFadeEdges(data, 64, 1500);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("UberFanfare", data);
        }

        public static AudioClip CreateCrashImpact()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.62f);
            float[] data = new float[len];
            var rng = new System.Random(505);
            Biquad lp = Biquad.LowPass(680f, 0.8f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(145f, 36f, Mathf.Clamp01(t / 0.22f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float hit = Mathf.Sin(phase) * Mathf.Exp(-t * 9f) * 1.2f;
                float crunch = lp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-t * 5.5f) * 1.05f;
                data[i] = SoftClip(hit + crunch);
            }
            ApplyFadeEdges(data, 64, 900);
            NormalizePeak(data, 0.90f);
            return BuildMonoClip("CrashImpact", data);
        }

        public static AudioClip CreateShoveHit()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.24f);
            float[] data = new float[len];
            var rng = new System.Random(506);
            Biquad bp = Biquad.BandPass(820f, 1.1f, SampleRate);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(210f, 65f, Mathf.Clamp01(t / 0.10f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float thwack = Mathf.Sin(phase) * Mathf.Exp(-t * 20f) * 1.1f;
                float slap = bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-t * 32f) * 0.9f;
                data[i] = SoftClip(thwack + slap);
            }
            ApplyFadeEdges(data, 48, 350);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("ShoveHit", data);
        }

        public static AudioClip CreateFinishFanfare()
        {
            int len = Mathf.RoundToInt(SampleRate * 1.85f);
            float[] data = new float[len];
            var rng = new System.Random(507);
            float[] chord = { 293.66f, 369.99f, 440.00f, 587.33f, 880.00f }; // Victorious D major!
            float[] starts = { 0.00f, 0.07f, 0.14f, 0.22f, 0.34f };
            Biquad lp = Biquad.LowPass(3800f, 0.75f, SampleRate);

            for (int n = 0; n < chord.Length; n++)
            {
                int start = Mathf.RoundToInt(starts[n] * SampleRate);
                float f = chord[n];
                for (int i = start; i < len; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = Mathf.Min(1f, t / 0.02f) * Mathf.Exp(-t * 1.65f);
                    float s = (Saw(f * t) + Saw(f * 1.005f * t) + Mathf.Sin(2f * Mathf.PI * f * t)) * 0.14f;
                    data[i] += s * env;
                }
            }
            // Celebratory firework pops at 0.45s, 0.85s, 1.25s
            float[] pops = { 0.45f, 0.85f, 1.25f };
            for (int p = 0; p < pops.Length; p++)
            {
                int start = Mathf.RoundToInt(pops[p] * SampleRate);
                int popLen = Mathf.RoundToInt(0.18f * SampleRate);
                for (int j = 0; j < popLen && start + j < len; j++)
                {
                    float t = (float)j / SampleRate;
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    data[start + j] += w * Mathf.Exp(-t * 24f) * 0.28f;
                }
            }
            for (int i = 0; i < len; i++) data[i] = SoftClip(lp.Process(data[i]) * 1.35f);
            ApplyFadeEdges(data, 64, 2200);
            NormalizePeak(data, 0.88f);
            return BuildMonoClip("FinishFanfare", data);
        }

        // ============================================================ AUDIT & WAV EXPORT
        public static ClipAuditMetrics AuditClip(AudioClip clip)
        {
            var m = new ClipAuditMetrics
            {
                Name = clip != null ? clip.name : "null",
                LengthSeconds = clip != null ? clip.length : 0f,
                Channels = clip != null ? clip.channels : 0,
                Frequency = clip != null ? clip.frequency : 0
            };
            if (clip == null) { m.HasInvalidSamples = true; return m; }
            float[] buf = new float[clip.samples * clip.channels];
            clip.GetData(buf, 0);
            double sumSq = 0.0;
            float peak = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float v = buf[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { m.HasInvalidSamples = true; continue; }
                float a = Mathf.Abs(v);
                if (a > peak) peak = a;
                sumSq += (double)v * v;
            }
            m.Peak = peak;
            m.Rms = buf.Length > 0 ? Mathf.Sqrt((float)(sumSq / buf.Length)) : 0f;
            return m;
        }

        public static void ExportClipToWav(AudioClip clip, string path, float maxSeconds = 12f)
        {
            if (clip == null) return;
            int frames = Mathf.Min(clip.samples, Mathf.RoundToInt(maxSeconds * clip.frequency));
            int ch = clip.channels;
            float[] data = new float[frames * ch];
            clip.GetData(data, 0);

            int byteRate = clip.frequency * ch * 2;
            int dataBytes = frames * ch * 2;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)ch);
                bw.Write(clip.frequency);
                bw.Write(byteRate);
                bw.Write((short)(ch * 2));
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < data.Length; i++)
                {
                    short s = (short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767);
                    bw.Write(s);
                }
            }
        }

        // ============================================================ SYNTH VOICES & DSP HELPERS
        private static void AddKick(float[] l, float[] r, int start, float amp)
        {
            int len = Mathf.RoundToInt(SampleRate * 0.22f);
            float phase = 0f;
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 48f + 112f * Mathf.Exp(-t * 36f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 14f);
                float click = Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 140f) * 0.25f;
                float s = (Mathf.Sin(phase) * env + click) * amp;
                l[start + i] += s;
                r[start + i] += s;
            }
        }

        private static void AddSnare(float[] l, float[] r, int start, float amp, System.Random rng)
        {
            int len = Mathf.RoundToInt(SampleRate * 0.18f);
            Biquad bp = Biquad.BandPass(2400f, 0.9f, SampleRate);
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(225f, 155f, Mathf.Clamp01(t / 0.06f)) * t) * Mathf.Exp(-t * 24f);
                float snap = bp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-t * 18f);
                float s = (body * 0.65f + snap * 0.95f) * amp;
                l[start + i] += s;
                r[start + i] += s;
            }
        }

        private static void AddHiHat(float[] l, float[] r, int start, float amp, float dur, System.Random rng, float pan)
        {
            int len = Mathf.RoundToInt(SampleRate * dur);
            Biquad hp = Biquad.BandPass(8200f, 1.2f, SampleRate);
            float gl = amp * (0.5f - pan * 0.5f) * 1.4f;
            float gr = amp * (0.5f + pan * 0.5f) * 1.4f;
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t / (dur * 0.35f));
                float s = hp.Process((float)(rng.NextDouble() * 2.0 - 1.0)) * env;
                l[start + i] += s * gl;
                r[start + i] += s * gr;
            }
        }

        private static void AddBassNote(float[] l, float[] r, int start, float freq, float dur, float amp)
        {
            int len = Mathf.RoundToInt(SampleRate * dur);
            Biquad lp = Biquad.LowPass(580f, 1.3f, SampleRate);
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 5.2f) * Mathf.Clamp01((dur - t) / 0.015f);
                float s = lp.Process((Saw(freq * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f)) * env * amp;
                l[start + i] += s;
                r[start + i] += s;
            }
        }

        private static void AddWarmPadVoice(float[] l, float[] r, int start, float freq, float dur, float amp, float pan)
        {
            int len = Mathf.RoundToInt(SampleRate * dur);
            Biquad lp = Biquad.LowPass(1950f, 0.8f, SampleRate);
            float gl = amp * (0.5f - pan * 0.5f) * 1.4f;
            float gr = amp * (0.5f + pan * 0.5f) * 1.4f;
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 2.8f) * Mathf.Clamp01((dur - t) / 0.025f);
                float raw = (Saw(freq * t) + Saw(freq * 1.005f * t) + Triangle(freq * 0.5f * t)) * 0.45f;
                float s = lp.Process(raw) * env;
                l[start + i] += s * gl;
                r[start + i] += s * gr;
            }
        }

        private static void AddArpPluck(float[] l, float[] r, int start, float freq, float dur, float amp, float pan)
        {
            int len = Mathf.RoundToInt(SampleRate * dur);
            Biquad lp = Biquad.LowPass(2800f, 1.1f, SampleRate);
            float gl = amp * (0.5f - pan * 0.5f) * 1.4f;
            float gr = amp * (0.5f + pan * 0.5f) * 1.4f;
            for (int i = 0; i < len && start + i < l.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 9.5f);
                float raw = Triangle(freq * t) * 0.6f + Saw(freq * 1.003f * t) * 0.4f;
                float s = lp.Process(raw) * env;
                l[start + i] += s * gl;
                r[start + i] += s * gr;
            }
        }

        private static float Saw(float cycles)
        {
            float frac = cycles - Mathf.Floor(cycles);
            return frac * 2f - 1f;
        }

        private static float Triangle(float cycles)
        {
            float frac = cycles - Mathf.Floor(cycles);
            return 1f - 4f * Mathf.Abs(frac - 0.5f);
        }

        private static float SoftClip(float x)
        {
            if (x > 2.5f) return 0.986f;
            if (x < -2.5f) return -0.986f;
            float e = Mathf.Exp(2f * x);
            return (e - 1f) / (e + 1f);
        }

        private static void MakeSeamlessLoop(float[] data, int fadeSamples)
        {
            int n = Mathf.Min(fadeSamples, data.Length / 4);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float a = data[i];
                float b = data[data.Length - n + i];
                data[i] = Mathf.Lerp(b, a, t);
                data[data.Length - n + i] = data[i];
            }
        }

        private static void ApplyFadeEdges(float[] data, int fadeIn, int fadeOut)
        {
            int fi = Mathf.Min(fadeIn, data.Length / 4);
            int fo = Mathf.Min(fadeOut, data.Length / 3);
            for (int i = 0; i < fi; i++) data[i] *= (float)i / fi;
            for (int i = 0; i < fo; i++) data[data.Length - 1 - i] *= (float)i / fo;
        }

        private static void NormalizePeak(float[] data, float targetPeak)
        {
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++)
            {
                float a = Mathf.Abs(data[i]);
                if (a > peak) peak = a;
            }
            float s = targetPeak / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= s;
        }

        private static AudioClip BuildMonoClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private struct Biquad
        {
            private float _b0, _b1, _b2, _a1, _a2;
            private float _z1, _z2;

            public static Biquad LowPass(float freq, float q, float sr)
            {
                float w0 = 2f * Mathf.PI * Mathf.Clamp(freq, 20f, sr * 0.45f) / sr;
                float cosW = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;
                return new Biquad
                {
                    _b0 = ((1f - cosW) * 0.5f) / a0,
                    _b1 = (1f - cosW) / a0,
                    _b2 = ((1f - cosW) * 0.5f) / a0,
                    _a1 = (-2f * cosW) / a0,
                    _a2 = (1f - alpha) / a0
                };
            }

            public static Biquad BandPass(float freq, float q, float sr)
            {
                float w0 = 2f * Mathf.PI * Mathf.Clamp(freq, 20f, sr * 0.45f) / sr;
                float cosW = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;
                return new Biquad
                {
                    _b0 = alpha / a0,
                    _b1 = 0f,
                    _b2 = -alpha / a0,
                    _a1 = (-2f * cosW) / a0,
                    _a2 = (1f - alpha) / a0
                };
            }

            public float Process(float x)
            {
                float y = _b0 * x + _z1;
                _z1 = _b1 * x - _a1 * y + _z2;
                _z2 = _b2 * x - _a2 * y;
                return y;
            }
        }
    }
}
