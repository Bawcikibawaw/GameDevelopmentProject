using System.Collections.Generic;
using UnityEngine;
using Tylerland.Config;
using Tylerland.Office;

namespace Tylerland.Core
{
    /// <summary>
    /// Centralized runtime voiceline pool manager & playback controller for Tyler (Normal & Nightmare)
    /// and Erle (Normal & Nightmare Good Cop / Bad Cop).
    /// - Uses per-pool non-repeating shuffle selection so clips cycle cleanly without back-to-back duplicates.
    /// - Keeps dedicated channels for Tyler and Erle so urgent hallway cues (Gimmick orders, Attack, Defend, Good/Bad Cop)
    ///   cleanly preempt lower-priority stage/random chatter while respecting AudioSettingsManager.VoiceVolume.
    /// </summary>
    public class AnimatronicVoicelinePlayer : MonoBehaviour
    {
        private static AnimatronicVoicelinePlayer _instance;

        private AnimatronicVoicelineBank _bank;
        private AudioSource _tylerSource;
        private AudioSource _erleSource;
        private AudioSource _orvilleSource;
        private int _tylerActivePriority;
        private int _erleActivePriority;
        private int _orvilleActivePriority;
        private float _tylerClipEndTime;
        private float _erleClipEndTime;
        private float _orvilleClipEndTime;

        private readonly Dictionary<string, int> _lastPoolIndices = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        private static AnimatronicVoicelinePlayer EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("Tylerland_AnimatronicVoicelines");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AnimatronicVoicelinePlayer>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            _bank = AnimatronicVoicelineBank.LoadOrResolve();
            _tylerSource = CreateVoiceSource();
            _erleSource = CreateVoiceSource();
            _orvilleSource = CreateVoiceSource();

            GameEvents.OnJumpscare += HandleStopAllString;
            GameEvents.OnPlayerDied += HandleStopAllString;
            GameEvents.OnNightCompleted += HandleStopAllInt;
            GameEvents.OnRunReset += HandleStopAllVoid;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            GameEvents.OnJumpscare -= HandleStopAllString;
            GameEvents.OnPlayerDied -= HandleStopAllString;
            GameEvents.OnNightCompleted -= HandleStopAllInt;
            GameEvents.OnRunReset -= HandleStopAllVoid;
        }

