using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Tylerland.Core;
using Tylerland.Office;

namespace Tylerland.UI
{
    /// <summary>
    /// Proper UGUI Pause Menu overlay for SampleScene.
    /// Triggered by ESC (when camera monitor is lowered) or P during NightActive.
    /// Includes Resume, Settings (with Voice/Audio sliders), Restart Night, Main Menu, and Quit.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        private Canvas _canvas;
        private GameObject _backdrop;
        private GameObject _mainPausePanel;
        private SettingsPanelUI _settingsPanel;
        private Text _shiftSubtitle;

        private void Awake()
        {
            BuildUI();
            SetPauseOverlayVisible(false);
        }

        private void OnEnable()
        {
            GameEvents.OnPauseToggled += HandlePauseToggled;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPauseToggled -= HandlePauseToggled;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void Update()
        {
            if (!GameFlowManager.HasInstance) return;
            if (GameFlowManager.Instance.CurrentState != GameState.NightActive) return;
            if (Tylerland.Animatronics.JumpscareManager.HasInstance && Tylerland.Animatronics.JumpscareManager.Instance.IsJumpscarePlaying) return;

            var kb = Keyboard.current;
            bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool pPressed = kb != null && kb.pKey.wasPressedThisFrame;

#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!escPressed && Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
            if (!pPressed && Input.GetKeyDown(KeyCode.P)) pPressed = true;
#endif

            if (!escPressed && !pPressed) return;

            // If paused & inside settings sub-menu, ESC returns to pause menu first
            if (GameFlowManager.Instance.IsPaused)
            {
                if (escPressed && _settingsPanel != null && _settingsPanel.IsVisible)
                {
                    _settingsPanel.SetVisible(false);
                    if (_mainPausePanel != null) _mainPausePanel.SetActive(true);
                    return;
                }
                GameFlowManager.Instance.TogglePause();
                return;
            }

            GameFlowManager.Instance.TogglePause();
        }

        private void HandlePauseToggled(bool isPaused)
        {
            SetPauseOverlayVisible(isPaused);
        }

        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.NightActive)
            {
                SetPauseOverlayVisible(false);
            }
        }

        private void SetPauseOverlayVisible(bool visible)
        {
            if (_backdrop != null) _backdrop.SetActive(visible);
            if (visible)
            {
                TylerlandUIKit.EnsureEventSystem();
                if (_mainPausePanel != null) _mainPausePanel.SetActive(true);
                if (_settingsPanel != null) _settingsPanel.SetVisible(false);
                UpdateShiftSubtitle();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void UpdateShiftSubtitle()
        {
            if (_shiftSubtitle == null) return;
            int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
            string time = NightClock.HasInstance ? NightClock.Instance.GetDisplayTimeString() : "12 AM";
            _shiftSubtitle.text = $"Night {night}  •  {time}  —  Clock, Doors & AI Suspended";
        }

        private void BuildUI()
        {
            _canvas = TylerlandUIKit.CreateOverlayCanvas("PauseMenu_Canvas", 500, transform);

            var bg = TylerlandUIKit.CreatePanel(_canvas.transform, "PauseBackdrop", new Color(0.03f, 0.03f, 0.035f, 0.88f), true);
            _backdrop = bg.gameObject;

            // Main Pause Card — custom hand-drawn bone-bordered lion panel (pausemenu.panel.png)
            var card = TylerlandUIKit.CreateGothicPanel(bg, "MainPausePanel", withHeaderBar: false);
            card.anchorMin = new Vector2(0.30f, 0.14f);
            card.anchorMax = new Vector2(0.70f, 0.86f);
            card.offsetMin = Vector2.zero;
            card.offsetMax = Vector2.zero;
            _mainPausePanel = card.gameObject;

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(52, 52, 46, 44);
            vlg.spacing = 16f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header row with custom Pause icon (mainmenu.icons.png)
            var titleRow = new GameObject("PauseTitleRow", typeof(RectTransform));
            titleRow.transform.SetParent(card, false);
            var thlg = titleRow.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 16f;
            thlg.childAlignment = TextAnchor.MiddleCenter;
            thlg.childForceExpandWidth = false;
            thlg.childForceExpandHeight = false;
            titleRow.AddComponent<LayoutElement>().preferredHeight = 56f;

            TylerlandUIKit.CreateMenuIcon(titleRow.transform, MenuIconKind.Pause, 34f, TylerlandUIKit.BoneText);
            var title = TylerlandUIKit.CreateText(titleRow.transform, "GAME PAUSED", 38, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            _shiftSubtitle = TylerlandUIKit.CreateText(card, "Surveillance Suspended", 18, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleCenter, FontStyle.Italic);
            _shiftSubtitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var div = TylerlandUIKit.CreatePanel(card, "Div", new Color(0.84f, 0.80f, 0.72f, 0.35f), false);
            div.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

            TylerlandUIKit.CreateGothicButton(card, "RESUME SHIFT  [ESC]", isExitStyle: false, () =>
            {
                if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused)
                    GameFlowManager.Instance.TogglePause();
            }, 64f, 21, MenuIconKind.Play);

            TylerlandUIKit.CreateGothicButton(card, "SETTINGS (VOICE / AUDIO / DISPLAY)", isExitStyle: false, () =>
            {
                _mainPausePanel.SetActive(false);
                _settingsPanel.SetVisible(true);
            }, 62f, 19, MenuIconKind.Gear);

            TylerlandUIKit.CreateGothicButton(card, "RESTART CURRENT NIGHT", isExitStyle: false, () =>
            {
                if (GameFlowManager.HasInstance)
                    GameFlowManager.Instance.RestartCurrentNight();
            }, 58f, 19);

            TylerlandUIKit.CreateGothicButton(card, "RETURN TO MAIN MENU", isExitStyle: false, () =>
            {
                if (GameFlowManager.HasInstance)
                    GameFlowManager.Instance.ReturnToMainMenuScene();
            }, 58f, 19);

            TylerlandUIKit.CreateGothicButton(card, "QUIT GAME", isExitStyle: true, () =>
            {
                if (MetaProgressionManager.HasInstance) MetaProgressionManager.Instance.SaveToDisk();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }, 58f, 19, MenuIconKind.Close);

            // Settings Sub-Panel (shared bone-gothic component!)
            _settingsPanel = new SettingsPanelUI(bg, () =>
            {
                if (_mainPausePanel != null) _mainPausePanel.SetActive(true);
            });
        }
    }
}
