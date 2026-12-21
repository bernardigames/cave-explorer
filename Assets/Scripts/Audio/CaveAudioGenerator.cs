using System;
using UnityEngine;

namespace CaveExplorer
{
    /// <summary>
    /// Pure C# runtime procedural audio synthesizer for dark, atmospheric subterranean soundscapes.
    /// Generates all clips via <see cref="AudioClip.Create"/> at 44100 Hz with zero external audio assets.
    /// </summary>
    public static class CaveAudioGenerator
    {
        public const int SampleRate = 44100;

        /// <summary>
        /// Creates a ~9-second seamless stereo subterranean cave ambience loop:
        /// deep low-pass filtered brown/pink wind with slow cavernous modal resonance.
        /// </summary>
        public static AudioClip CreateCaveAmbienceClip()
        {
            const float duration = 9.0f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);
            int fadeSamples = Mathf.RoundToInt(1.25f * SampleRate);
            int genSamples = totalSamples + fadeSamples;

            var rng = new System.Random(104729);
            var pinkL = new PinkNoiseState();
            var pinkR = new PinkNoiseState();
            float brownL = 0f;
            float brownR = 0f;

            var lpWindL = new BiquadFilter();
            var lpWindR = new BiquadFilter();
            var bpRumbleL = new BiquadFilter();
            var bpRumbleR = new BiquadFilter();
            var bpAirL = new BiquadFilter();
            var bpAirR = new BiquadFilter();

            lpWindL.SetLowPass(175f, 0.707f, SampleRate);
            lpWindR.SetLowPass(165f, 0.707f, SampleRate);
            bpRumbleL.SetBandPass(62f, 2.4f, SampleRate);
            bpRumbleR.SetBandPass(66f, 2.4f, SampleRate);
            bpAirL.SetBandPass(340f, 1.8f, SampleRate);
            bpAirR.SetBandPass(315f, 1.8f, SampleRate);

            float[] left = new float[genSamples];
            float[] right = new float[genSamples];

            float twoPi = Mathf.PI * 2f;
            // Loop-aligned LFO frequencies (exact integer cycles per loop duration)
            float lfoFreq1 = 1f / duration;
            float lfoFreq2 = 2f / duration;

            for (int i = 0; i < genSamples; i++)
            {
                float t = (float)i / SampleRate;
                float wL = NextWhite(rng);
                float wR = NextWhite(rng);

                // Leaky brown noise (sub-bass cavern weight)
                brownL = Mathf.Clamp((brownL + wL * 0.035f) * 0.9965f, -1f, 1f);
                brownR = Mathf.Clamp((brownR + wR * 0.035f) * 0.9965f, -1f, 1f);

                float pL = pinkL.Process(wL);
                float pR = pinkR.Process(wR);

                // Slow organic subterranean draft swells
                float swellL = 0.72f + 0.18f * Mathf.Sin(twoPi * lfoFreq1 * t) + 0.10f * Mathf.Sin(twoPi * lfoFreq2 * t + 1.1f);
                float swellR = 0.72f + 0.18f * Mathf.Sin(twoPi * lfoFreq1 * t + 0.8f) + 0.10f * Mathf.Sin(twoPi * lfoFreq2 * t + 2.3f);

                // Correlated subterranean core + subtle stereo width
                float sharedWind = lpWindL.Process((brownL * 0.65f + pL * 0.35f) * swellL);
                float diffWind = lpWindR.Process((brownR * 0.65f + pR * 0.35f) * swellR);

                float rumbleL = bpRumbleL.Process(brownL * 1.4f);
                float rumbleR = bpRumbleR.Process(brownR * 1.4f);

                float airSwell = 0.5f + 0.5f * Mathf.Sin(twoPi * lfoFreq1 * t + 0.4f);
                float airL = bpAirL.Process(pL) * 0.14f * airSwell;
                float airR = bpAirR.Process(pR) * 0.14f * (1f - 0.3f * airSwell);

                left[i] = sharedWind * 0.65f + diffWind * 0.35f + rumbleL * 0.55f + airL;
                right[i] = diffWind * 0.65f + sharedWind * 0.35f + rumbleR * 0.55f + airR;
            }

            float[] loopL = MakeSeamlessLoop(left, totalSamples, fadeSamples);
            float[] loopR = MakeSeamlessLoop(right, totalSamples, fadeSamples);

            NormalizeStereo(loopL, loopR, 0.42f);

            float[] interleaved = new float[totalSamples * 2];
            for (int i = 0; i < totalSamples; i++)
            {
                interleaved[i * 2] = loopL[i];
                interleaved[i * 2 + 1] = loopR[i];
            }

            AudioClip clip = AudioClip.Create("CaveAmbience_Loop", totalSamples, 2, SampleRate, false);
            clip.SetData(interleaved, 0);
            return clip;
        }

