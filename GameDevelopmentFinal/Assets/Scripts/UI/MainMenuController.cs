using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Tylerland.Config;
using Tylerland.Core;

namespace Tylerland.UI
{
    /// <summary>
    /// Controller for the dedicated MainMenu scene (Assets/Scenes/MainMenu.unity).
    /// Displays the live 45-degree, 360-rotating office diorama with doorway animatronics behind
    /// the centered "Tylerland: Animal Kingdom" logo and clean vertical menu (NEW GAME, CONTINUE,
    /// EXTRAS, SETTINGS, EXIT), with bone-gothic Extras (Night Select + Briefing + Stats) and Settings overlays.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scene Navigation")]
        [SerializeField] private string _gameplaySceneName = "SampleScene";

        private Canvas _canvas;
        private GameObject _titleScreenGroup;
        private GameObject _extrasPanel;
        private SettingsPanelUI _settingsPanel;
        private Text _continueSubLabel;
        private LayoutElement _continueBtnLayout;
        private Text _statsText;
        private Text _statusNotice;
        private bool _hasActiveRun = false;
        private int _continueNight = 1;
        private bool _isLaunching = false;

        private static Texture2D _vignetteTex;

        private void Awake()
        {
            _isLaunching = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (GameFlowManager.HasInstance)
            {
                GameFlowManager.Instance.ResetScreenFadeImmediate();
            }

            AudioSettingsManager.EnsureLoaded();
            BuildOfficeDioramaBackground();
            BuildMenuUI();
            RefreshPersistentStats();
        }

