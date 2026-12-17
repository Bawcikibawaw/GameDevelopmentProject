using UnityEngine;
using UnityEngine.SceneManagement;
using Tylerland.Animatronics;
using Tylerland.Office;

namespace Tylerland.Core
{
    /// <summary>
    /// Persistent dual-track music controller with smooth crossfading and automatic phone-call ducking:
    /// - Off-Shift Theme (Tylerland_BetweenNightsTheme): Main Menu, Night End Clipboard, Mara's Shop,
    ///   Character Minigames, Newspapers, Soul Shop, CREATE, Codex, Victory, and Game Over.
    /// - Night Shift Theme (Tylerland_ShiftTheme): NightIntro and NightActive shifts, automatically ducking
    ///   while Phone Guy is speaking and silencing cleanly during Jumpscares or Pause.
    /// </summary>
    public class MenuMusicManager : MonoBehaviour
    {
        private const string OffShiftResourcePath = "Audio/Music/Tylerland_BetweenNightsTheme";
        private const string ShiftResourcePath = "Audio/Music/Tylerland_ShiftTheme";

        private const float FadeInSpeed = 1.10f;
        private const float FadeOutSpeed = 1.50f;
        private const float OffShiftBaseGain = 0.72f;
        private const float ShiftBaseGain = 0.52f;
        private const float PhoneDuckMultiplier = 0.35f;

        private static MenuMusicManager _instance;

        private AudioSource _offShiftSource;
        private AudioSource _shiftSource;
        private AudioClip _offShiftClip;
        private AudioClip _shiftClip;

        private float _offShiftWeight = 0f;
        private float _shiftWeight = 0f;
        private float _duckWeight = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureCreated()
        {
            if (_instance != null) return;
            var go = new GameObject("Tylerland_MenuMusic");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MenuMusicManager>();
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

            AudioSettingsManager.EnsureLoaded();

            _offShiftSource = CreateMusicSource(ignoreListenerPause: true);
            _shiftSource = CreateMusicSource(ignoreListenerPause: false);

            _offShiftClip = Resources.Load<AudioClip>(OffShiftResourcePath);
            if (_offShiftClip != null)
            {
                _offShiftSource.clip = _offShiftClip;
            }
            else
            {
                Debug.LogWarning($"[MenuMusicManager] Could not find off-shift theme at Resources/{OffShiftResourcePath}");
            }

            _shiftClip = Resources.Load<AudioClip>(ShiftResourcePath);
            if (_shiftClip != null)
            {
                _shiftSource.clip = _shiftClip;
            }
            else
            {
                Debug.LogWarning($"[MenuMusicManager] Could not find shift theme at Resources/{ShiftResourcePath}");
            }
        }

        private AudioSource CreateMusicSource(bool ignoreListenerPause)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = ignoreListenerPause;
            src.volume = 0f;
            return src;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void DetermineDesiredTrack(out bool wantOffShift, out bool wantShift)
        {
            wantOffShift = false;
            wantShift = false;

            if (JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying)
            {
                return;
            }

            string activeScene = SceneManager.GetActiveScene().name;
            if (string.Equals(activeScene, "MainMenu", System.StringComparison.OrdinalIgnoreCase))
            {
                wantOffShift = _offShiftClip != null;
                return;
            }

            if (!GameFlowManager.HasInstance)
            {
                return;
            }

            // Silence both music tracks during the 5:59 -> 6:00 AM Westminster chime celebration
            if (GameFlowManager.Instance.IsCelebrating6AM)
            {
                return;
            }

            GameState st = GameFlowManager.Instance.CurrentState;
            if (st == GameState.NightActive || st == GameState.NightIntro)
            {
                wantShift = _shiftClip != null && !GameFlowManager.Instance.IsPaused;
            }
            else
            {
                wantOffShift = _offShiftClip != null;
            }
        }

        private void Update()
        {
            DetermineDesiredTrack(out bool wantOffShift, out bool wantShift);
            float dt = Time.unscaledDeltaTime;
            float musicVol = AudioSettingsManager.MusicVolume;

            // Smoothly duck shift music when Phone Guy is actively speaking so dialogue stays crystal clear
            bool phoneTalking = PhoneSystem.HasInstance && PhoneSystem.Instance.IsCallActive;
            float targetDuck = phoneTalking ? PhoneDuckMultiplier : 1.0f;
            _duckWeight = Mathf.MoveTowards(_duckWeight, targetDuck, dt * 2.2f);

            // 1. Update Off-Shift Theme
            if (_offShiftSource != null && _offShiftClip != null)
            {
                if (wantOffShift)
                {
                    if (!_offShiftSource.isPlaying) _offShiftSource.Play();
                    _offShiftWeight = Mathf.MoveTowards(_offShiftWeight, 1f, dt * FadeInSpeed);
                }
                else
                {
                    _offShiftWeight = Mathf.MoveTowards(_offShiftWeight, 0f, dt * FadeOutSpeed);
                    if (_offShiftWeight <= 0.001f && _offShiftSource.isPlaying)
                    {
                        _offShiftSource.Pause();
                    }
                }
                _offShiftSource.volume = _offShiftWeight * OffShiftBaseGain * musicVol;
            }

            // 2. Update Night Shift Theme
            if (_shiftSource != null && _shiftClip != null)
            {
                if (wantShift)
                {
                    if (!_shiftSource.isPlaying) _shiftSource.Play();
                    _shiftWeight = Mathf.MoveTowards(_shiftWeight, 1f, dt * FadeInSpeed);
                }
                else
                {
                    // Drop instantly on jumpscare for sharp horror impact; fade smoothly on night end / exit
                    bool isJumpscare = JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying;
                    _shiftWeight = isJumpscare ? 0f : Mathf.MoveTowards(_shiftWeight, 0f, dt * FadeOutSpeed);
                    if (_shiftWeight <= 0.001f && _shiftSource.isPlaying)
                    {
                        _shiftSource.Pause();
                    }
                }
                _shiftSource.volume = _shiftWeight * ShiftBaseGain * _duckWeight * musicVol;
            }
        }
    }
}