        private AudioSource CreateVoiceSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = false;
            return src;
        }

        private void HandleStopAllString(string _) => StopAllImmediate();
        private void HandleStopAllInt(int _) => StopAllImmediate();
        private void HandleStopAllVoid() => StopAllImmediate();

        public static void StopAll()
        {
            if (_instance != null) _instance.StopAllImmediate();
        }

        private void StopAllImmediate()
        {
            if (_tylerSource != null) _tylerSource.Stop();
            if (_erleSource != null) _erleSource.Stop();
            if (_orvilleSource != null) _orvilleSource.Stop();
            _tylerActivePriority = 0;
            _erleActivePriority = 0;
            _orvilleActivePriority = 0;
            _tylerClipEndTime = 0f;
            _erleClipEndTime = 0f;
            _orvilleClipEndTime = 0f;
        }

        #region Public Gameplay Triggers
        /// <summary>
        /// Normal / Shattered Tyler: Plays a random clip from Phase 1..4 pool (stageIndex 0..3).
        /// </summary>
        public static bool PlayTylerPhase(int stageIndex)
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            int clamped = Mathf.Clamp(stageIndex, 0, 3);
            AudioClip clip = inst.PickNoRepeat($"tyler_phase_{clamped}", bank.GetTylerPhasePool(clamped));
            return inst.PlayOnTyler(clip, priority: 1, volumeScale: 0.88f, allowDuckDuringPhone: true);
        }

        /// <summary>
        /// Normal / Shattered Tyler: Plays a random Attack clip when breaching into the Center Dark Room.
        /// </summary>
        public static bool PlayTylerAttack()
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            AudioClip clip = inst.PickNoRepeat("tyler_normal_attack", bank.tylerNormalAttackClips);
            return inst.PlayOnTyler(clip, priority: 3, volumeScale: 1.0f, allowDuckDuringPhone: false);
        }

        /// <summary>
        /// Tyler (Normal/Shattered OR Nightmare): Plays a random Defend clip when repelled via door block or post-breach counter.
        /// </summary>
        public static bool PlayTylerDefend(bool isNightmare)
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            AudioClip[] pool = isNightmare ? bank.tylerNightmareDefendClips : bank.tylerNormalDefendClips;
            string key = isNightmare ? "tyler_nm_defend" : "tyler_norm_defend";
            AudioClip clip = inst.PickNoRepeat(key, pool);
            return inst.PlayOnTyler(clip, priority: 3, volumeScale: 0.96f, allowDuckDuringPhone: false);
        }

        /// <summary>
        /// Nightmare Tyler: Plays the EXACT Obedience Order voiceline when issuing a hallway command:
        /// - HideYourFace -> TylerNightmareGimmick 1.mp3 ("Hide your face.")
        /// - LookAtMe     -> TylerNightmareGimmick 2.mp3 ("Look at me.")
        /// - DontMove     -> TylerNightmareGimmick 3.mp3 ("Don't move.")
        /// </summary>
        public static bool PlayTylerNightmareGimmick(TylerObedienceCommand command)
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;

            AudioClip clip;
            switch (command)
            {
                case TylerObedienceCommand.HideYourFace:
                    clip = bank.tylerGimmickHideYourFace;
                    break;
                case TylerObedienceCommand.LookAtMe:
                    clip = bank.tylerGimmickLookAtMe;
                    break;
                default:
                    clip = bank.tylerGimmickDontMove;
                    break;
            }
            return inst.PlayOnTyler(clip, priority: 5, volumeScale: 1.0f, allowDuckDuringPhone: false);
        }

        /// <summary>
        /// Nightmare Tyler: Plays a random prowl/stage-advance clip from TylerNightmareRandom1..7.
        /// </summary>
        public static bool PlayTylerNightmareRandom()
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            AudioClip clip = inst.PickNoRepeat("tyler_nm_random", bank.tylerNightmareRandomClips);
            return inst.PlayOnTyler(clip, priority: 1, volumeScale: 0.90f, allowDuckDuringPhone: true);
        }

        /// <summary>
        /// Normal / Shattered Erle: Plays a random line from Erle1..5.
        /// </summary>
        public static bool PlayErleNormal(bool highPriority = false)
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            AudioClip clip = inst.PickNoRepeat("erle_normal", bank.erleNormalClips);
            return inst.PlayOnErle(clip, priority: highPriority ? 3 : 1, volumeScale: highPriority ? 0.98f : 0.84f, allowDuckDuringPhone: !highPriority);
        }

        /// <summary>
        /// Nightmare Erle: Plays a random Good Cop (ErleGoodCop1..5) or Bad Cop (ErleBadCop..5) voiceline.
        /// </summary>
        public static bool PlayErleNightmareCop(bool isBadCop, bool highPriority = false)
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            AudioClip[] pool = isBadCop ? bank.erleNightmareBadCopClips : bank.erleNightmareGoodCopClips;
            string key = isBadCop ? "erle_nm_badcop" : "erle_nm_goodcop";
            AudioClip clip = inst.PickNoRepeat(key, pool);
            return inst.PlayOnErle(clip, priority: highPriority ? 4 : 2, volumeScale: highPriority ? 1.0f : 0.88f, allowDuckDuringPhone: !highPriority);
        }

        /// <summary>
        /// Orville: Plays Orville_01_Idle_Call.mp3 while lurking in CAM 03 or retreating on camera.
        /// </summary>
        public static bool PlayOrvilleIdleCall()
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            return inst.PlayOnOrville(bank.orvilleIdleCall, priority: 1, volumeScale: 0.78f, allowDuckDuringPhone: true);
        }

        /// <summary>
        /// Orville: Plays Orville_02_Approach.mp3 when advancing stages or surging forward.
        /// </summary>
        public static bool PlayOrvilleApproach()
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            return inst.PlayOnOrville(bank.orvilleApproach, priority: 2, volumeScale: 0.88f, allowDuckDuringPhone: true);
        }

        /// <summary>
        /// Orville: Plays Orville_03_Siren_Warning.mp3 when breaching into the Right Dark Room.
        /// </summary>
        public static bool PlayOrvilleSirenWarning()
        {
            var inst = EnsureInstance();
            var bank = inst.GetBank();
            if (bank == null) return false;
            return inst.PlayOnOrville(bank.orvilleSirenWarning, priority: 4, volumeScale: 0.96f, allowDuckDuringPhone: false);
        }
        #endregion

        #region Channel Playback & Shuffle Selection
        private AnimatronicVoicelineBank GetBank()
        {
            if (_bank == null) _bank = AnimatronicVoicelineBank.LoadOrResolve();
            return _bank;
        }

        private AudioClip PickNoRepeat(string poolKey, AudioClip[] pool)
        {
            if (pool == null || pool.Length == 0) return null;

            // Count valid non-null entries
            int validCount = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null) validCount++;
            }
            if (validCount == 0) return null;

            if (validCount == 1)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    if (pool[i] != null) return pool[i];
                }
            }

            _lastPoolIndices.TryGetValue(poolKey, out int lastIdx);
            if (!_lastPoolIndices.ContainsKey(poolKey)) lastIdx = -1;

            int chosen = -1;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int idx = Random.Range(0, pool.Length);
                if (pool[idx] != null && idx != lastIdx)
                {
                    chosen = idx;
                    break;
                }
            }

            if (chosen < 0)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    if (pool[i] != null && i != lastIdx)
                    {
                        chosen = i;
                        break;
                    }
                }
            }

            if (chosen < 0) chosen = 0;
            _lastPoolIndices[poolKey] = chosen;
            return pool[chosen];
        }

        private float ResolveVolume(float volumeScale, bool allowDuckDuringPhone)
        {
            float vol = AudioSettingsManager.VoiceVolume * volumeScale;
            if (allowDuckDuringPhone && PhoneSystem.HasInstance && PhoneSystem.Instance.IsCallActive)
            {
                vol *= 0.45f;
            }
            return Mathf.Clamp01(vol);
        }

        private bool PlayOnTyler(AudioClip clip, int priority, float volumeScale, bool allowDuckDuringPhone)
        {
            if (clip == null || _tylerSource == null) return false;
            if (_tylerSource.isPlaying && Time.time < _tylerClipEndTime && priority < _tylerActivePriority)
            {
                return false;
            }

            _tylerSource.Stop();
            _tylerSource.clip = clip;
            _tylerSource.volume = ResolveVolume(volumeScale, allowDuckDuringPhone);
            _tylerSource.Play();
            _tylerActivePriority = priority;
            _tylerClipEndTime = Time.time + clip.length;
            return true;
        }

        private bool PlayOnErle(AudioClip clip, int priority, float volumeScale, bool allowDuckDuringPhone)
        {
            if (clip == null || _erleSource == null) return false;
            if (_erleSource.isPlaying && Time.time < _erleClipEndTime && priority < _erleActivePriority)
            {
                return false;
            }

            _erleSource.Stop();
            _erleSource.clip = clip;
            _erleSource.volume = ResolveVolume(volumeScale, allowDuckDuringPhone);
            _erleSource.Play();
            _erleActivePriority = priority;
            _erleClipEndTime = Time.time + clip.length;
            return true;
        }

        private bool PlayOnOrville(AudioClip clip, int priority, float volumeScale, bool allowDuckDuringPhone)
        {
            if (clip == null || _orvilleSource == null) return false;
            if (_orvilleSource.isPlaying && Time.time < _orvilleClipEndTime && priority < _orvilleActivePriority)
            {
                return false;
            }

            _orvilleSource.Stop();
            _orvilleSource.clip = clip;
            _orvilleSource.volume = ResolveVolume(volumeScale, allowDuckDuringPhone);
            _orvilleSource.Play();
            _orvilleActivePriority = priority;
            _orvilleClipEndTime = Time.time + clip.length;
            return true;
        }
        #endregion
    }
}