        /// <summary>
        /// Creates realistic cavern water-drip clips featuring an upward-chirping Minnaert bubble plink
        /// followed by a multi-tap darkening cave-echo tail.
        /// </summary>
        public static AudioClip[] CreateWaterDripClips(int variants = 4)
        {
            variants = Mathf.Max(1, variants);
            var clips = new AudioClip[variants];

            for (int v = 0; v < variants; v++)
            {
                var rng = new System.Random(21017 + v * 7919);
                const float duration = 1.45f;
                int totalSamples = Mathf.RoundToInt(duration * SampleRate);

                float baseFreq = 680f + (float)rng.NextDouble() * 580f;
                float chirpAmount = 0.45f + (float)rng.NextDouble() * 0.30f;
                float decayTime = 0.016f + (float)rng.NextDouble() * 0.012f;

                // Synthesize dry drip first
                int drySamples = Mathf.RoundToInt(0.12f * SampleRate);
                float[] dry = new float[drySamples];
                var splashBp = new BiquadFilter();
                splashBp.SetBandPass(baseFreq * 2.1f, 3.0f, SampleRate);

                float phase = 0f;
                for (int i = 0; i < drySamples; i++)
                {
                    float t = (float)i / SampleRate;

                    // Fast attack, exponential bubble decay
                    float env = Mathf.Min(1f, t / 0.0018f) * Mathf.Exp(-t / decayTime);
                    // Minnaert bubble frequency rises slightly as the cavity closes
                    float instFreq = baseFreq * (1f + chirpAmount * (1f - Mathf.Exp(-t / 0.011f)));
                    phase += Mathf.PI * 2f * instFreq / SampleRate;

                    float plink = Mathf.Sin(phase) * env;
                    // Subtle second harmonic for glassy cavern water tone
                    float overtone = Mathf.Sin(phase * 2.02f) * env * 0.16f * Mathf.Exp(-t / 0.008f);
                    // Tiny initial surface-impact transient
                    float splash = splashBp.Process(NextWhite(rng)) * Mathf.Exp(-t / 0.0035f) * 0.25f;

                    dry[i] = plink + overtone + splash;
                }

                // Multi-tap subterranean echo tail with progressive high-frequency damping
                float[] wet = new float[totalSamples];
                Array.Copy(dry, 0, wet, 0, Mathf.Min(dry.Length, wet.Length));

                float[] tapDelays = { 0.075f, 0.145f, 0.235f, 0.345f, 0.485f, 0.650f, 0.840f, 1.040f };
                float[] tapGains = { 0.46f, 0.34f, 0.25f, 0.18f, 0.13f, 0.09f, 0.055f, 0.03f };
                float[] tapCutoffs = { 3400f, 2600f, 2000f, 1550f, 1200f, 950f, 750f, 600f };

                for (int tap = 0; tap < tapDelays.Length; tap++)
                {
                    float jitter = ((float)rng.NextDouble() - 0.5f) * 0.018f;
                    int offset = Mathf.RoundToInt(Mathf.Max(0.02f, tapDelays[tap] + jitter) * SampleRate);
                    float gain = tapGains[tap] * (0.88f + 0.24f * (float)rng.NextDouble());

                    var tapLp = new BiquadFilter();
                    tapLp.SetLowPass(tapCutoffs[tap], 0.707f, SampleRate);

                    for (int i = 0; i < drySamples && (offset + i) < totalSamples; i++)
                    {
                        float filtered = tapLp.Process(dry[i]);
                        wet[offset + i] += filtered * gain;
                    }
                }

                // Gentle tail fade-out to ensure zero click at clip end
                ApplyEndFade(wet, Mathf.RoundToInt(0.08f * SampleRate));
                NormalizeMono(wet, 0.78f);

                AudioClip clip = AudioClip.Create($"WaterDrip_{v}", totalSamples, 1, SampleRate, false);
                clip.SetData(wet, 0);
                clips[v] = clip;
            }

            return clips;
        }

