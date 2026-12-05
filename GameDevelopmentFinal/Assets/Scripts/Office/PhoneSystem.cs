using System;
using System.Collections;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Config;

namespace Tylerland.Office
{
    public enum PhoneCallState
    {
        Idle,
        Ringing,
        Active,
        Muted,
        Completed
    }

    /// <summary>
    /// Section 4.5: Phone System.
    /// Manages the introductory and lore telephone calls at the start of each night.
    /// Features auto-answer after 4s, audio playback with ducking, mute option (from Night 2),
    /// subtitles, and lore flag unlock triggers.
    /// </summary>
    public class PhoneSystem : Singleton<PhoneSystem>
    {
        protected override bool PersistAcrossScenes => false;
        [Header("Audio Source")]
        [SerializeField] private AudioSource _audioSource;

        [Header("Timings (Roadmap 4.5)")]
        [Tooltip("Ringing duration before auto-answering the phone")]
        [SerializeField] private float _ringDuration = 4.0f;

        [Tooltip("Delay in seconds after 12:00 AM shift start before phone starts ringing")]
        [SerializeField] private float _startDelay = 2.0f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private PhoneCallState _callState = PhoneCallState.Idle;
        [SerializeField] private bool _muteAllowed = false;
        [SerializeField] private string _currentSubtitle = "";

        private Coroutine _callRoutine;

        public PhoneCallState CallState => _callState;
        public bool IsCallActive => _callState == PhoneCallState.Active;
        public string CurrentSubtitle => _currentSubtitle;
        public bool MuteAllowed => _muteAllowed;

        protected override void Awake()
        {
            base.Awake();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
            }
        }

        private void Start()
        {
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnNightCompleted += HandleNightEndedOrDied;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnJumpscare += HandlePlayerDied;
            GameEvents.OnRunReset += HandleRunReset;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnNightCompleted -= HandleNightEndedOrDied;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnJumpscare -= HandlePlayerDied;
            GameEvents.OnRunReset -= HandleRunReset;
        }

        private void HandleNightEndedOrDied(int night) => StopCallImmediate();
        private void HandlePlayerDied(string killer) => StopCallImmediate();

        private void HandleNightStarted(int nightNumber)
        {
            // Fetch night config
            NightConfig config = null;
            if (TylerlandBootstrap.HasInstance)
            {
                config = TylerlandBootstrap.Instance.GetConfigForNight(nightNumber);
            }

            if (config != null)
            {
                TriggerNightCall(config);
            }
        }

        public void TriggerNightCall(NightConfig config)
        {
            if (_callRoutine != null) StopCoroutine(_callRoutine);
            _callRoutine = StartCoroutine(NightCallRoutine(config));
        }

        private IEnumerator NightCallRoutine(NightConfig config)
        {
            _callState = PhoneCallState.Idle;
            _muteAllowed = config.muteAllowed;
            _currentSubtitle = "";

            // Wait after shift begins
            yield return new WaitForSeconds(_startDelay);

            // Ringing state with vintage office phone ringtone
            _callState = PhoneCallState.Ringing;
            Debug.Log("[PhoneSystem] *RING* *RING* Phone is ringing...");
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.loop = false;
                _audioSource.clip = ProceduralAudioFactory.GetPhoneRingClip();
                _audioSource.volume = AudioSettingsManager.SfxVolume;
                _audioSource.Play();
            }

            float ringElapsed = 0f;
            while (ringElapsed < _ringDuration)
            {
                if (_audioSource != null) _audioSource.volume = AudioSettingsManager.SfxVolume;
                ringElapsed += Time.deltaTime;
                yield return null;
            }

            // Auto-answer call with handset pickup click + spoken telephone voice audio
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: true), AudioSettingsManager.SfxVolume);
            }

            _callState = PhoneCallState.Active;
            _currentSubtitle = config.phoneCallSubtitles;
            Debug.Log($"[PhoneSystem] Call answered! Message: \"{_currentSubtitle}\"");

            // Resolve spoken voice clip: Inspector override -> Resources/Audio/PhoneCalls/PhoneCall_Night{N} -> procedural fallback
            AudioClip voiceClip = config.phoneCallClip;
            if (voiceClip == null)
            {
                voiceClip = Resources.Load<AudioClip>($"Audio/PhoneCalls/PhoneCall_Night{config.nightNumber}");
            }
            if (voiceClip == null)
            {
                voiceClip = ProceduralAudioFactory.CreatePhoneSpeechFallbackClip(_currentSubtitle);
            }

            if (voiceClip != null && _audioSource != null)
            {
                _audioSource.clip = voiceClip;
                _audioSource.loop = false;
                _audioSource.volume = AudioSettingsManager.VoiceVolume;
                _audioSource.Play();

                // Wait for full spoken clip (tolerant of Pause where AudioListener.pause pauses isPlaying!)
                float voiceElapsed = 0f;
                float clipDur = Mathf.Max(0.5f, voiceClip.length);
                while (voiceElapsed < clipDur)
                {
                    if (_audioSource != null) _audioSource.volume = AudioSettingsManager.VoiceVolume;
                    if (!AudioListener.pause && Time.timeScale > 0f)
                    {
                        voiceElapsed += Time.deltaTime;
                    }
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(6.0f);
            }

            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: false), AudioSettingsManager.SfxVolume);
            }

            CompleteCall(config.nightNumber);
        }

        public void MuteCall()
        {
            if (!_muteAllowed || _callState != PhoneCallState.Active)
            {
                Debug.LogWarning("[PhoneSystem] Cannot mute: call not active or mute not permitted on this night.");
                return;
            }

            Debug.Log("[PhoneSystem] Call muted by player.");
            if (_callRoutine != null)
            {
                StopCoroutine(_callRoutine);
                _callRoutine = null;
            }
            _callState = PhoneCallState.Muted;
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: false), AudioSettingsManager.SfxVolume);
            }

            _currentSubtitle = "";
        }

        private void CompleteCall(int night)
        {
            _callRoutine = null;
            _callState = PhoneCallState.Completed;
            _currentSubtitle = "";

            // Unlock environmental lore flag if meta progression manager exists
            if (MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockLoreFlag($"LORE_CALL_NIGHT_{night}");
            }

            Debug.Log($"[PhoneSystem] Night {night} call completed.");
        }

        private void StopCallImmediate()
        {
            if (_callRoutine != null)
            {
                StopCoroutine(_callRoutine);
                _callRoutine = null;
            }
            if (_audioSource != null) _audioSource.Stop();
            _callState = PhoneCallState.Idle;
            _currentSubtitle = "";
        }

        private void HandleRunReset()
        {
            StopCallImmediate();
        }
    }
}
