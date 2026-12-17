using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tylerland.Core
{
    /// <summary>
    /// Cross-scene launch parameters passed from MainMenu scene to SampleScene.
    /// </summary>
    public static class SceneLaunchRequest
    {
        public static bool LaunchedFromMainMenu = false;
        public static bool StartNewRun = true;
        public static int RequestedNight = 1;
    }

    /// <summary>
    /// Section 3.1: Game Flow State Machine.
    /// Central manager owning the active game mode/state and coordinating transitions.
    /// Transitions follow strict rules with black fade transitions.
    /// </summary>
    public class GameFlowManager : Singleton<GameFlowManager>
    {
        [Header("Timing Parameters (Roadmap 3.1)")]
        [Tooltip("Black fade duration between states")]
        [SerializeField] private float _fadeDuration = 0.6f;

        [Tooltip("Duration of 'Night N, 12:00 AM' intro card")]
        [SerializeField] private float _nightIntroDuration = 3.0f;

        [Header("State Tracking (Read Only)")]
        [SerializeField] private GameState _currentState = GameState.Boot;
        [SerializeField] private bool _isPaused = false;
        [SerializeField] private bool _isTransitioning = false;
        private bool _isCelebrating6AM = false;
        private bool _isNightEndingTransition = false;

        [Header("Optional References")]
        [SerializeField] private ScreenFader _screenFader;

        // Transition validation lookup table
        private readonly Dictionary<GameState, HashSet<GameState>> _allowedTransitions =
            new Dictionary<GameState, HashSet<GameState>>
            {
                { GameState.Boot,       new HashSet<GameState> { GameState.Menu, GameState.NightIntro } },
                { GameState.Menu,       new HashSet<GameState> { GameState.NightIntro } },
                { GameState.NightIntro, new HashSet<GameState> { GameState.NightActive, GameState.Menu } },
                { GameState.NightActive,new HashSet<GameState> { GameState.NightEnd, GameState.Dead, GameState.Menu, GameState.NightIntro } },
                { GameState.NightEnd,   new HashSet<GameState> { GameState.Salary, GameState.Choice, GameState.Shop, GameState.Minigame, GameState.NightIntro, GameState.Menu, GameState.Victory } },
                { GameState.Salary,     new HashSet<GameState> { GameState.Choice, GameState.Shop, GameState.Minigame, GameState.Victory, GameState.NightIntro, GameState.Menu } },
                { GameState.Choice,     new HashSet<GameState> { GameState.Shop, GameState.Minigame, GameState.NightIntro, GameState.Victory, GameState.Menu } },
                { GameState.Shop,       new HashSet<GameState> { GameState.Choice, GameState.Minigame, GameState.NightIntro, GameState.Victory, GameState.Menu } },
                { GameState.Minigame,   new HashSet<GameState> { GameState.Choice, GameState.Shop, GameState.NightIntro, GameState.Victory, GameState.Menu } },
                { GameState.Dead,       new HashSet<GameState> { GameState.RunReset, GameState.NightIntro, GameState.Menu } },
                { GameState.RunReset,   new HashSet<GameState> { GameState.Menu, GameState.NightIntro } },
                { GameState.Victory,    new HashSet<GameState> { GameState.RunReset, GameState.Menu } }
            };

        public GameState CurrentState => _currentState;
        public bool IsPaused => _isPaused;
        public bool IsTransitioning => _isTransitioning;
        public bool IsCelebrating6AM => _isCelebrating6AM;
        public bool IsNightEndCutsceneActive => _isNightEndingTransition || _isCelebrating6AM;

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicateInstance) return;

            if (_screenFader == null)
            {
                _screenFader = GetComponentInChildren<ScreenFader>();
                if (_screenFader == null)
                {
                    var faderObj = new GameObject("ScreenFader");
                    faderObj.transform.SetParent(transform);
                    _screenFader = faderObj.AddComponent<ScreenFader>();
                }
            }
        }

        private void Start()
        {
            // Subscribe to external events that trigger transitions
            GameEvents.OnNightCompleted += HandleNightCompleted;
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnPlayerDied += HandlePlayerDied;

            // Boot state initial progression
            if (_currentState == GameState.Boot)
            {
                StartCoroutine(BootSequence());
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightCompleted -= HandleNightCompleted;
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
        }

        private IEnumerator BootSequence()
        {
            Debug.Log("[GameFlowManager] Booting Tylerland Systems...");
            yield return new WaitForSeconds(0.5f);
            TransitionTo(GameState.Menu);
        }

        #region Public Transition Triggers
        /// <summary>
        /// Request a state transition. Validates transition rules and executes with fade.
        /// </summary>
        public bool TransitionTo(GameState targetState)
        {
            if (_isTransitioning)
            {
                Debug.LogWarning($"[GameFlowManager] Cannot transition to {targetState}; already transitioning.");
                return false;
            }

            if (!_allowedTransitions.TryGetValue(_currentState, out var validTargets) || !validTargets.Contains(targetState))
            {
                Debug.LogError($"[GameFlowManager] Invalid transition: {_currentState} -> {targetState}. Ignored.");
                return false;
            }

            StartCoroutine(ExecuteTransition(targetState));
            return true;
        }

        /// <summary>
        /// Starts a new run or continues to the night intro from the Menu.
        /// </summary>
        public void StartNightRun()
        {
            if (_currentState == GameState.Menu)
            {
                TransitionTo(GameState.NightIntro);
            }
        }

        /// <summary>
        /// Immediately cancels any running screen fade and clears its raycast blocker.
        /// Prevents ScreenFaderCanvas (sortingOrder 999) from getting stuck blocking UI clicks across rapid scene switches.
        /// </summary>
        public void ResetScreenFadeImmediate()
        {
            _isCelebrating6AM = false;
            _isNightEndingTransition = false;
            if (_screenFader != null)
            {
                _screenFader.ClearOverlayCard();
                _screenFader.SetAlphaImmediate(0f);
            }
        }

        /// <summary>
        /// Restarts the currently active night cleanly from Pause or Game Over.
        /// </summary>
        public void RestartCurrentNight()
        {
            if (_isPaused)
            {
                _isPaused = false;
                GameEvents.TriggerPauseToggled(false);
            }
            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (Tylerland.Office.CameraMonitorSystem.HasInstance)
            {
                Tylerland.Office.CameraMonitorSystem.Instance.SetMonitorRaised(false, immediate: true);
            }
            if (Tylerland.Office.PlayerViewController.HasInstance)
            {
                Tylerland.Office.PlayerViewController.Instance.SetMonitorState(false);
            }
            if (Tylerland.Office.AttackResolver.HasInstance)
            {
                Tylerland.Office.AttackResolver.Instance.ClearAllThreats();
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.RestoreNightStartSnapshot();
            }

            StopAllCoroutines();
            ResetScreenFadeImmediate();
            _suppressNextNightStartedBroadcast = false;
            _isTransitioning = false;
            StartCoroutine(ExecuteTransition(GameState.NightIntro));
        }

        /// <summary>
        /// Cleanly exits the office scene and loads the dedicated MainMenu scene if present in Build Settings.
        /// </summary>
        public void ReturnToMainMenuScene()
        {
            if (_isPaused)
            {
                _isPaused = false;
                GameEvents.TriggerPauseToggled(false);
            }
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            StopAllCoroutines();
            ResetScreenFadeImmediate();
            _suppressNextNightStartedBroadcast = false;
            _isTransitioning = false;
            GameState previousState = _currentState;
            _currentState = GameState.Menu;
            GameEvents.TriggerGameStateChanged(previousState, GameState.Menu);

            if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            {
                SceneLaunchRequest.LaunchedFromMainMenu = false;
                SceneManager.LoadScene("MainMenu");
            }
            else
            {
                Debug.LogWarning("[GameFlowManager] 'MainMenu' scene not in Build Settings yet; staying in Menu state.");
            }
        }

        /// <summary>
        /// Launches the gameplay scene cleanly from MainMenu or starts NightIntro if already in SampleScene.
        /// </summary>
        public void BeginGameplayFromMenu(bool newRun, int targetNight = 1)
        {
            if (_isPaused)
            {
                _isPaused = false;
                GameEvents.TriggerPauseToggled(false);
            }
            Time.timeScale = 1f;
            AudioListener.pause = false;

            // Clean up any active office/combat/UI state (crucial when restarting directly from Game Over!)
            CleanupActiveOfficeState();

            StopAllCoroutines();
            ResetScreenFadeImmediate();
            _suppressNextNightStartedBroadcast = false;
            _isTransitioning = false;

            if (RunManager.HasInstance)
            {
                if (newRun)
                {
                    RunManager.ClearSavedActiveRun();
                    RunManager.Instance.StartNewRun();
                    RunManager.Instance.State.currentNight = Mathf.Max(1, targetNight);
                }
                else
                {
                    // CONTINUE: restore the exact saved active run (night, money, upgrades, weapons, animatronic damage/Nightmare states)
                    if (!RunManager.Instance.LoadActiveRunFromDisk())
                    {
                        RunManager.Instance.StartNewRun();
                        RunManager.Instance.State.currentNight = Mathf.Max(1, targetNight);
                    }
                    else
                    {
                        RunManager.Instance.ClearNightDamageCounters();
                    }
                }
            }

            GameState prevState = _currentState;
            _currentState = GameState.Menu;
            if (prevState != GameState.Menu)
            {
                // Immediately hide GameOver / BetweenNightsUI so the player cannot double-click during the fade
                GameEvents.TriggerGameStateChanged(prevState, GameState.Menu);
            }
            StartCoroutine(ExecuteTransition(GameState.NightIntro));
        }

        private static void CleanupActiveOfficeState()
        {
            if (NightClock.HasInstance) NightClock.Instance.StopClock();
            if (Tylerland.Office.QteSystem.HasInstance) Tylerland.Office.QteSystem.Instance.CancelActiveQte();
            if (Tylerland.Office.CameraMonitorSystem.HasInstance) Tylerland.Office.CameraMonitorSystem.Instance.SetMonitorRaised(false, immediate: true);
            if (Tylerland.Office.PlayerViewController.HasInstance) Tylerland.Office.PlayerViewController.Instance.SetMonitorState(false);
            if (Tylerland.Office.AttackResolver.HasInstance) Tylerland.Office.AttackResolver.Instance.ClearAllThreats();
            if (Tylerland.Animatronics.AnimatronicManager.HasInstance) Tylerland.Animatronics.AnimatronicManager.Instance.ResetAllToHome();
        }

        /// <summary>
        /// Immediately cleans up active office threats/clock and switches state to Minigame (used by playtest hotkeys).
        /// </summary>
        public void ForceEnterMinigameState()
        {
            if (_isPaused)
            {
                _isPaused = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                GameEvents.TriggerPauseToggled(false);
            }
            StopAllCoroutines();
            _isTransitioning = false;
            ResetScreenFadeImmediate();
            CleanupActiveOfficeState();

            GameState prev = _currentState;
            _currentState = GameState.Minigame;
            GameEvents.TriggerGameStateChanged(prev, GameState.Minigame);
        }

        /// <summary>
        /// Toggles pause state. Only allowed during NightActive.
        /// Freezes clock, AI tick, and audio timers.
        /// </summary>
        public void TogglePause()
        {
            if (!GameStateRules.CanPause(_currentState))
            {
                Debug.LogWarning($"[GameFlowManager] Pause not allowed in state {_currentState}.");
                return;
            }

            _isPaused = !_isPaused;
            Time.timeScale = _isPaused ? 0f : 1f;
            AudioListener.pause = _isPaused;
            GameEvents.TriggerPauseToggled(_isPaused);
            Debug.Log($"[GameFlowManager] Game {(_isPaused ? "PAUSED" : "RESUMED")}");
        }
        #endregion

        #region Internal Transition Coroutine
        private IEnumerator ExecuteTransition(GameState targetState)
        {
            _isTransitioning = true;
            GameState previousState = _currentState;
            Debug.Log($"[GameFlowManager] Transition START: [{previousState}] -> [{targetState}]");

            // 1. Unpause if transitioning out of paused state
            if (_isPaused)
            {
                _isPaused = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                GameEvents.TriggerPauseToggled(false);
            }

            // 1.5. Immediately lock all gameplay inputs & HUD the instant NightEnd transition starts
            if (targetState == GameState.NightEnd && previousState == GameState.NightActive)
            {
                _isNightEndingTransition = true;
                CleanupActiveOfficeState();
            }

            // 2. Fade to black
            if (_screenFader != null && _fadeDuration > 0f)
            {
                yield return _screenFader.FadeToBlack(_fadeDuration);
            }

            // 2.5. 10A: FNAF-style 5:59 -> 6:00 AM celebration beat + Westminster clock chime before Between-Nights UI opens
            if (targetState == GameState.NightEnd && previousState == GameState.NightActive)
            {
                int completedNight = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
                _isCelebrating6AM = true;
                const float sixAmDuration = 4.15f;
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetSixAmVictoryChimeClip(), 0.90f, ignoreListenerPause: true);
                if (_screenFader != null)
                {
                    _screenFader.ShowSixAmCelebration(completedNight, sixAmDuration);
                }
                yield return new WaitForSecondsRealtime(sixAmDuration);
                if (_screenFader != null)
                {
                    _screenFader.ClearOverlayCard();
                }
                _isCelebrating6AM = false;
                _isNightEndingTransition = false;
            }

            // 3. Update state
            _currentState = targetState;
            GameEvents.TriggerGameStateChanged(previousState, targetState);

            // 4. Special state handling during black screen
            if (targetState == GameState.NightIntro)
            {
                int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
                if (_suppressNextNightStartedBroadcast)
                {
                    _suppressNextNightStartedBroadcast = false;
                }
                else
                {
                    Debug.Log($"[GameFlowManager] Broadcasting OnNightStarted({night}) for NightIntro.");
                    GameEvents.TriggerNightStarted(night);
                }

                float introDuration = _nightIntroDuration;
                if (TylerlandBootstrap.HasInstance)
                {
                    var cfg = TylerlandBootstrap.Instance.GetConfigForNight(night);
                    if (cfg != null && cfg.nightIntroDuration > 0f)
                    {
                        introDuration = cfg.nightIntroDuration;
                    }
                }

                // 9A: Show classic FNAF-style 12:00 AM / NIGHT X analog intro card + CRT audio sting while faded to black
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetNightIntroCardClip(), 0.80f, ignoreListenerPause: true);
                if (_screenFader != null)
                {
                    _screenFader.ShowNightIntroCard(night, introDuration);
                }
                yield return new WaitForSecondsRealtime(introDuration);
                if (_screenFader != null)
                {
                    _screenFader.ClearOverlayCard();
                }

                // Auto-advance from NightIntro to NightActive
                _currentState = GameState.NightActive;
                GameEvents.TriggerGameStateChanged(GameState.NightIntro, GameState.NightActive);
            }
            else if (targetState == GameState.NightEnd || targetState == GameState.Dead)
            {
                CleanupActiveOfficeState();
            }
            else if (targetState == GameState.RunReset)
            {
                GameEvents.TriggerRunReset();
                yield return new WaitForSeconds(0.5f);
                // Auto-advance to Menu
                _currentState = GameState.Menu;
                GameEvents.TriggerGameStateChanged(GameState.RunReset, GameState.Menu);
            }

            // 5. Fade from black
            if (_screenFader != null && _fadeDuration > 0f)
            {
                yield return _screenFader.FadeFromBlack(_fadeDuration);
            }

            _isTransitioning = false;
            Debug.Log($"[GameFlowManager] Transition COMPLETE: Now in [{_currentState}]");
        }
        #endregion

        #region Event Callbacks
        private void HandleNightCompleted(int nightNumber)
        {
            if (_currentState != GameState.NightActive) return;

            // Force transition even if NightIntro's FadeFromBlack is still finishing (e.g., pressing 'N' immediately on night start)
            if (_isTransitioning)
            {
                StopAllCoroutines();
                ResetScreenFadeImmediate();
                _isTransitioning = false;
                _suppressNextNightStartedBroadcast = false;
            }
            StartCoroutine(ExecuteTransition(GameState.NightEnd));
        }

        private bool _suppressNextNightStartedBroadcast = false;

        private void HandleNightStarted(int nightNumber)
        {
            if (_currentState != GameState.NightActive && _currentState != GameState.NightIntro)
            {
                _suppressNextNightStartedBroadcast = true;
                if (!TransitionTo(GameState.NightIntro))
                {
                    _suppressNextNightStartedBroadcast = false;
                }
            }
        }

        private void HandlePlayerDied(string killer)
        {
            if (_currentState == GameState.Dead || _currentState == GameState.Menu || _currentState == GameState.Victory)
                return;

            // Force death transition even if an earlier fade/intro transition was still in progress
            StopAllCoroutines();
            ResetScreenFadeImmediate();
            _isTransitioning = false;
            _suppressNextNightStartedBroadcast = false;
            StartCoroutine(ExecuteTransition(GameState.Dead));
        }
        #endregion
    }
}
