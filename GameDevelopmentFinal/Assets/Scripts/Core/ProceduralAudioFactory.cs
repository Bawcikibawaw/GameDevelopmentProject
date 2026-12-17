using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tylerland.Core
{
    /// <summary>
    /// Synthesizes and caches all procedural 2D sound effects at runtime (zero external file dependencies,
    /// works identically in Unity Editor and Standalone Builds):
    /// - Unique Normal & Nightmare jumpscare screams per animatronic (Sandy, Orville, Erle, Tyler, Vessel/True Vessel)
    /// - Mara's Tips Jar coin clink + jester bell chime
    /// - Nightmare Sandy phase progression cues (Phases 1-4) + seamless looping final-phase hiss
    /// - Office telephone ringtone, pickup/hangup clicks, and fallback voice intercom blips
    /// </summary>
    public static class ProceduralAudioFactory
    {
        private const int SampleRate = 22050;
        private static readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private static AudioSource _oneShotSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cache.Clear();
            _oneShotSource = null;
        }

        /// <summary>
        /// Plays a 2D SFX clip using the global SFX volume setting (works in Menus, Shops, and Office).
        /// </summary>
        public static void PlayOneShotSfx(AudioClip clip, float volumeScale = 1.0f, bool ignoreListenerPause = false)
        {
            if (clip == null) return;
            EnsureOneShotSource();
            _oneShotSource.ignoreListenerPause = ignoreListenerPause;
            _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(AudioSettingsManager.SfxVolume * volumeScale));
        }

        private static void EnsureOneShotSource()
        {
            if (_oneShotSource != null) return;
            var go = new GameObject("Tylerland_ProceduralSFX");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _oneShotSource = go.AddComponent<AudioSource>();
            _oneShotSource.playOnAwake = false;
            _oneShotSource.spatialBlend = 0f;
        }

        #region 1. Unique Per-Animatronic Jumpscare SFX (Normal & Nightmare)
        public static AudioClip GetJumpscareClip(string animatronicId, bool isNightmare)
        {
            string normId = NormalizeAnimId(animatronicId);
            string key = $"jumpscare_{normId}_{(isNightmare ? "nm" : "norm")}";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            AudioClip clip = BuildJumpscareClip(normId, isNightmare, key);
            _cache[key] = clip;
            return clip;
        }

        private static string NormalizeAnimId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "tyler";
            string lower = id.ToLowerInvariant();
            if (lower.Contains("sandy") || lower.Contains("snake")) return "sandy";
            if (lower.Contains("orville") || lower.Contains("shark")) return "orville";
            if (lower.Contains("erle") || lower.Contains("eagle")) return "erle";
            if (lower.Contains("boss") || lower.Contains("vessel")) return "boss";
            return "tyler";
        }

        private static AudioClip BuildJumpscareClip(string normId, bool isNightmare, string clipName)
        {
            float duration = isNightmare ? 1.60f : 1.48f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(clipName.GetHashCode());

            // Base acoustic profiles tailored to each character and form
            float basePitch, screamPitch, modRate, subFreq, noiseMix, drive;
            switch (normId)
            {
                case "sandy":
                    // Sandy: metallic wrench impact + high serpentine hiss-shriek (Nightmare: deeper constrictor rumble + razor viper rattle)
                    basePitch = isNightmare ? 165f : 230f;
                    screamPitch = isNightmare ? 1180f : 860f;
                    modRate = isNightmare ? 46f : 30f;
                    subFreq = isNightmare ? 44f : 62f;
                    noiseMix = isNightmare ? 0.62f : 0.48f;
                    drive = isNightmare ? 3.8f : 2.5f;
                    break;

                case "orville":
                    // Orville: aquatic surge + jaw slam + resonant orca shriek (Nightmare: rapid "brrr-brrr" shuddering harpoon-scrape)
                    basePitch = isNightmare ? 140f : 195f;
                    screamPitch = isNightmare ? 1420f : 980f;
                    modRate = isNightmare ? 62f : 22f;
                    subFreq = isNightmare ? 48f : 68f;
                    noiseMix = isNightmare ? 0.50f : 0.36f;
                    drive = isNightmare ? 4.0f : 2.6f;
                    break;

                case "erle":
                    // Erle: warped sheriff siren + piercing eagle screech (Nightmare: distorted high-pitched beak-snap alarm shriek)
                    basePitch = isNightmare ? 310f : 390f;
                    screamPitch = isNightmare ? 1680f : 1320f;
                    modRate = isNightmare ? 14f : 7.5f;
                    subFreq = isNightmare ? 58f : 82f;
                    noiseMix = isNightmare ? 0.45f : 0.30f;
                    drive = isNightmare ? 4.2f : 2.7f;
                    break;

                case "boss":
                    // Vessel / True Vessel: multi-mascot dissonant horror choir + cavernous sub-bass
                    basePitch = isNightmare ? 98f : 135f;
                    screamPitch = isNightmare ? 1520f : 1120f;
                    modRate = isNightmare ? 36f : 25f;
                    subFreq = isNightmare ? 38f : 50f;
                    noiseMix = isNightmare ? 0.58f : 0.45f;
                    drive = isNightmare ? 4.6f : 3.4f;
                    break;

                default: // tyler
                    // Tyler: stage-punch impact + deep lion roar + microphone feedback (Nightmare: crushing demonic sub-scream)
                    basePitch = isNightmare ? 112f : 152f;
                    screamPitch = isNightmare ? 1020f : 740f;
                    modRate = isNightmare ? 34f : 24f;
                    subFreq = isNightmare ? 42f : 56f;
                    noiseMix = isNightmare ? 0.52f : 0.38f;
                    drive = isNightmare ? 4.3f : 3.0f;
                    break;
            }

            float phase1 = 0f, phase2 = 0f, phase3 = 0f, subPhase = 0f;
            float lpNoise = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;

                // Explosive front transient + sustained terror envelope + rapid tail decay
                float attack = Mathf.Clamp01(t / 0.018f);
                float release = u > 0.78f ? Mathf.Clamp01((1f - u) / 0.22f) : 1f;
                float env = attack * release;

                // Character-specific pitch contour
                float f1 = basePitch * (1f + 0.22f * Mathf.Sin(2f * Mathf.PI * modRate * t));
                float f2 = screamPitch * Mathf.Lerp(1.18f, 0.78f, u);
                float f3 = f2 * (isNightmare ? 1.414f : 1.26f); // tritone in Nightmare for dread!

                if (normId == "erle")
                {
                    // Police siren wail sweep + harsh eagle pitch drop
                    float siren = Mathf.Sin(2f * Mathf.PI * (isNightmare ? 6.5f : 3.8f) * t);
                    f1 = (isNightmare ? 520f : 620f) + siren * (isNightmare ? 240f : 170f);
                    f2 = screamPitch * (1f + 0.25f * siren) * Mathf.Lerp(1.25f, 0.82f, u);
                }
                else if (normId == "orville")
                {
                    // Hydraulic jaw chomp bursts ("brrr-brrr") in Nightmare, aquatic whoosh-roar in Normal
                    float chomp = isNightmare ? (0.55f + 0.45f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 19f * t))) : 1f;
                    f1 *= (0.85f + 0.3f * chomp);
                }
                else if (normId == "sandy")
                {
                    // Viper rattle FM burst
                    float rattle = Mathf.Sin(2f * Mathf.PI * (isNightmare ? 42f : 28f) * t);
                    f2 += rattle * (isNightmare ? 340f : 190f);
                }
                else if (normId == "boss")
                {
                    // Dissonant chordal warble representing all 4 mascots fused
                    f1 *= 1f + 0.35f * Mathf.Sin(2f * Mathf.PI * 11f * t);
                    f3 *= 1f + 0.28f * Mathf.Cos(2f * Mathf.PI * 17f * t);
                }

                phase1 += 2f * Mathf.PI * f1 / SampleRate;
                phase2 += 2f * Mathf.PI * f2 / SampleRate;
                phase3 += 2f * Mathf.PI * f3 / SampleRate;
                subPhase += 2f * Mathf.PI * (subFreq * Mathf.Lerp(1.35f, 0.7f, u)) / SampleRate;

                // Saw-like harsh harmonics + dissonant upper shriek
                float raw1 = Mathf.Sin(phase1) + 0.55f * Mathf.Sin(phase1 * 2.02f) + 0.35f * Mathf.Sin(phase1 * 3.07f);
                float raw2 = Mathf.Sin(phase2) + 0.45f * Mathf.Sin(phase3);
                float sub = Mathf.Sin(subPhase) * (t < 0.25f ? 1.15f : 0.65f);

                // Filtered white noise (serpentine hiss / static tear / metallic crunch)
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise = lpNoise * (normId == "sandy" ? 0.32f : 0.65f) + white * (normId == "sandy" ? 0.68f : 0.35f);
                float noiseTerm = (normId == "sandy" ? (white - lpNoise * 0.5f) : lpNoise) * noiseMix;

                // Initial metallic impact punch in first 90ms
                float impact = t < 0.09f ? Mathf.Sin(2f * Mathf.PI * 115f * t * (1f - t * 6f)) * (1f - t / 0.09f) * 1.1f : 0f;

                float mixed = (raw1 * 0.38f + raw2 * 0.36f + sub * 0.36f + noiseTerm + impact);

                // Soft-clipping horror saturation
                float distorted = (float)Math.Tanh(mixed * drive);
                data[i] = distorted * env * 0.85f;
            }

            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
        #endregion

        #region 2. Mara's Tips Jar SFX (Coin Clink + Jester Bell Chime)
        public static AudioClip GetMaraTipClip(bool paidCoin)
        {
            string key = paidCoin ? "mara_tip_coin" : "mara_tip_empty";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = paidCoin ? 0.68f : 0.22f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            if (paidCoin)
            {
                // Metallic coin dropping & bouncing inside a glass jar + playful jester bell arpeggio
                for (int i = 0; i < samples; i++)
                {
                    float t = (float)i / SampleRate;
                    float sample = 0f;

                    // Coin clink 1 (t=0.00s), bounce 2 (t=0.09s), settle 3 (t=0.16s)
                    sample += CoinPing(t, 0.00f, 3420f, 5180f, 0.09f) * 0.45f;
                    sample += CoinPing(t, 0.085f, 3860f, 5740f, 0.07f) * 0.30f;
                    sample += CoinPing(t, 0.155f, 4120f, 6220f, 0.05f) * 0.18f;

                    // Glass jar resonance ping
                    if (t < 0.28f)
                    {
                        float gEnv = Mathf.Exp(-t * 14f);
                        sample += (Mathf.Sin(2f * Mathf.PI * 1240f * t) * 0.22f + Mathf.Sin(2f * Mathf.PI * 2495f * t) * 0.12f) * gEnv;
                    }

                    // Cheerful Mara jester bell sparkle (C6 -> E6 -> G6)
                    sample += BellNote(t, 0.14f, 1046.5f, 0.32f) * 0.28f;
                    sample += BellNote(t, 0.24f, 1318.5f, 0.32f) * 0.28f;
                    sample += BellNote(t, 0.34f, 1568.0f, 0.34f) * 0.30f;

                    data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
                }
            }
            else
            {
                // Hollow glass jar tap when pockets are empty
                for (int i = 0; i < samples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Exp(-t * 24f);
                    float tap = (Mathf.Sin(2f * Mathf.PI * 680f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 1190f * t) * 0.25f) * env;
                    data[i] = tap * 0.65f;
                }
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        private static float CoinPing(float t, float start, float f1, float f2, float decayTime)
        {
            if (t < start) return 0f;
            float dt = t - start;
            if (dt > decayTime * 4f) return 0f;
            float env = Mathf.Exp(-dt / Mathf.Max(0.01f, decayTime));
            return (Mathf.Sin(2f * Mathf.PI * f1 * dt) * 0.6f + Mathf.Sin(2f * Mathf.PI * f2 * dt) * 0.4f) * env;
        }

        private static float BellNote(float t, float start, float freq, float decay)
        {
            if (t < start) return 0f;
            float dt = t - start;
            float env = Mathf.Exp(-dt * (5.5f / Mathf.Max(0.1f, decay))) * Mathf.Clamp01(dt / 0.008f);
            return (Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.65f
                  + Mathf.Sin(2f * Mathf.PI * freq * 2.0f * dt) * 0.22f
                  + Mathf.Sin(2f * Mathf.PI * freq * 3.01f * dt) * 0.10f) * env;
        }
        #endregion

        #region 3. Nightmare Sandy Phase Progression Cues & Continuous Final-Phase Hiss Loop
        /// <summary>
        /// Synthesizes a distinct Nightmare Sandy phase-progression audio cue scaled by stage (1..4):
        /// Early phases = subtle metallic scale slither; later phases = aggressive rattle + sharp warning hiss.
        /// </summary>
        public static AudioClip GetSandyNightmarePhaseClip(int stageIndex)
        {
            int clamped = Mathf.Clamp(stageIndex, 0, 4);
            string key = $"sandy_nm_phase_{clamped}";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float intensity = Mathf.Lerp(0.38f, 1.0f, clamped / 4f);
            float duration = Mathf.Lerp(0.55f, 1.05f, clamped / 4f);
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(1987 + clamped * 131);

            float prev1 = 0f, prev2 = 0f;
            float rattleHz = Mathf.Lerp(14f, 34f, clamped / 4f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Clamp01(t / 0.04f);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // High-pass hiss shaping (serpentine sibilant band ~3-6 kHz)
                float hp = white - 0.72f * prev1 + 0.18f * prev2;
                prev2 = prev1;
                prev1 = white;

                // Rhythmic dry tail-rattle modulation intensifies with phase
                float rattleMod = 0.55f + 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * rattleHz * t)), 1.6f);

                // Subtle low metallic coil scrape beneath the hiss
                float scrapeFreq = Mathf.Lerp(145f, 92f, clamped / 4f) + Mathf.Sin(2f * Mathf.PI * 5f * t) * 18f;
                float coilScrape = Mathf.Sin(2f * Mathf.PI * scrapeFreq * t) * 0.18f * intensity;

                // Sharp sibilant resonance on higher phases
                float hissTone = Mathf.Sin(2f * Mathf.PI * (2400f + 500f * Mathf.Sin(2f * Mathf.PI * 3.5f * t)) * t) * 0.08f * intensity;

                float sample = (hp * 0.48f * rattleMod + coilScrape + hissTone) * env * intensity;
                data[i] = Mathf.Clamp(sample, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Seamless looping menacing serpent hiss + coil rattle played continuously when Nightmare Sandy
        /// is in her final phase at the rear doorway until the player closes the door or drives her back.
        /// </summary>
        public static AudioClip GetSandyNightmareDoorHissLoop()
        {
            const string key = "sandy_nm_door_hiss_loop";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 2.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] raw = new float[samples];
            var rng = new System.Random(7731);

            float prev1 = 0f, prev2 = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Sibilant high-frequency snake hiss filter
                float sibilant = white - 0.78f * prev1 + 0.22f * prev2;
                prev2 = prev1;
                prev1 = white;

                // Organic breathing hiss swell (2 cycles per 2.0s -> seamless loop!)
                float breathSwell = 0.58f + 0.42f * Mathf.Sin(2f * Mathf.PI * 1.0f * t);
                // Rapid viper rattle flutter (28 cycles per 2.0s -> integer cycles for seamless loop!)
                float rattle = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 14.0f * t);
                // Menacing low throat/coil vibration (62 Hz -> 124 cycles in 2.0s)
                float rumble = Mathf.Sin(2f * Mathf.PI * 62.0f * t) * 0.14f;
                // Subtle high sibilant whistle harmonic
                float sibilantPeak = Mathf.Sin(2f * Mathf.PI * 3320.0f * t) * 0.05f * breathSwell;

                raw[i] = Mathf.Clamp((sibilant * 0.44f * breathSwell * rattle + rumble + sibilantPeak) * 0.78f, -0.9f, 0.9f);
            }

            // Crossfade loop seam over final 5% so loop repeats with zero clicks
            int fadeLen = Mathf.Max(64, samples / 20);
            for (int i = 0; i < fadeLen; i++)
            {
                float blend = (float)i / fadeLen;
                int tailIdx = samples - fadeLen + i;
                raw[tailIdx] = Mathf.Lerp(raw[tailIdx], raw[i], blend);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(raw, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion

        #region 4. Office Telephone Ringtone, Clicks & Intercom Speech Fallback
        public static AudioClip GetPhoneRingClip()
        {
            const string key = "phone_ring_vintage";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 3.8f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                // Two vintage bell rings: [0.0..1.15s] and [2.0..3.15s]
                bool ringOn = (t >= 0.0f && t <= 1.15f) || (t >= 2.0f && t <= 3.15f);
                if (!ringOn) { data[i] = 0f; continue; }

                float segT = t < 1.5f ? t : (t - 2.0f);
                float env = Mathf.Clamp01(segT / 0.02f) * Mathf.Clamp01((1.15f - segT) / 0.04f);

                // Classic dual-tone North American telephone ring (440 Hz + 480 Hz) amplitude-modulated at 20 Hz
                float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 20f * t);
                float tone = (Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 480f * t) * 0.5f);
                // Add slight vintage metallic bell shimmer
                float shimmer = Mathf.Sin(2f * Mathf.PI * 1360f * t) * 0.14f;
                data[i] = (tone + shimmer) * mod * env * 0.48f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetPhoneClickClip(bool isPickup)
        {
            string key = isPickup ? "phone_pickup_click" : "phone_hangup_click";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.14f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(isPickup ? 411 : 412);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 38f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float clackFreq = isPickup ? 920f : 620f;
                float thud = Mathf.Sin(2f * Mathf.PI * clackFreq * t) * 0.5f + noise * 0.35f;
                data[i] = thud * env * 0.65f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Fallback retro telephone speech synth if a spoken WAV clip is not found for a custom subtitle.
        /// </summary>
        public static AudioClip CreatePhoneSpeechFallbackClip(string subtitleText)
        {
            string safe = string.IsNullOrEmpty(subtitleText) ? "Hello? Hello!" : subtitleText;
            string key = "phone_fallback_" + safe.GetHashCode();
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = Mathf.Clamp(safe.Length * 0.055f, 3.0f, 12.0f);
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(safe.GetHashCode());

            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                int charIdx = Mathf.Clamp(Mathf.FloorToInt((t / duration) * safe.Length), 0, safe.Length - 1);
                char ch = safe[charIdx];
                bool isGap = char.IsWhiteSpace(ch) || ch == '.' || ch == ',' || ch == '—';
                float wordEnv = isGap ? 0.06f : (0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 7.5f * t));
                float pitch = 135f + (ch % 11) * 9f + Mathf.Sin(2f * Mathf.PI * 3.2f * t) * 14f;
                phase += 2f * Mathf.PI * pitch / SampleRate;

                float voice = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2f) * 0.30f + Mathf.Sin(phase * 3f) * 0.15f) * wordEnv;
                float staticNoise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.04f;
                data[i] = Mathf.Clamp((voice * 0.42f + staticNoise), -0.8f, 0.8f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion

        #region 5. Office Doors (Close, Open, Break) & Hallway Flashlight (ON / OFF)
        /// <summary>
        /// Heavy industrial security shutter closing: metallic hydraulic slide into a deep steel floor slam + lock clunk.
        /// </summary>
        public static AudioClip GetDoorCloseClip()
        {
            const string key = "sfx_door_close";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.40f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(5101);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;

                float sample = 0f;

                // 0.00s..0.22s: Descending metal shutter friction & hydraulic whoosh
                if (t < 0.24f)
                {
                    float u = t / 0.24f;
                    float slideEnv = Mathf.Sin(Mathf.PI * u) * 0.65f;
                    float mechFreq = Mathf.Lerp(260f, 110f, u);
                    float mech = Mathf.Sin(2f * Mathf.PI * mechFreq * t) * 0.25f + lp * 0.55f;
                    sample += mech * slideEnv;
                }

                // 0.20s..0.40s: Heavy metallic floor slam + steel latch resonance
                if (t >= 0.19f)
                {
                    float dt = t - 0.19f;
                    float thudEnv = Mathf.Exp(-dt * 19f);
                    float thudFreq = Mathf.Lerp(105f, 38f, Mathf.Clamp01(dt / 0.12f));
                    float slam = Mathf.Sin(2f * Mathf.PI * thudFreq * dt) * 0.85f
                               + Mathf.Sin(2f * Mathf.PI * 310f * dt) * 0.24f * Mathf.Exp(-dt * 32f)
                               + white * 0.35f * Mathf.Exp(-dt * 42f);
                    sample += slam * thudEnv;
                }

                data[i] = (float)Math.Tanh(sample * 1.4f) * 0.85f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Heavy security shutter opening: mechanical latch unclick + rising pneumatic metal slide.
        /// </summary>
        public static AudioClip GetDoorOpenClip()
        {
            const string key = "sfx_door_open";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.42f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(5102);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.68f + white * 0.32f;

                float sample = 0f;

                // 0.00s..0.06s: Sharp steel latch release clack
                if (t < 0.07f)
                {
                    float clickEnv = Mathf.Exp(-t * 52f);
                    sample += (Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.45f + white * 0.45f) * clickEnv;
                }

                // 0.03s..0.38s: Ascending pneumatic hiss + metal rail slide
                if (t >= 0.025f && t < 0.39f)
                {
                    float u = (t - 0.025f) / 0.365f;
                    float slideEnv = Mathf.Sin(Mathf.PI * u) * 0.62f;
                    float motorFreq = Mathf.Lerp(140f, 340f, u);
                    float slide = Mathf.Sin(2f * Mathf.PI * motorFreq * t) * 0.22f
                                + Mathf.Sin(2f * Mathf.PI * (motorFreq * 2.02f) * t) * 0.10f
                                + (white - lp * 0.3f) * 0.42f;
                    sample += slide * slideEnv;
                }

                // 0.33s..0.42s: Soft top-stop bump
                if (t >= 0.33f)
                {
                    float dt = t - 0.33f;
                    float stopEnv = Mathf.Exp(-dt * 28f);
                    sample += Mathf.Sin(2f * Mathf.PI * 130f * dt) * 0.38f * stopEnv;
                }

                data[i] = Mathf.Clamp(sample * 0.82f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Dramatic door durability break: steel-snapping crunch, metallic screech, electric short-circuit sparks, and heavy crash.
        /// </summary>
        public static AudioClip GetDoorBreakClip()
        {
            const string key = "sfx_door_break";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.95f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(5103);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.6f + white * 0.4f;

                float sample = 0f;

                // 0.00s..0.35s: Explosive metallic snap + structural crunch
                float snapEnv = Mathf.Exp(-t * 7.5f);
                float crashSub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 34f, Mathf.Clamp01(t / 0.25f)) * t) * 0.95f;
                float metalScreech = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, 310f, u) * t) * 0.38f
                                    + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1390f, 470f, u) * t) * 0.25f) * Mathf.Exp(-t * 4.5f);
                sample += (crashSub + white * 0.65f) * snapEnv + metalScreech;

                // 0.22s..0.85s: Short-circuit electrical spark bursts
                if (t > 0.20f && t < 0.88f)
                {
                    float sparkGate = Mathf.Sin(2f * Mathf.PI * 13f * t) * Mathf.Sin(2f * Mathf.PI * 7.3f * t);
                    if (sparkGate > 0.35f)
                    {
                        float sparkEnv = Mathf.Clamp01((0.88f - t) / 0.35f);
                        float buzz = (white * 0.55f + Mathf.Sin(2f * Mathf.PI * 1860f * t) * 0.35f) * sparkEnv * 0.48f;
                        sample += buzz;
                    }
                }

                // 0.28s..0.60s: Secondary debris clang
                if (t >= 0.28f)
                {
                    float dt = t - 0.28f;
                    float clangEnv = Mathf.Exp(-dt * 11f);
                    sample += (Mathf.Sin(2f * Mathf.PI * 415f * dt) * 0.32f + Mathf.Sin(2f * Mathf.PI * 665f * dt) * 0.22f) * clangEnv;
                }

                data[i] = (float)Math.Tanh(sample * 1.8f) * 0.88f * Mathf.Clamp01((1f - u) / 0.08f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Tactile hallway flashlight / wall-light switch click (ON adds a crisp fluorescent buzz burst; OFF gives a clean lower click).
        /// </summary>
        public static AudioClip GetFlashlightClickClip(bool turnOn)
        {
            string key = turnOn ? "sfx_flashlight_on" : "sfx_flashlight_off";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = turnOn ? 0.16f : 0.09f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(turnOn ? 5201 : 5202);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Crisp plastic/metal switch snap (higher pitch ON, slightly lower pitch OFF)
                float clickFreq = turnOn ? 1850f : 1280f;
                float clickEnv = Mathf.Exp(-t * 95f);
                float snap = (Mathf.Sin(2f * Mathf.PI * clickFreq * t) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * (clickFreq * 1.62f) * t) * 0.25f
                            + white * 0.45f) * clickEnv;

                // Subtle secondary contact bounce 12ms later
                float bounce = 0f;
                if (t >= 0.012f)
                {
                    float dt = t - 0.012f;
                    bounce = Mathf.Sin(2f * Mathf.PI * (clickFreq * 0.78f) * dt) * Mathf.Exp(-dt * 110f) * 0.28f;
                }

                // Short fluorescent hallway bulb starter buzz when switching ON
                float buzz = 0f;
                if (turnOn && t >= 0.015f)
                {
                    float dt = t - 0.015f;
                    float buzzEnv = Mathf.Clamp01(dt / 0.015f) * Mathf.Exp(-dt * 14f);
                    buzz = (Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.30f
                          + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.18f
                          + Mathf.Sin(2f * Mathf.PI * 360f * t) * 0.10f) * buzzEnv * 0.55f;
                }

                data[i] = Mathf.Clamp((snap + bounce + buzz) * 0.78f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion

        #region 6. 30 Nov GDD Rework — Mask, Defense Success Cue, Identity Scan & Erle Good/Bad Cop Audio
        /// <summary>
        /// Muffled rubber/foam mask equip (low soft suction thump) or remove (quick airy rustle).
        /// </summary>
        public static AudioClip GetMaskToggleClip(bool equip)
        {
            string key = equip ? "sfx_mask_equip" : "sfx_mask_remove";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = equip ? 0.34f : 0.26f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(equip ? 6101 : 6102);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + white * 0.14f;

                float env = Mathf.Sin(Mathf.PI * u);
                float freq = equip ? Mathf.Lerp(210f, 82f, u) : Mathf.Lerp(95f, 245f, u);
                float body = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.40f + lp * 0.65f;

                // Soft hollow seal thump when equipping
                float seal = equip && t > 0.18f
                    ? Mathf.Sin(2f * Mathf.PI * 68f * (t - 0.18f)) * Mathf.Exp(-(t - 0.18f) * 24f) * 0.50f
                    : 0f;

                data[i] = Mathf.Clamp((body * env + seal) * 0.78f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Distinct unmistakable relief/retreat audio cue played when a post-breach defense succeeds
        /// (Mask defense per GDD p. 8, Flashlight hold/pulses, Identity Scan, or Tyler Obedience completion).
        /// Heavy receding servo-powerdown + warm two-tone relief chime so players hear success even while masked.
        /// </summary>
        public static AudioClip GetDefenseSuccessCueClip()
        {
            const string key = "sfx_defense_success_cue";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.72f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(6201);

            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + white * 0.18f;

                // Receding heavy footsteps/servo fade-away
                float fadeOut = Mathf.Exp(-t * 3.8f);
                float servo = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 62f, u) * t) * 0.30f * fadeOut + lp * 0.22f * fadeOut;

                // Clear rising two-note relief cue (E5 -> A5) unmistakable through mask muffling
                float tone1 = t < 0.22f ? Mathf.Sin(2f * Mathf.PI * 659.25f * t) * Mathf.Exp(-t * 8f) * 0.42f : 0f;
                float tone2 = t >= 0.16f ? Mathf.Sin(2f * Mathf.PI * 880.0f * (t - 0.16f)) * Mathf.Exp(-(t - 0.16f) * 6.5f) * 0.52f : 0f;

                data[i] = Mathf.Clamp((servo + tone1 + tone2) * 0.85f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Short security-scanner chirp played during Erle's Flashlight Identity Scan.
        /// </summary>
        public static AudioClip GetIdentityScanBeepClip()
        {
            const string key = "sfx_identity_scan_beep";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.14f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 22f);
                float freq = t < 0.06f ? 1240f : 1680f;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.55f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Crisp step confirmation chime (Nightmare Sandy pulse 1/2, Tyler 5s light step 1, Nightmare Tyler command 1/2).
        /// </summary>
        public static AudioClip GetCommandStepChimeClip()
        {
            const string key = "sfx_command_step_chime";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.24f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 14f);
                float s = Mathf.Sin(2f * Mathf.PI * 987.77f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1479.98f * t) * 0.25f;
                data[i] = Mathf.Clamp(s * env * 0.72f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Distinct audio cue for Nightmare Erle's breach state:
        /// Good Cop -> warm Western sheriff whistle/badge chime; Bad Cop -> harsh distorted police siren growl.
        /// </summary>
        public static AudioClip GetErleCopCueClip(bool isBadCop)
        {
            string key = isBadCop ? "sfx_erle_bad_cop" : "sfx_erle_good_cop";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.65f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(isBadCop ? 6302 : 6301);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                if (!isBadCop)
                {
                    // Warm friendly two-tone sheriff whistle/chime (G5 -> C6)
                    float freq = t < 0.28f ? 783.99f : 1046.50f;
                    float localT = t < 0.28f ? t : (t - 0.28f);
                    float env = Mathf.Clamp01(localT / 0.02f) * Mathf.Exp(-localT * 6.5f);
                    data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.62f;
                }
                else
                {
                    // Harsh aggressive siren warble + metallic growl
                    float sirenFreq = 520f + 260f * Mathf.Sin(2f * Mathf.PI * 8.5f * t);
                    float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((duration - t) / 0.12f);
                    float raw = Mathf.Sin(2f * Mathf.PI * sirenFreq * t) * 0.55f
                              + Mathf.Sin(2f * Mathf.PI * 115f * t) * 0.35f
                              + white * 0.22f;
                    data[i] = (float)Math.Tanh(raw * 2.2f) * env * 0.78f;
                }
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion

        #region 8. Retro FNAF Arcade & VHS Minigame SFX
        public static AudioClip GetVhsTapeInsertClip()
        {
            const string key = "sfx_vhs_insert";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.55f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(8101);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Plastic cassette click at t=0.04 and t=0.18 + motor tape whir
                float click1 = Mathf.Exp(-Mathf.Abs(t - 0.04f) * 95f) * (white * 0.65f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.45f);
                float click2 = Mathf.Exp(-Mathf.Abs(t - 0.18f) * 80f) * (white * 0.55f + Mathf.Sin(2f * Mathf.PI * 145f * t) * 0.50f);
                float whirEnv = Mathf.Clamp01((t - 0.16f) / 0.08f) * Mathf.Clamp01((duration - t) / 0.14f);
                float whir = (Mathf.Sin(2f * Mathf.PI * (240f + t * 180f) * t) * 0.18f + white * 0.14f) * whirEnv;
                data[i] = Mathf.Clamp(click1 + click2 + whir, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroStepClip()
        {
            const string key = "sfx_retro_step";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.055f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float sq = Mathf.Sin(2f * Mathf.PI * (150f - t * 900f) * t) >= 0f ? 1f : -1f;
                float env = Mathf.Exp(-t * 48f);
                data[i] = sq * env * 0.24f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroActionClip(bool positive)
        {
            string key = positive ? "sfx_retro_act_pos" : "sfx_retro_act_hit";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = positive ? 0.28f : 0.12f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float freq;
                if (positive)
                {
                    freq = t < 0.09f ? 523.25f : (t < 0.18f ? 659.25f : 783.99f);
                }
                else
                {
                    freq = 280f + (t < 0.05f ? 120f : -60f);
                }
                float sq = Mathf.Sin(2f * Mathf.PI * freq * t) >= 0f ? 1f : -1f;
                float env = Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((duration - t) / 0.04f);
                data[i] = sq * env * 0.34f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroGlitchClip(bool heavy)
        {
            string key = heavy ? "sfx_retro_glitch_heavy" : "sfx_retro_glitch_light";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            float duration = heavy ? 0.52f : 0.22f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(heavy ? 8202 : 8201);
            float held = 0f;
            int holdStep = heavy ? 7 : 4;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                if (i % holdStep == 0) held = (float)(rng.NextDouble() * 2.0 - 1.0);
                float buzz = Mathf.Sin(2f * Mathf.PI * (heavy ? 58f : 120f) * t) >= 0f ? 0.5f : -0.5f;
                float tear = Mathf.Sin(2f * Mathf.PI * (heavy ? 24f : 15f) * t) > 0f ? 1f : 0.35f;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((duration - t) / 0.06f);
                data[i] = Mathf.Clamp((held * 0.65f + buzz * 0.45f) * tear * env * (heavy ? 0.85f : 0.55f), -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetOrvilleBrrrClip()
        {
            const string key = "sfx_orville_brrr";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.78f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(8301);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                // Two shuddering "brrr ... brrr" bursts
                bool burst = (t < 0.31f) || (t > 0.41f && t < 0.74f);
                if (!burst) { data[i] = 0f; continue; }
                float rattle = Mathf.Sin(2f * Mathf.PI * 34f * t) >= 0f ? 1f : 0.25f;
                float jaw = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.55f + (Mathf.Sin(2f * Mathf.PI * 184f * t) >= 0f ? 0.30f : -0.30f);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f;
                data[i] = Mathf.Clamp((jaw + grit) * rattle * 0.78f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroSirenClip()
        {
            const string key = "sfx_retro_siren";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.34f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float freq = t < 0.17f ? 680f : 920f;
                float sq = Mathf.Sin(2f * Mathf.PI * freq * t) >= 0f ? 1f : -1f;
                float env = Mathf.Clamp01((duration - t) / 0.04f);
                data[i] = sq * env * 0.26f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroRoarClip()
        {
            const string key = "sfx_retro_roar";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.85f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(8401);
            float held = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                if (i % 10 == 0) held = (float)(rng.NextDouble() * 2.0 - 1.0);
                float pitch = Mathf.Lerp(210f, 78f, t / duration);
                float saw = (2f * ((t * pitch) % 1f) - 1f);
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((duration - t) / 0.20f);
                data[i] = Mathf.Clamp((saw * 0.55f + held * 0.55f) * env * 0.82f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        public static AudioClip GetRetroVoiceBlipClip(int variant)
        {
            int idx = Mathf.Abs(variant) % 5;
            string key = $"sfx_retro_voice_{idx}";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 0.11f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float[] freqs = { 130f, 155f, 118f, 142f, 96f };
            float baseF = freqs[idx];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float sq1 = Mathf.Sin(2f * Mathf.PI * baseF * t) >= 0f ? 0.55f : -0.55f;
                float sq2 = Mathf.Sin(2f * Mathf.PI * (baseF * 2.02f) * t) >= 0f ? 0.28f : -0.28f;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((duration - t) / 0.03f);
                data[i] = (sq1 + sq2) * env * 0.42f;
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion

        #region 8. Night Intro Analog Sting (9A) & Classic 6:00 AM Westminster Chime (10A)
        /// <summary>
        /// Analog CRT power-on thump + tape-deck click + eerie low ambient swell for the 12:00 AM / NIGHT X intro card.
        /// </summary>
        public static AudioClip GetNightIntroCardClip()
        {
            const string key = "sfx_night_intro_card";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 1.65f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(9012);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;

                // Crisp vintage CRT relay click + static burst in first 0.16s
                if (t < 0.16f)
                {
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float clickEnv = Mathf.Exp(-t * 36f);
                    float staticEnv = Mathf.Exp(-t * 14f) * 0.22f;
                    s += n * (clickEnv * 0.38f + staticEnv);
                }

                // Deep analog bass thump (pitch sweep 92Hz -> 44Hz)
                float thumpFreq = Mathf.Lerp(92f, 44f, Mathf.Clamp01(t / 0.45f));
                float thumpEnv = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 2.4f);
                s += Mathf.Sin(2f * Mathf.PI * thumpFreq * t) * thumpEnv * 0.48f;

                // Subtle haunted minor fifth bell-tone shimmer (D3 + A3)
                float padEnv = Mathf.Clamp01(t / 0.22f) * Mathf.Exp(-t * 1.65f);
                float tone1 = Mathf.Sin(2f * Mathf.PI * 146.83f * t);
                float tone2 = Mathf.Sin(2f * Mathf.PI * 220.00f * t) * 0.55f;
                float tone3 = Mathf.Sin(2f * Mathf.PI * 349.23f * t) * 0.22f;
                s += (tone1 + tone2 + tone3) * padEnv * 0.18f;

                data[i] = Mathf.Clamp(s, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }

        /// <summary>
        /// Classic FNAF-inspired 6:00 AM Westminster Quarters grandfather-clock tubular chimes
        /// followed by a warm relieved music-box chord shimmer (~4.1s).
        /// </summary>
        public static AudioClip GetSixAmVictoryChimeClip()
        {
            const string key = "sfx_six_am_westminster_chime";
            if (_cache.TryGetValue(key, out var existing) && existing != null) return existing;

            const float duration = 4.10f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            // Westminster Quarters melody (E5 - C5 - D5 - G4  |  G4 - D5 - E5 - C5)
            float[] noteStarts = { 0.06f, 0.48f, 0.90f, 1.32f, 1.92f, 2.34f, 2.76f, 3.18f };
            float[] noteFreqs  = { 659.25f, 523.25f, 587.33f, 392.00f, 392.00f, 587.33f, 659.25f, 523.25f };
            float[] noteDecays = { 2.3f, 2.3f, 2.3f, 1.8f, 2.3f, 2.3f, 2.3f, 1.15f };

            // Pre-mix tubular bell notes with realistic metallic bell partials (1.0, 2.0, 2.756, 4.07)
            for (int n = 0; n < noteStarts.Length; n++)
            {
                int startSample = Mathf.RoundToInt(noteStarts[n] * SampleRate);
                float f = noteFreqs[n];
                float decay = noteDecays[n];
                float noteGain = (n == noteStarts.Length - 1) ? 0.36f : 0.28f;

                for (int i = startSample; i < samples; i++)
                {
                    float lt = (float)(i - startSample) / SampleRate;
                    if (lt > 2.4f) break;

                    float attack = Mathf.Clamp01(lt / 0.008f);
                    float env1 = attack * Mathf.Exp(-lt * decay);
                    float env2 = attack * Mathf.Exp(-lt * (decay * 1.9f));
                    float env3 = attack * Mathf.Exp(-lt * (decay * 3.4f));

                    float bell =
                        Mathf.Sin(2f * Mathf.PI * f * lt) * env1 * 1.00f +
                        Mathf.Sin(2f * Mathf.PI * (f * 2.00f) * lt) * env2 * 0.42f +
                        Mathf.Sin(2f * Mathf.PI * (f * 2.756f) * lt) * env3 * 0.24f +
                        Mathf.Sin(2f * Mathf.PI * (f * 0.50f) * lt) * env1 * 0.22f;

                    data[i] += bell * noteGain;
                }
            }

            // Warm nostalgic relief chord bloom starting when the clock flips to 6:00 AM (~1.75s)
            float[] chordFreqs = { 261.63f, 329.63f, 392.00f, 523.25f, 587.33f }; // C major 9
            int chordStart = Mathf.RoundToInt(1.75f * SampleRate);
            for (int i = chordStart; i < samples; i++)
            {
                float lt = (float)(i - chordStart) / SampleRate;
                float fadeIn = Mathf.Clamp01(lt / 0.45f);
                float fadeOut = Mathf.Clamp01((duration - (float)i / SampleRate) / 0.75f);
                float env = fadeIn * fadeOut * 0.075f;
                float chord = 0f;
                for (int c = 0; c < chordFreqs.Length; c++)
                {
                    chord += Mathf.Sin(2f * Mathf.PI * chordFreqs[c] * lt);
                }
                data[i] += chord * env;
            }

            // Soft limiter & tail fade
            for (int i = 0; i < samples; i++)
            {
                float tail = Mathf.Clamp01((samples - 1 - i) / (SampleRate * 0.08f));
                data[i] = Mathf.Clamp((float)Math.Tanh(data[i] * 1.08f) * 0.88f * tail, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(key, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _cache[key] = clip;
            return clip;
        }
        #endregion
    }
}