        /// <summary>
        /// Creates gravelly cave stone/dirt footstep clips combining a low damped heel thud
        /// with multi-grain gravel crunch transients.
        /// </summary>
        public static AudioClip[] CreateFootstepClips(int variants = 4)
        {
            variants = Mathf.Max(1, variants);
            var clips = new AudioClip[variants];

            for (int v = 0; v < variants; v++)
            {
                var rng = new System.Random(33409 + v * 4517);
                const float duration = 0.26f;
                int totalSamples = Mathf.RoundToInt(duration * SampleRate);
                float[] samples = new float[totalSamples];

                var pink = new PinkNoiseState();
                var crunchBp = new BiquadFilter();
                var gritHp = new BiquadFilter();
                var bodyLp = new BiquadFilter();

                float crunchFreq = 1350f + (float)rng.NextDouble() * 650f;
                crunchBp.SetBandPass(crunchFreq, 1.15f, SampleRate);
                gritHp.SetHighPass(3200f, 0.707f, SampleRate);
                bodyLp.SetLowPass(260f, 0.8f, SampleRate);

                // Pre-generate 6 micro-gravel crunch grain timings
                const int grainCount = 6;
                float[] grainTimes = new float[grainCount];
                float[] grainWidths = new float[grainCount];
                float[] grainAmps = new float[grainCount];
                for (int g = 0; g < grainCount; g++)
                {
                    grainTimes[g] = 0.012f + (float)rng.NextDouble() * 0.135f;
                    grainWidths[g] = 0.006f + (float)rng.NextDouble() * 0.014f;
                    grainAmps[g] = 0.45f + (float)rng.NextDouble() * 0.55f;
                }

                float thudStartFreq = 82f + (float)rng.NextDouble() * 22f;
                float thudEndFreq = 38f + (float)rng.NextDouble() * 10f;
                float thudPhase = 0f;

                for (int i = 0; i < totalSamples; i++)
                {
                    float t = (float)i / SampleRate;
                    float white = NextWhite(rng);
                    float p = pink.Process(white);

                    // Low heel impact thud
                    float thudEnv = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t / 0.036f);
                    float thudFreq = Mathf.Lerp(thudStartFreq, thudEndFreq, Mathf.Clamp01(t / 0.055f));
                    thudPhase += Mathf.PI * 2f * thudFreq / SampleRate;
                    float thud = (Mathf.Sin(thudPhase) * 0.75f + bodyLp.Process(p) * 0.55f) * thudEnv;

                    // Multi-grain gravel crunch envelope
                    float crunchEnv = 0f;
                    for (int g = 0; g < grainCount; g++)
                    {
                        float dt = (t - grainTimes[g]) / grainWidths[g];
                        crunchEnv += grainAmps[g] * Mathf.Exp(-0.5f * dt * dt);
                    }
                    float globalStepEnv = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t / 0.095f);

                    float crunch = crunchBp.Process(white) * crunchEnv * 0.52f;
                    float grit = gritHp.Process(white) * crunchEnv * globalStepEnv * 0.18f;

                    samples[i] = thud * 0.85f + crunch + grit;
                }

                ApplyEndFade(samples, Mathf.RoundToInt(0.025f * SampleRate));
                NormalizeMono(samples, 0.76f);