        private void BuildOfficeDioramaBackground()
        {
            var diorama = GetComponent<MainMenuOfficeDiorama>();
            if (diorama == null)
            {
                diorama = gameObject.AddComponent<MainMenuOfficeDiorama>();
            }
            diorama.Build();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (!escPressed && Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
#endif
            if (!escPressed) return;

            if (_settingsPanel != null && _settingsPanel.IsVisible)
            {
                _settingsPanel.SetVisible(false);
                if (_titleScreenGroup != null) _titleScreenGroup.SetActive(true);
            }
            else if (_extrasPanel != null && _extrasPanel.activeSelf)
            {
                _extrasPanel.SetActive(false);
                if (_titleScreenGroup != null) _titleScreenGroup.SetActive(true);
            }
        }

        private void BuildMenuUI()
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            _canvas = TylerlandUIKit.CreateOverlayCanvas("MainMenu_Canvas", 100, transform);

            // Transparent root container so the live 45-deg rotating 3D office diorama renders directly behind the UI!
            var rootGo = new GameObject("MainMenuRoot", typeof(RectTransform));
            rootGo.transform.SetParent(_canvas.transform, false);
            var root = rootGo.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // Atmospheric dark side & edge vignette (matching the reference's dark frame while keeping the rotating office clear!)
            var vigGo = new GameObject("MenuVignette", typeof(RectTransform), typeof(RawImage));
            vigGo.transform.SetParent(root, false);
            var vigRt = vigGo.GetComponent<RectTransform>();
            vigRt.anchorMin = Vector2.zero;
            vigRt.anchorMax = Vector2.one;
            vigRt.offsetMin = Vector2.zero;
            vigRt.offsetMax = Vector2.zero;
            var vigImg = vigGo.GetComponent<RawImage>();
            vigImg.texture = GetOrCreateMenuVignetteTexture();
            vigImg.color = Color.white;
            vigImg.raycastTarget = false;

            // --- CENTERED TITLE SCREEN GROUP (Logo + Vertical Text Menu) ---
            var titleGroupGo = new GameObject("TitleScreenGroup", typeof(RectTransform));
            titleGroupGo.transform.SetParent(root, false);
            var tgRt = titleGroupGo.GetComponent<RectTransform>();
            tgRt.anchorMin = Vector2.zero;
            tgRt.anchorMax = Vector2.one;
            tgRt.offsetMin = Vector2.zero;
            tgRt.offsetMax = Vector2.zero;
            _titleScreenGroup = titleGroupGo;

            // 1. Top-Center Oval Crest Logo (mainmenu.logo.png)
            if (art != null && art.mainMenuLogo != null)
            {
                var logoGo = new GameObject("MainMenuLogo", typeof(RectTransform), typeof(Image));
                logoGo.transform.SetParent(titleGroupGo.transform, false);
                var logoRt = logoGo.GetComponent<RectTransform>();
                logoRt.anchorMin = new Vector2(0.26f, 0.565f);
                logoRt.anchorMax = new Vector2(0.74f, 0.975f);
                logoRt.offsetMin = Vector2.zero;
                logoRt.offsetMax = Vector2.zero;
                var logoImg = logoGo.GetComponent<Image>();
                logoImg.sprite = art.mainMenuLogo;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;

                var logoShadow = logoGo.AddComponent<Shadow>();
                logoShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
                logoShadow.effectDistance = new Vector2(0f, -6f);
            }
            else
            {
                var fallbackLogo = TylerlandUIKit.CreateText(titleGroupGo.transform, "TYLERLAND\n<size=24>ANIMAL KINGDOM</size>", 72, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
                fallbackLogo.rectTransform.anchorMin = new Vector2(0.25f, 0.62f);
                fallbackLogo.rectTransform.anchorMax = new Vector2(0.75f, 0.94f);
                fallbackLogo.rectTransform.offsetMin = Vector2.zero;
                fallbackLogo.rectTransform.offsetMax = Vector2.zero;
            }

            // 2. Centered Vertical Text Menu directly under the logo (matching reference image!)
            var menuCol = new GameObject("CenteredMenuColumn", typeof(RectTransform));
            menuCol.transform.SetParent(titleGroupGo.transform, false);
            var mcRt = menuCol.GetComponent<RectTransform>();
            mcRt.anchorMin = new Vector2(0.32f, 0.11f);
            mcRt.anchorMax = new Vector2(0.68f, 0.555f);
            mcRt.offsetMin = Vector2.zero;
            mcRt.offsetMax = Vector2.zero;

            var vlg = menuCol.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            CreateTitleTextButton(menuCol.transform, "NEW GAME", () => LaunchGameplay(newRun: true, night: 1), out _);
            var continueBtn = CreateTitleTextButton(menuCol.transform, "CONTINUE", () =>
            {
                if (_hasActiveRun)
                    LaunchGameplay(newRun: false, night: Mathf.Clamp(_continueNight, 1, 7));
                else
                    LaunchGameplay(newRun: true, night: 1);
            }, out var continueTitleTxt);
            _continueBtnLayout = continueBtn.GetComponent<LayoutElement>();

            // Night progression sub-label tucked directly UNDER "CONTINUE" (collapsed cleanly when no progression exists)
            var subGo = new GameObject("ContinueNightSubLabel", typeof(RectTransform));
            subGo.transform.SetParent(continueBtn.transform, false);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(1f, 0.34f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;

            _continueSubLabel = TylerlandUIKit.CreateText(subGo.transform, "", 20, new Color(0.76f, 0.72f, 0.66f, 0.94f), TextAnchor.UpperCenter, FontStyle.Bold);
            _continueSubLabel.raycastTarget = false;
            _continueSubLabel.rectTransform.anchorMin = Vector2.zero;
            _continueSubLabel.rectTransform.anchorMax = Vector2.one;
            _continueSubLabel.rectTransform.offsetMin = Vector2.zero;
            _continueSubLabel.rectTransform.offsetMax = Vector2.zero;
            var subOut = _continueSubLabel.gameObject.AddComponent<Outline>();
            subOut.effectColor = new Color(0.05f, 0.04f, 0.04f, 0.90f);
            subOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Shift "CONTINUE" text slightly upward only when sub-label is shown (managed in RefreshPersistentStats)
            continueTitleTxt.name = "ContinueMainText";

            CreateTitleTextButton(menuCol.transform, "EXTRAS", () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                _titleScreenGroup.SetActive(false);
                if (_extrasPanel != null) _extrasPanel.SetActive(true);
            }, out _);
            CreateTitleTextButton(menuCol.transform, "SETTINGS", () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                _titleScreenGroup.SetActive(false);
                _settingsPanel.SetVisible(true);
            }, out _);
            CreateTitleTextButton(menuCol.transform, "EXIT", QuitGame, out _);

            // Subtle error/status line at bottom center
            _statusNotice = TylerlandUIKit.CreateText(titleGroupGo.transform, "", 16, new Color(1f, 0.55f, 0.55f), TextAnchor.MiddleCenter);
            _statusNotice.rectTransform.anchorMin = new Vector2(0.15f, 0.02f);
            _statusNotice.rectTransform.anchorMax = new Vector2(0.85f, 0.07f);
            _statusNotice.rectTransform.offsetMin = Vector2.zero;
            _statusNotice.rectTransform.offsetMax = Vector2.zero;

            // --- EXTRAS OVERLAY PANEL (Bone-Gothic mainmenu.panel.png: Night Select + Briefing + Stats) ---
            BuildExtrasPanel(root);

            // --- SETTINGS OVERLAY PANEL (Shared Bone-Gothic SettingsPanelUI) ---
            _settingsPanel = new SettingsPanelUI(root, () =>
            {
                if (_titleScreenGroup != null) _titleScreenGroup.SetActive(true);
            });
        }