                AudioClip clip = AudioClip.Create($"Footstep_{v}", totalSamples, 1, SampleRate, false);
                clip.SetData(samples, 0);
                clips[v] = clip;
            }

            return clips;
        }

        /// <summary>
        /// Creates a crisp mechanical tactile flashlight switch click (broadband snap + metallic spring resonance).
        /// </summary>
        public static AudioClip CreateFlashlightClickClip(bool turningOn)
        {
            const float duration = 0.075f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[totalSamples];

            var rng = new System.Random(turningOn ? 50111 : 50227);
            var snapHp = new BiquadFilter();
            var housingBp = new BiquadFilter();

            snapHp.SetHighPass(turningOn ? 1800f : 1350f, 0.707f, SampleRate);
            housingBp.SetBandPass(turningOn ? 460f : 360f, 2.2f, SampleRate);

            float springFreq1 = turningOn ? 2550f : 1920f;
            float springFreq2 = turningOn ? 4150f : 3180f;
            float secondClickTime = turningOn ? 0.014f : 0.011f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextWhite(rng);

                // Primary mechanical detent transient
                float env1 = Mathf.Exp(-t / 0.0022f);
                // Secondary switch contact snap ~11-14ms later
                float t2 = t - secondClickTime;
                float env2 = t2 >= 0f ? Mathf.Exp(-t2 / 0.0018f) * 0.65f : 0f;

                float transient = snapHp.Process(white) * (env1 + env2) * 0.95f;
                float housing = housingBp.Process(white) * Mathf.Exp(-t / 0.012f) * 0.55f;

                float metalEnv = Mathf.Exp(-t / 0.0065f);
                float metal = (Mathf.Sin(Mathf.PI * 2f * springFreq1 * t) * 0.55f +
                               Mathf.Sin(Mathf.PI * 2f * springFreq2 * t) * 0.30f) * metalEnv * 0.35f;

                samples[i] = transient + housing + metal;
            }

            ApplyEndFade(samples, Mathf.RoundToInt(0.01f * SampleRate));
            NormalizeMono(samples, 0.82f);

            AudioClip clip = AudioClip.Create(turningOn ? "FlashlightClick_On" : "FlashlightClick_Off", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Creates a realistic soft torch ignition sound: sweeping flame whoosh + initial wood crackles.
        /// </summary>
        public static AudioClip CreateTorchIgniteClip()
        {
            const float duration = 0.88f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[totalSamples];

            var rng = new System.Random(61997);
            var pink = new PinkNoiseState();
            var lowWhoosh = new BiquadFilter();
            var midWhoosh = new BiquadFilter();
            var popHp = new BiquadFilter();

            lowWhoosh.SetBandPass(260f, 1.1f, SampleRate);
            midWhoosh.SetBandPass(740f, 1.25f, SampleRate);
            popHp.SetHighPass(2400f, 0.707f, SampleRate);

            // Initial wood/pitch crackle pops
            const int popCount = 9;
            float[] popTimes = new float[popCount];
            float[] popAmps = new float[popCount];
            for (int p = 0; p < popCount; p++)
            {
                popTimes[p] = 0.05f + (float)rng.NextDouble() * 0.58f;
                popAmps[p] = 0.30f + (float)rng.NextDouble() * 0.65f;
            }

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextWhite(rng);
                float pNoise = pink.Process(white);

                // Asymmetric flame bloom envelope: quick rise over 110ms, warm taper
                float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.11f));
                float decay = Mathf.Exp(-Mathf.Max(0f, t - 0.08f) / 0.28f);
                float whooshEnv = attack * decay;

                // Blend from brighter initial ignition rush to warmer low flame body
                float midWeight = Mathf.Exp(-t / 0.16f);
                float flame = lowWhoosh.Process(pNoise) * whooshEnv * 0.90f
                            + midWhoosh.Process(white) * whooshEnv * midWeight * 0.48f;

                float popEnv = 0f;
                for (int p = 0; p < popCount; p++)
                {
                    float dt = t - popTimes[p];
                    if (dt >= 0f && dt < 0.015f)
                    {
                        popEnv += popAmps[p] * Mathf.Exp(-dt / 0.0024f);
                    }
                }
                float crackle = popHp.Process(white) * popEnv * 0.45f;

                samples[i] = flame + crackle;
            }

            ApplyEndFade(samples, Mathf.RoundToInt(0.08f * SampleRate));
            NormalizeMono(samples, 0.80f);

            AudioClip clip = AudioClip.Create("TorchIgnite", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Creates a ~4-second seamless mono torch crackle loop: warm low-pass fire bed
        /// layered with stochastic soft wood pops, designed for 3D spatialized AudioSources.
        /// </summary>
        public static AudioClip CreateTorchCrackleLoopClip()
        {
            const float duration = 4.0f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);
            int fadeSamples = Mathf.RoundToInt(0.35f * SampleRate);
            int genSamples = totalSamples + fadeSamples;

            var rng = new System.Random(73301);
            var pink = new PinkNoiseState();
            float brown = 0f;

            var fireLp = new BiquadFilter();
            var flameMid = new BiquadFilter();
            var popBp = new BiquadFilter();

            fireLp.SetLowPass(280f, 0.707f, SampleRate);
            flameMid.SetBandPass(620f, 1.4f, SampleRate);
            popBp.SetBandPass(2900f, 1.6f, SampleRate);

            // Schedule stochastic wood pops across the generated window
            const int popCount = 34;
            float[] popTimes = new float[popCount];
            float[] popDecays = new float[popCount];
            float[] popAmps = new float[popCount];
            for (int p = 0; p < popCount; p++)
            {
                popTimes[p] = (float)rng.NextDouble() * (duration + 0.30f);
                popDecays[p] = 0.0012f + (float)rng.NextDouble() * 0.0038f;
                popAmps[p] = 0.25f + (float)rng.NextDouble() * 0.75f;
            }

            float[] raw = new float[genSamples];
            float twoPi = Mathf.PI * 2f;

            for (int i = 0; i < genSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextWhite(rng);
                brown = Mathf.Clamp((brown + white * 0.045f) * 0.994f, -1f, 1f);
                float pNoise = pink.Process(white);

                // Organic flame flutter (loop-aligned harmonics)
                float flutter = 0.76f
                    + 0.12f * Mathf.Sin(twoPi * (1f / duration) * t)
                    + 0.08f * Mathf.Sin(twoPi * (3f / duration) * t + 1.4f)
                    + 0.05f * Mathf.Sin(twoPi * (7f / duration) * t + 0.5f);

                float bed = fireLp.Process(brown * 0.65f + pNoise * 0.45f) * flutter * 0.75f;
                float lick = flameMid.Process(pNoise) * (0.4f + 0.6f * flutter) * 0.18f;

                float popEnv = 0f;
                for (int p = 0; p < popCount; p++)
                {
                    float dt = t - popTimes[p];
                    if (dt >= 0f && dt < 0.018f)
                    {
                        popEnv += popAmps[p] * Mathf.Exp(-dt / popDecays[p]);
                    }
                }
                float crackle = popBp.Process(white) * popEnv * 0.52f;

                raw[i] = bed + lick + crackle;
            }

            float[] loop = MakeSeamlessLoop(raw, totalSamples, fadeSamples);
            NormalizeMono(loop, 0.58f);

            AudioClip clip = AudioClip.Create("TorchCrackle_Loop", totalSamples, 1, SampleRate, false);
            clip.SetData(loop, 0);
            return clip;
        }

        /// <summary>
        /// Creates a subtle, eerie, resonant subterranean harmonic swell for discoveries
        /// (atmospheric dark open-fifth / minor resonance, NOT an arcadey jingle).
        /// </summary>
        public static AudioClip CreateDiscoveryChimeClip()
        {
            const float duration = 3.5f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);

            var rng = new System.Random(88741);
            var airBpL = new BiquadFilter();
            var airBpR = new BiquadFilter();
            airBpL.SetBandPass(587.33f, 5.0f, SampleRate);
            airBpR.SetBandPass(659.25f, 5.0f, SampleRate);

            // Dark D-minor / open-fifth subterranean stone-resonance voicing
            float[] freqs = { 73.42f, 110.00f, 146.83f, 174.61f, 220.00f, 329.63f, 440.00f };
            float[] amps  = { 0.34f,  0.30f,   0.32f,   0.20f,   0.22f,   0.10f,   0.06f };
            float[] detune = { 0.0f,  0.22f,  -0.28f,   0.35f,  -0.42f,   0.55f,  -0.60f };
            float[] decays = { 1.45f, 1.35f,   1.25f,   1.10f,   1.05f,   0.85f,   0.70f };

            float[] left = new float[totalSamples];
            float[] right = new float[totalSamples];
            float twoPi = Mathf.PI * 2f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;

                // Slow atmospheric bloom + long cavernous release
                float swellIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.65f));
                float masterTail = Mathf.Exp(-Mathf.Max(0f, t - 0.55f) / 1.15f);

                float sumL = 0f;
                float sumR = 0f;

                for (int h = 0; h < freqs.Length; h++)
                {
                    // Stagger higher harmonics slightly so the chord unfolds organically
                    float onset = Mathf.Clamp01((t - h * 0.045f) / 0.50f);
                    float harmonicEnv = Mathf.SmoothStep(0f, 1f, onset) * Mathf.Exp(-Mathf.Max(0f, t - 0.45f) / decays[h]);

                    // Subtle slow pitch drift for eerie cavern resonance
                    float vibrato = 1f + 0.0018f * Mathf.Sin(twoPi * (0.45f + h * 0.11f) * t);
                    float fL = (freqs[h] + detune[h]) * vibrato;
                    float fR = (freqs[h] - detune[h]) * vibrato;

                    sumL += Mathf.Sin(twoPi * fL * t) * amps[h] * harmonicEnv;
                    sumR += Mathf.Sin(twoPi * fR * t) * amps[h] * harmonicEnv;
                }

                // Breath of resonant cavern air behind the tones
                float airEnv = swellIn * masterTail * 0.12f;
                float wL = NextWhite(rng);
                float wR = NextWhite(rng);
                sumL += airBpL.Process(wL) * airEnv;
                sumR += airBpR.Process(wR) * airEnv;

                left[i] = sumL * swellIn;
                right[i] = sumR * swellIn;
            }

            ApplyEndFade(left, Mathf.RoundToInt(0.25f * SampleRate));
            ApplyEndFade(right, Mathf.RoundToInt(0.25f * SampleRate));
            NormalizeStereo(left, right, 0.58f);

            float[] interleaved = new float[totalSamples * 2];
            for (int i = 0; i < totalSamples; i++)
            {
                interleaved[i * 2] = left[i];
                interleaved[i * 2 + 1] = right[i];
            }

            AudioClip clip = AudioClip.Create("DiscoveryChime", totalSamples, 2, SampleRate, false);
            clip.SetData(interleaved, 0);
            return clip;
        }

        /// <summary>
        /// Creates a ~2.2-second heavy subterranean door unlock sound:
        /// iron bolt clunk + grinding limestone slab + low resonant cavern boom.
        /// </summary>
        public static AudioClip CreateDoorUnlockClip()
        {
            const float duration = 2.2f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);

            var rng = new System.Random(94117);
            var pinkL = new PinkNoiseState();
            var pinkR = new PinkNoiseState();
            float brownL = 0f;
            float brownR = 0f;

            var clunkBp = new BiquadFilter();
            var stoneLowL = new BiquadFilter();
            var stoneLowR = new BiquadFilter();
            var stoneMidL = new BiquadFilter();
            var stoneMidR = new BiquadFilter();
            var gritHp = new BiquadFilter();
            var boomLp = new BiquadFilter();

            clunkBp.SetBandPass(340f, 1.8f, SampleRate);
            stoneLowL.SetBandPass(145f, 1.35f, SampleRate);
            stoneLowR.SetBandPass(162f, 1.35f, SampleRate);
            stoneMidL.SetBandPass(520f, 1.6f, SampleRate);
            stoneMidR.SetBandPass(585f, 1.6f, SampleRate);
            gritHp.SetHighPass(1850f, 0.707f, SampleRate);
            boomLp.SetLowPass(135f, 0.85f, SampleRate);

            // Micro-gravel pebble drops during the heavy slab grind
            const int pebbleCount = 14;
            float[] pebbleTimes = new float[pebbleCount];
            float[] pebbleAmps = new float[pebbleCount];
            for (int p = 0; p < pebbleCount; p++)
            {
                pebbleTimes[p] = 0.16f + (float)rng.NextDouble() * 1.25f;
                pebbleAmps[p] = 0.25f + (float)rng.NextDouble() * 0.65f;
            }

            float[] left = new float[totalSamples];
            float[] right = new float[totalSamples];
            float twoPi = Mathf.PI * 2f;
            float boomPhase = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float wL = NextWhite(rng);
                float wR = NextWhite(rng);
                float pL = pinkL.Process(wL);
                float pR = pinkR.Process(wR);

                brownL = Mathf.Clamp((brownL + wL * 0.04f) * 0.995f, -1f, 1f);
                brownR = Mathf.Clamp((brownR + wR * 0.04f) * 0.995f, -1f, 1f);

                // 1) Heavy iron bolt clunk (primary impact at 0.00s + heavy pin drop at 0.105s)
                float boltEnv1 = Mathf.Min(1f, t / 0.0025f) * Mathf.Exp(-t / 0.042f);
                float tPin = t - 0.105f;
                float boltEnv2 = tPin >= 0f ? Mathf.Min(1f, tPin / 0.002f) * Mathf.Exp(-tPin / 0.032f) * 0.78f : 0f;

                float ironTone1 = (Mathf.Sin(twoPi * 188f * t) * 0.55f
                                 + Mathf.Sin(twoPi * 418f * t) * 0.38f
                                 + Mathf.Sin(twoPi * 892f * t) * 0.22f
                                 + Mathf.Sin(twoPi * 1475f * t) * 0.12f) * boltEnv1;

                float ironTone2 = tPin >= 0f
                    ? (Mathf.Sin(twoPi * 234f * tPin) * 0.50f
                     + Mathf.Sin(twoPi * 525f * tPin) * 0.34f
                     + Mathf.Sin(twoPi * 1120f * tPin) * 0.18f) * boltEnv2
                    : 0f;

                float boltImpact = clunkBp.Process(wL) * (boltEnv1 + boltEnv2) * 0.65f;
                float boltSum = (ironTone1 + ironTone2) * 0.55f + boltImpact;

                // 2) Heavy subterranean stone-on-stone grinding (0.11s .. 1.60s)
                float grindT = t - 0.11f;
                float grindEnv = 0f;
                if (grindT > 0f)
                {
                    float grindIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(grindT / 0.18f));
                    float grindOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((grindT - 1.05f) / 0.45f));
                    // Stick-slip stone friction modulation
                    float stickSlip = 0.74f
                        + 0.16f * Mathf.Sin(twoPi * 7.5f * grindT)
                        + 0.10f * Mathf.Sin(twoPi * 13.2f * grindT + 1.1f);
                    grindEnv = grindIn * grindOut * stickSlip;
                }

                float grindL = (stoneLowL.Process(brownL * 1.4f + pL * 0.6f) * 0.85f
                              + stoneMidL.Process(pL) * 0.42f) * grindEnv;
                float grindR = (stoneLowR.Process(brownR * 1.4f + pR * 0.6f) * 0.85f
                              + stoneMidR.Process(pR) * 0.42f) * grindEnv;

                // Pebble/grit transients during grind
                float pebbleEnv = 0f;
                for (int p = 0; p < pebbleCount; p++)
                {
                    float dt = t - pebbleTimes[p];
                    if (dt >= 0f && dt < 0.020f)
                    {
                        pebbleEnv += pebbleAmps[p] * Mathf.Exp(-dt / 0.0042f);
                    }
                }
                float grit = gritHp.Process(wR) * pebbleEnv * 0.24f;

                // 3) Low resonant cavern boom (blooms at 0.24s, rings out to 2.2s)
                float boomT = t - 0.24f;
                float boomL = 0f;
                float boomR = 0f;
                if (boomT > 0f)
                {
                    float boomAttack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(boomT / 0.12f));
                    float boomDecay = Mathf.Exp(-boomT / 0.68f);
                    float boomEnv = boomAttack * boomDecay;

                    float boomFreq = Mathf.Lerp(64f, 41f, Mathf.Clamp01(boomT / 0.55f));
                    boomPhase += twoPi * boomFreq / SampleRate;

                    float sub = Mathf.Sin(boomPhase) * 0.82f
                              + Mathf.Sin(boomPhase * 1.5f) * 0.28f
                              + Mathf.Sin(boomPhase * 2.0f) * 0.16f;
                    float airBoom = boomLp.Process(brownL + brownR) * 0.45f;

                    // Subtle stereo cavern spread
                    boomL = (sub * 0.85f + airBoom) * boomEnv * 0.78f;
                    boomR = (sub * 0.85f + airBoom * 0.92f + Mathf.Sin(boomPhase * 1.503f) * 0.12f) * boomEnv * 0.78f;
                }

                left[i] = boltSum * 0.95f + grindL * 0.72f + grit * 0.75f + boomL;
                right[i] = boltSum * 0.90f + grindR * 0.72f + grit * 1.00f + boomR;
            }

            ApplyEndFade(left, Mathf.RoundToInt(0.18f * SampleRate));
            ApplyEndFade(right, Mathf.RoundToInt(0.18f * SampleRate));
            SanitizeBuffer(left);
            SanitizeBuffer(right);
            NormalizeStereo(left, right, 0.74f);

            float[] interleaved = new float[totalSamples * 2];
            for (int i = 0; i < totalSamples; i++)
            {
                interleaved[i * 2] = left[i];
                interleaved[i * 2 + 1] = right[i];
            }

            AudioClip clip = AudioClip.Create("DoorUnlock", totalSamples, 2, SampleRate, false);
            clip.SetData(interleaved, 0);
            return clip;
        }

        /// <summary>
        /// Creates a ~4.5-second atmospheric, haunting-yet-triumphant stereo resonant chord swell
        /// for completing the expedition.
        /// </summary>
        public static AudioClip CreateGameCompleteClip()
        {
            const float duration = 4.5f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);

            var rng = new System.Random(99371);
            var airBpL = new BiquadFilter();
            var airBpR = new BiquadFilter();
            var shimmerBp = new BiquadFilter();

            airBpL.SetBandPass(293.66f, 4.2f, SampleRate);
            airBpR.SetBandPass(440.00f, 4.2f, SampleRate);
            shimmerBp.SetBandPass(1174.66f, 5.5f, SampleRate);

            // Haunting-yet-triumphant D-major / add9 open subterranean voicing:
            // D2, A2, D3, F#3, A3, D4, E4, F#4, A4
            float[] freqs  = { 73.42f, 110.00f, 146.83f, 185.00f, 220.00f, 293.66f, 329.63f, 369.99f, 440.00f };
            float[] amps   = { 0.30f,   0.26f,   0.28f,   0.24f,   0.22f,   0.18f,   0.12f,   0.13f,   0.09f  };
            float[] detune = { 0.00f,   0.18f,  -0.22f,   0.30f,  -0.34f,   0.42f,  -0.46f,   0.52f,  -0.58f  };
            float[] onsets = { 0.00f,   0.08f,   0.16f,   0.42f,   0.52f,   0.78f,   0.98f,   1.12f,   1.28f  };
            float[] decays = { 2.40f,   2.25f,   2.15f,   2.00f,   1.90f,   1.70f,   1.55f,   1.45f,   1.35f  };

            float[] left = new float[totalSamples];
            float[] right = new float[totalSamples];
            float twoPi = Mathf.PI * 2f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;

                float masterIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f));
                float masterTail = Mathf.Exp(-Mathf.Max(0f, t - 1.55f) / 1.45f);

                float sumL = 0f;
                float sumR = 0f;

                for (int h = 0; h < freqs.Length; h++)
                {
                    float localT = t - onsets[h];
                    if (localT <= 0f) continue;

                    float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localT / 0.72f));
                    float release = Mathf.Exp(-Mathf.Max(0f, localT - 0.75f) / decays[h]);
                    float env = attack * release;

                    // Gentle slow organic pitch drift for resonant cavern choir feel
                    float vibrato = 1f + 0.0014f * Mathf.Sin(twoPi * (0.35f + h * 0.09f) * t);
                    float fL = (freqs[h] + detune[h]) * vibrato;
                    float fR = (freqs[h] - detune[h]) * vibrato;

                    // Subtle warm second harmonic blend on lower foundation voices
                    float toneL = Mathf.Sin(twoPi * fL * t);
                    float toneR = Mathf.Sin(twoPi * fR * t);
                    if (h < 3)
                    {
                        toneL += 0.14f * Mathf.Sin(twoPi * fL * 2f * t);
                        toneR += 0.14f * Mathf.Sin(twoPi * fR * 2f * t);
                    }

                    sumL += toneL * amps[h] * env;
                    sumR += toneR * amps[h] * env;
                }

                // Cavernous airy breath & subtle upper sunlight shimmer
                float wL = NextWhite(rng);
                float wR = NextWhite(rng);
                float airEnv = masterIn * masterTail * 0.11f;
                float shimmerEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.8f) / 0.9f)) * masterTail * 0.055f;

                sumL += airBpL.Process(wL) * airEnv + shimmerBp.Process(wL) * shimmerEnv;
                sumR += airBpR.Process(wR) * airEnv + shimmerBp.Process(wR) * shimmerEnv;

                left[i] = sumL * masterIn;
                right[i] = sumR * masterIn;
            }

            ApplyEndFade(left, Mathf.RoundToInt(0.45f * SampleRate));
            ApplyEndFade(right, Mathf.RoundToInt(0.45f * SampleRate));
            SanitizeBuffer(left);
            SanitizeBuffer(right);
            NormalizeStereo(left, right, 0.68f);

            float[] interleaved = new float[totalSamples * 2];
            for (int i = 0; i < totalSamples; i++)
            {
                interleaved[i * 2] = left[i];
                interleaved[i * 2 + 1] = right[i];
            }

            AudioClip clip = AudioClip.Create("GameComplete", totalSamples, 2, SampleRate, false);
            clip.SetData(interleaved, 0);
            return clip;
        }

        // -------------------------------------------------------------------------
        // DSP Helpers
        // -------------------------------------------------------------------------

        private static void SanitizeBuffer(float[] buffer)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                if (float.IsNaN(buffer[i]) || float.IsInfinity(buffer[i]))
                {
                    buffer[i] = 0f;
                }
            }
        }

        private static float NextWhite(System.Random rng)
        {
            return (float)(rng.NextDouble() * 2.0 - 1.0);
        }

        /// <summary>
        /// Equal-power crossfades the tail (indices [totalSamples .. totalSamples + fadeSamples))
        /// into the head (indices [0 .. fadeSamples)) for a click-free seamless loop.
        /// </summary>
        private static float[] MakeSeamlessLoop(float[] extended, int totalSamples, int fadeSamples)
        {
            float[] loop = new float[totalSamples];
            Array.Copy(extended, 0, loop, 0, totalSamples);

            int safeFade = Mathf.Min(fadeSamples, Mathf.Min(totalSamples, extended.Length - totalSamples));
            for (int i = 0; i < safeFade; i++)
            {
                float progress = (float)i / safeFade;
                float fadeIn = Mathf.Sin(progress * Mathf.PI * 0.5f);
                float fadeOut = Mathf.Cos(progress * Mathf.PI * 0.5f);
                loop[i] = extended[i] * fadeIn + extended[totalSamples + i] * fadeOut;
            }

            return loop;
        }

        private static void ApplyEndFade(float[] buffer, int fadeSamples)
        {
            int count = Mathf.Min(fadeSamples, buffer.Length);
            int start = buffer.Length - count;
            for (int i = 0; i < count; i++)
            {
                float t = 1f - (float)i / count;
                buffer[start + i] *= t * t;
            }
        }

        private static void NormalizeMono(float[] buffer, float targetPeak)
        {
            float peak = 0f;
            for (int i = 0; i < buffer.Length; i++)
            {
                float a = Mathf.Abs(buffer[i]);
                if (a > peak) peak = a;
            }

            if (peak > 1e-5f)
            {
                float scale = targetPeak / peak;
                for (int i = 0; i < buffer.Length; i++)
                {
                    buffer[i] = SoftClip(buffer[i] * scale);
                }
            }
        }

        private static void NormalizeStereo(float[] left, float[] right, float targetPeak)
        {
            float peak = 0f;
            for (int i = 0; i < left.Length; i++)
            {
                float aL = Mathf.Abs(left[i]);
                float aR = Mathf.Abs(right[i]);
                if (aL > peak) peak = aL;
                if (aR > peak) peak = aR;
            }

            if (peak > 1e-5f)
            {
                float scale = targetPeak / peak;
                for (int i = 0; i < left.Length; i++)
                {
                    left[i] = SoftClip(left[i] * scale);
                    right[i] = SoftClip(right[i] * scale);
                }
            }
        }

        private static float SoftClip(float x)
        {
            return (float)Math.Tanh(x);
        }

        /// <summary>
        /// Paul Kellet's 7-stage economy pink-noise filter.
        /// </summary>
        private struct PinkNoiseState
        {
            private float b0, b1, b2, b3, b4, b5, b6;

            public float Process(float white)
            {
                b0 = 0.99886f * b0 + white * 0.0555179f;
                b1 = 0.99332f * b1 + white * 0.0750759f;
                b2 = 0.96900f * b2 + white * 0.1538520f;
                b3 = 0.86650f * b3 + white * 0.3104856f;
                b4 = 0.55000f * b4 + white * 0.5329522f;
                b5 = -0.7616f * b5 - white * 0.0168980f;
                float pink = b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362f;
                b6 = white * 0.115926f;
                return pink * 0.11f;
            }
        }

        /// <summary>
        /// Transposed Direct Form II RBJ biquad filter (low-pass, high-pass, band-pass).
        /// </summary>
        private struct BiquadFilter
        {
            private float b0, b1, b2, a1, a2;
            private float z1, z2;

            public void SetLowPass(float cutoffHz, float q, float sampleRate)
            {
                float omega = 2f * Mathf.PI * Mathf.Clamp(cutoffHz, 10f, sampleRate * 0.45f) / sampleRate;
                float cosW = Mathf.Cos(omega);
                float alpha = Mathf.Sin(omega) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;

                b0 = ((1f - cosW) * 0.5f) / a0;
                b1 = (1f - cosW) / a0;
                b2 = ((1f - cosW) * 0.5f) / a0;
                a1 = (-2f * cosW) / a0;
                a2 = (1f - alpha) / a0;
                z1 = z2 = 0f;
            }

            public void SetHighPass(float cutoffHz, float q, float sampleRate)
            {
                float omega = 2f * Mathf.PI * Mathf.Clamp(cutoffHz, 10f, sampleRate * 0.45f) / sampleRate;
                float cosW = Mathf.Cos(omega);
                float alpha = Mathf.Sin(omega) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;

                b0 = ((1f + cosW) * 0.5f) / a0;
                b1 = -(1f + cosW) / a0;
                b2 = ((1f + cosW) * 0.5f) / a0;
                a1 = (-2f * cosW) / a0;
                a2 = (1f - alpha) / a0;
                z1 = z2 = 0f;
            }

            public void SetBandPass(float centerHz, float q, float sampleRate)
            {
                float omega = 2f * Mathf.PI * Mathf.Clamp(centerHz, 10f, sampleRate * 0.45f) / sampleRate;
                float cosW = Mathf.Cos(omega);
                float alpha = Mathf.Sin(omega) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;

                b0 = alpha / a0;
                b1 = 0f;
                b2 = -alpha / a0;
                a1 = (-2f * cosW) / a0;
                a2 = (1f - alpha) / a0;
                z1 = z2 = 0f;
            }

            public float Process(float input)
            {
                float output = input * b0 + z1;
                z1 = input * b1 - output * a1 + z2;
                z2 = input * b2 - output * a2;
                return output;
            }
        }
    }
}