        private static Button CreateTitleTextButton(Transform parent, string label, UnityAction onClick, out Text labelText)
        {
            var go = new GameObject("MenuBtn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            // Transparent hit area (subtle translucent hover strip so text stays crisp over the rotating office)
            var hitImg = go.GetComponent<Image>();
            hitImg.sprite = TylerlandUIKit.WhiteSprite;
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 72f;
            le.minHeight = 64f;

            var txt = TylerlandUIKit.CreateText(go.transform, label, 50, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
            txt.raycastTarget = false;
            var trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var outline = txt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.04f, 0.04f, 0.92f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            var shadow = txt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.90f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = txt;
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors;
            cb.normalColor = new Color(0.88f, 0.85f, 0.79f, 1f);
            cb.highlightedColor = new Color(1.0f, 0.99f, 0.95f, 1f);
            cb.pressedColor = new Color(0.68f, 0.64f, 0.58f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (onClick != null) btn.onClick.AddListener(onClick);
            labelText = txt;
            return btn;
        }

        private void BuildExtrasPanel(Transform parent)
        {
            var panel = TylerlandUIKit.CreateGothicPanel(parent, "ExtrasPanel", withHeaderBar: true);
            panel.anchorMin = new Vector2(0.14f, 0.06f);
            panel.anchorMax = new Vector2(0.86f, 0.94f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            _extrasPanel = panel.gameObject;

            // Header inside mainmenu.panel.png's top band
            var header = TylerlandUIKit.CreateText(panel, "EXTRAS — NIGHT SELECT & SECURITY BRIEFING", 30, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
            header.rectTransform.anchorMin = new Vector2(0.03f, 0.892f);
            header.rectTransform.anchorMax = new Vector2(0.97f, 0.978f);
            header.rectTransform.offsetMin = Vector2.zero;
            header.rectTransform.offsetMax = Vector2.zero;

            // Body below divider
            var body = new GameObject("ExtrasBody", typeof(RectTransform));
            body.transform.SetParent(panel, false);
            var brt = body.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.035f, 0.035f);
            brt.anchorMax = new Vector2(0.965f, 0.875f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;

            var vlg = body.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 16, 14);
            vlg.spacing = 14f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Persistent Meta Stats Bar
            _statsText = TylerlandUIKit.CreateText(body.transform, "", 20, TylerlandUIKit.BoneFill, TextAnchor.MiddleCenter, FontStyle.Bold);
            _statsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            // Quick Night Select Row (N1 - N7)
            var nightLabel = TylerlandUIKit.CreateText(body.transform, "JUMP DIRECTLY TO NIGHT (1–7):", 17, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            nightLabel.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            var nightRow = new GameObject("NightSelectRow", typeof(RectTransform));
            nightRow.transform.SetParent(body.transform, false);
            var nightHlg = nightRow.AddComponent<HorizontalLayoutGroup>();
            nightHlg.spacing = 10f;
            nightHlg.childForceExpandWidth = true;
            nightRow.AddComponent<LayoutElement>().preferredHeight = 56f;

            for (int n = 1; n <= 7; n++)
            {
                int nightIdx = n;
                TylerlandUIKit.CreateGothicButton(nightRow.transform, $"NIGHT {n}", isExitStyle: n >= 6, () => LaunchGameplay(newRun: true, night: nightIdx), 54f, 17);
            }

            // Security Guard Briefing & Controls
            var briefHdr = TylerlandUIKit.CreateText(body.transform, "SECURITY GUARD BRIEFING & CONTROLS", 18, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            briefHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            string briefingBody =
                "<b><color=#dfd7c8>• HUB-AND-STATION OFFICE & DARK-ROOM DEFENSES</color></b>\n" +
                "Start at the <b>Central Office Desk</b> (Mask + Phone). Move to any of the 4 <b>Directional Stations</b> to access its local Iron Door, local Wall Monitor, and dark intermediate room. Counter breaches with your <b>Portable Flashlight (100s battery)</b> or <b>Central Desk Mask</b>.\n\n" +
                "<b><color=#dfd7c8>• SHATTERED, NIGHTMARE FORMS & TRUE ENDING</color></b>\n" +
                "Each door has permanent-break <b>Durability</b>. Minigames unlock 1-use/run counter-weapons (Shattered tonight -> Nightmare next night). Encounter all 4 Nightmares in one run to unlock <b>CREATE</b>, <b>Night 6 Vessel</b>, and <b>Night 7 True Vessel</b>.\n\n" +
                "<b><color=#dfd7c8>• OFFICE CONTROLS</color></b>\n" +
                "<b>A / D</b> — Turn Left / Right   |   <b>W</b> — Enter Faced Dark Room   |   <b>S</b> — Return to Desk\n" +
                "<b>X</b> — Equip/Remove Mask (Central Desk only; disabled Night 6)   |   <b>SPACE</b> — Local Monitor / QTE\n" +
                "<b>E</b> — Local Iron Door   |   <b>F</b> — Portable Flashlight   |   <b>Z</b> — Status Tab   |   <b>Q</b> — Weapon   |   <b>R</b> — Repair Kit   |   <b>ESC</b> — Pause";

            var bodyTxt = TylerlandUIKit.CreateText(body.transform, briefingBody, 18, TylerlandUIKit.BoneText, TextAnchor.UpperLeft);
            bodyTxt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Back Button
            var backBtn = TylerlandUIKit.CreateGothicButton(body.transform, "←  BACK TO MAIN MENU  [ESC]", isExitStyle: false, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                _extrasPanel.SetActive(false);
                if (_titleScreenGroup != null) _titleScreenGroup.SetActive(true);
            }, 60f, 20);
            backBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;

            _extrasPanel.SetActive(false);
        }

        private static Texture2D GetOrCreateMenuVignetteTexture()
        {
            if (_vignetteTex != null) return _vignetteTex;
            const int W = 256;
            const int H = 144;
            _vignetteTex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float ny = (y / (float)(H - 1)) * 2f - 1f;
                for (int x = 0; x < W; x++)
                {
                    float nx = (x / (float)(W - 1)) * 2f - 1f;
                    // Stronger side framing (matching the black left/right edges in the reference) + soft center readability veil
                    float sideFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.88f, Mathf.Abs(nx)));
                    float vertFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 1.05f, Mathf.Abs(ny))) * 0.55f;
                    float alpha = Mathf.Clamp01(0.18f + sideFade * 0.82f + vertFade * 0.40f);
                    px[y * W + x] = new Color32(4, 4, 6, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            _vignetteTex.SetPixels32(px);
            _vignetteTex.Apply(false, true);
            return _vignetteTex;
        }

        private void RefreshPersistentStats()
        {
            int soulCoins = 0;
            int bestNight = 1;
            int totalRuns = 0;

            if (MetaProgressionManager.HasInstance)
            {
                soulCoins = MetaProgressionManager.Instance.SoulCoins;
                bestNight = MetaProgressionManager.Instance.BestNight;
                totalRuns = MetaProgressionManager.Instance.State.totalRuns;
            }
            else
            {
                // Read saved JSON directly if MetaProgressionManager hasn't been booted yet in MainMenu scene
                string path = Path.Combine(Application.persistentDataPath, "tylerland_meta.json");
                if (File.Exists(path))
                {
                    try
                    {
                        var wrapper = JsonUtility.FromJson<SaveDataWrapper>(File.ReadAllText(path));
                        if (wrapper != null && wrapper.metaState != null)
                        {
                            soulCoins = wrapper.metaState.soulCoins;
                            bestNight = Mathf.Max(1, wrapper.metaState.bestNightReached);
                            totalRuns = wrapper.metaState.totalRuns;
                        }
                    }
                    catch { /* ignore corrupted preview read */ }
                }
            }

            // Read the ACTUAL saved active run (not lifetime bestNight!) for the CONTINUE button
            _hasActiveRun = RunManager.TryLoadActiveRunFromDisk(out RunState activeRun);
            _continueNight = _hasActiveRun ? Mathf.Clamp(activeRun.currentNight, 1, 7) : 1;

            bool hasProgression = _hasActiveRun;
            if (_continueSubLabel != null)
            {
                _continueSubLabel.transform.parent.gameObject.SetActive(hasProgression);
                _continueSubLabel.text = hasProgression ? $"NIGHT {_continueNight}" : "";

                // Keep the button compact when blank, and neatly roomed for the sub-label underneath when an active run exists
                if (_continueBtnLayout != null)
                {
                    _continueBtnLayout.preferredHeight = hasProgression ? 86f : 72f;
                    _continueBtnLayout.minHeight = hasProgression ? 82f : 64f;
                    var mainTxtTf = _continueBtnLayout.transform.Find("ContinueMainText");
                    if (mainTxtTf != null)
                    {
                        var mrt = mainTxtTf.GetComponent<RectTransform>();
                        if (mrt != null)
                        {
                            mrt.anchorMin = new Vector2(0f, hasProgression ? 0.24f : 0f);
                            mrt.anchorMax = Vector2.one;
                        }
                    }
                }
            }

            if (_statsText != null)
            {
                _statsText.text = $"✦ SOUL COINS: <b>{soulCoins}</b>     |     ★ BEST NIGHT: <b>NIGHT {bestNight}</b>     |     SHIFTS LOGGED: <b>{totalRuns}</b>";
            }
        }

        private void LaunchGameplay(bool newRun, int night)
        {
            if (_isLaunching) return;
            _isLaunching = true;

            AudioSettingsManager.PlayTestTone(false);

            if (newRun)
            {
                RunManager.ClearSavedActiveRun();
            }

            SceneLaunchRequest.LaunchedFromMainMenu = true;
            SceneLaunchRequest.StartNewRun = newRun;
            SceneLaunchRequest.RequestedNight = Mathf.Clamp(night, 1, 7);

            if (GameFlowManager.HasInstance)
            {
                GameFlowManager.Instance.ResetScreenFadeImmediate();
            }

            if (GameFlowManager.HasInstance && RunManager.HasInstance)
            {
                if (newRun)
                {
                    RunManager.Instance.StartNewRun();
                    RunManager.Instance.State.currentNight = SceneLaunchRequest.RequestedNight;
                }
                else if (RunManager.Instance.LoadActiveRunFromDisk())
                {
                    SceneLaunchRequest.RequestedNight = Mathf.Clamp(RunManager.Instance.CurrentNight, 1, 7);
                }
                else
                {
                    RunManager.Instance.StartNewRun();
                    RunManager.Instance.State.currentNight = SceneLaunchRequest.RequestedNight;
                }
            }

            if (Application.CanStreamedLevelBeLoaded(_gameplaySceneName))
            {
                SceneManager.LoadScene(_gameplaySceneName);
            }
            else
            {
                _isLaunching = false;
                if (_statusNotice != null)
                {
                    _statusNotice.text = $"Scene '{_gameplaySceneName}' is not in Build Settings! Run Tylerland -> 4. Setup MainMenu & Build Settings.";
                }
            }
        }

        private void QuitGame()
        {
            if (MetaProgressionManager.HasInstance) MetaProgressionManager.Instance.SaveToDisk();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
