using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Tylerland.Core;
using Tylerland.Config;
using Tylerland.Animatronics;
using Tylerland.Office;
using Tylerland.Minigames;

namespace Tylerland.UI
{
    /// <summary>
    /// GDD §2.5, §3.8, §6, §7 & §8 Between-Nights Hub, Exclusive Routes, Narrative Minigames,
    /// Newspaper Clippings, Randomized Normal Market (5 of 70) & Soul Shop (3 of 25),
    /// Vessel CREATE Sequence, Codex Viewer, and Ending / Game Over Screens.
    /// </summary>
    public class BetweenNightsUI : MonoBehaviour
    {
        private enum HubSubView
        {
            RouteChoice,        // 6:00 AM Salary + Exclusive Route Choice (Normal Market OR Minigame + Soul Shop)
            NormalMarket,       // 5 random offers per night from 80-item RNG cycle (20 per animatronic); exit -> Next Night
            CharacterMinigame,  // Retro narrative sequence for Night 1..4 (no failure state)
            NewspaperClipping,  // Post-minigame lore clipping + permanent weapon unlock -> Soul Shop
            SoulShop,           // 3 random permanent offers per night from 24-item RNG cycle (6 per animatronic); exit -> Next Night
            CreateMinigame,     // Post-Night 5 True Route CREATE sequence (no newspaper) -> Night 6 Vessel
            Night6Transition,   // Post-Night 6 Vessel defeated -> Percival reveal & True Vessel weapon -> Night 7
            Codex,              // Permanent lore & newspaper archive
            Victory,            // Normal Ending (Night 5) or True Ending (Night 7)
            GameOver            // Run reset summary
        }

        private static readonly string[,] AnimForecastList =
        {
            { "sandy", "Sandy (Rear)" },
            { "orville", "Orville (Right)" },
            { "erle", "Erle (Left)" },
            { "tyler", "Tyler (Center)" }
        };

        private static readonly string[] ShopTabAnimIds = { "sandy", "erle", "orville", "tyler" };
        private static readonly string[] ShopTabAnimLabels = { "SANDY", "ERLE", "ORVILLE", "TYLER" };

        private Canvas _canvas;
        private GameObject _rootPanel;
        private GameObject _hubFrame;
        private RectTransform _customArtLayer;
        private ShopUIArtConfig _artConfig;

        private Text _headerTitle;
        private Text _headerSub;
        private Text _currencyText;
        private Text _feedbackText;
        private Text _customCurrencyText;
        private Text _customFeedbackText;
        private Transform _contentContainer;
        private Button _secondaryFooterBtn;
        private Text _secondaryFooterBtnText;
        private Button _primaryFooterBtn;
        private Text _primaryFooterBtnText;

        // Subtle Mara's Shop & Soul Shop idle animation targets
        private RectTransform _maraKeeperRect;
        private float _maraBaseAnchorY;
        private RectTransform _maraSignRect;
        private RectTransform _tipsJarRect;
        private RectTransform _soulKeeperRect;
        private RectTransform _deathSkullRect;
        private RectTransform _winBannerRect;
        private RectTransform _winCheckRect;
        private string _lastKillerId = "";
        private float _tipsJarBounceTimer;
        private int _tipsGivenCount;

        private static readonly string[] MaraTipQuotes =
        {
            "\"Ooh, shiny! Mara appreciates your tip, night guard!\"",
            "\"Clink-clink! May your doors hold 'til 6:00 AM!\"",
            "\"A generous guard? Careful, the others don't take bribes!\"",
            "\"Tips go straight toward... polishing my bells!\""
        };

        private HubSubView _subView = HubSubView.RouteChoice;
        private HubSubView _returnFromCodex = HubSubView.RouteChoice;
        private SalaryBreakdown? _lastSalary;
        private int _lastTransitionNight = -1;

        // Per-visit randomized shop pools (rolled once per intermission from the RNG cycle)
        // Normal Market: 5 items per animatronic tab (5 x 4 = 20 items/night)
        // Soul Shop: 3 unowned items per animatronic tab (3 x 4 = 12 items/night from 24 total)
        private List<ShopItemVariant>[] _rolledNormalOffersByTab;
        private int _selectedNormalShopTab = 0;
        private List<ShopItemVariant>[] _rolledSoulOffersByTab;
        private int _selectedSoulShopTab = 0;
        private readonly HashSet<string> _purchasedOfferIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        // Active character minigame night index (1=Sandy, 2=Orville, 3=Erle, 4=Tyler) & 2-page newspaper flip state
        private int _minigameNight = 1;
        private int _newspaperPageIndex = 0; // 0 = Front Broadsheet (click to flip), 1 = Reverse Confidential (Continue button unlocked)

        private void Awake()
        {
            _artConfig = ShopUIArtConfig.LoadOrResolve();
            BuildCanvas();
            SetVisible(false);
        }

        private void Update()
        {
            if (_rootPanel == null || !_rootPanel.activeSelf || _customArtLayer == null || !_customArtLayer.gameObject.activeSelf)
                return;

            if (_subView == HubSubView.NormalMarket)
            {
                float t = Time.unscaledTime;
                if (_maraKeeperRect != null)
                {
                    // Bottom-pivoted subtle breathing scale keeps Mara's arm firmly planted on the counter (zero gap!)
                    float breath = 1f + Mathf.Sin(t * 2.1f) * 0.012f;
                    _maraKeeperRect.localScale = new Vector3(1f, breath, 1f);
                }
                if (_maraSignRect != null)
                {
                    _maraSignRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.15f) * 1.1f);
                }
                if (_tipsJarBounceTimer > 0f && _tipsJarRect != null)
                {
                    _tipsJarBounceTimer = Mathf.Max(0f, _tipsJarBounceTimer - Time.unscaledDeltaTime * 4f);
                    float s = 1f + Mathf.Sin(_tipsJarBounceTimer * Mathf.PI) * 0.14f;
                    _tipsJarRect.localScale = new Vector3(s, s, 1f);
                }
            }
            else if (_subView == HubSubView.SoulShop)
            {
                if (_soulKeeperRect != null)
                {
                    float breath = 1f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.010f;
                    _soulKeeperRect.localScale = new Vector3(1f, breath, 1f);
                }
            }
            else if (_subView == HubSubView.GameOver)
            {
                if (_deathSkullRect != null)
                {
                    float t = Time.unscaledTime;
                    float pulse = 1f + Mathf.Sin(t * 2.2f) * 0.025f;
                    _deathSkullRect.localScale = new Vector3(pulse, pulse, 1f);
                    _deathSkullRect.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 1.4f) * 8f);
                }
            }
            else if (_subView == HubSubView.Victory)
            {
                float t = Time.unscaledTime;
                if (_winBannerRect != null)
                {
                    float bob = Mathf.Sin(t * 2.0f) * 5f;
                    _winBannerRect.anchoredPosition = new Vector2(0f, bob);
                    _winBannerRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.2f) * 1.4f);
                }
                if (_winCheckRect != null)
                {
                    float breath = 1f + Mathf.Sin(t * 1.5f) * 0.008f;
                    _winCheckRect.localScale = new Vector3(breath, breath, 1f);
                }
            }
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            GameEvents.OnNightStarted += HandleNightStartedResetCache;
            GameEvents.OnSalaryCalculated += HandleSalaryCalculated;
            GameEvents.OnMoneyChanged += HandleCurrencyChanged;
            GameEvents.OnSoulCoinsChanged += HandleCurrencyChanged;
            GameEvents.OnPlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnNightStarted -= HandleNightStartedResetCache;
            GameEvents.OnSalaryCalculated -= HandleSalaryCalculated;
            GameEvents.OnMoneyChanged -= HandleCurrencyChanged;
            GameEvents.OnSoulCoinsChanged -= HandleCurrencyChanged;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
        }

        private void HandleNightStartedResetCache(int night)
        {
            _lastSalary = null;
        }

        private void HandlePlayerDied(string killedBy)
        {
            _lastKillerId = killedBy ?? "";
        }

        private void Start()
        {
            if (GameFlowManager.HasInstance)
            {
                HandleGameStateChanged(GameFlowManager.Instance.CurrentState, GameFlowManager.Instance.CurrentState);
            }
        }

        private void HandleSalaryCalculated(SalaryBreakdown sb) => _lastSalary = sb;

        private SalaryBreakdown ResolveSalaryForNight(int completedNight)
        {
            if (_lastSalary.HasValue && _lastSalary.Value.nightNumber == completedNight)
            {
                return _lastSalary.Value;
            }
            if (RunManager.HasInstance && RunManager.Instance.LastSalaryBreakdown.HasValue &&
                RunManager.Instance.LastSalaryBreakdown.Value.nightNumber == completedNight)
            {
                return RunManager.Instance.LastSalaryBreakdown.Value;
            }
            int fallbackBase = 100 + (completedNight - 1) * 50;
            return new SalaryBreakdown(completedNight, fallbackBase, 0, 0, fallbackBase);
        }

        private void HandleCurrencyChanged(int newTotal, int delta)
        {
            if (_rootPanel != null && _rootPanel.activeSelf) UpdateCurrencyHeader();
        }

        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState == GameState.NightEnd || newState == GameState.Salary || newState == GameState.Choice)
            {
                int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
                bool allNightmares = RunManager.HasInstance && RunManager.Instance.State.AllFourNightmaresActive;

                if (_lastTransitionNight != night)
                {
                    _lastTransitionNight = night;
                    _rolledNormalOffersByTab = null;
                    _selectedNormalShopTab = 0;
                    _rolledSoulOffersByTab = null;
                    _selectedSoulShopTab = 0;
                    _purchasedOfferIds.Clear();
                }

                SetVisible(true);

                // GDD §6 & §8 Progression Routing:
                if (night == 5)
                {
                    if (allNightmares)
                    {
                        StartCreateSequence();
                    }
                    else
                    {
                        OpenSubView(HubSubView.Victory); // Normal Ending
                    }
                }
                else if (night == 6)
                {
                    OpenSubView(HubSubView.Night6Transition); // Vessel defeated -> True Vessel weapon -> Night 7
                }
                else if (night >= 7)
                {
                    OpenSubView(HubSubView.Victory); // True Ending
                }
                else
                {
                    OpenSubView(HubSubView.RouteChoice); // Nights 1-4: Exclusive Route Choice
                }
            }
            else if (newState == GameState.Victory)
            {
                SetVisible(true);
                OpenSubView(HubSubView.Victory);
            }
            else if (newState == GameState.Dead)
            {
                SetVisible(true);
                OpenSubView(HubSubView.GameOver);
            }
            else if (newState == GameState.Shop)
            {
                SetVisible(true);
                OpenSubView(HubSubView.NormalMarket);
            }
            else if (newState == GameState.Minigame)
            {
                SetVisible(true);
                StartCharacterMinigame(RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1);
            }
            else
            {
                SetVisible(false);
            }
        }

        private void SetVisible(bool visible)
        {
            if (_rootPanel != null) _rootPanel.SetActive(visible);
            if (visible)
            {
                TylerlandUIKit.EnsureEventSystem();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void BuildCanvas()
        {
            _canvas = TylerlandUIKit.CreateOverlayCanvas("BetweenNights_Canvas", 400, transform);
            var backdrop = TylerlandUIKit.CreatePanel(_canvas.transform, "Backdrop", TylerlandUIKit.BgBackdrop, true);
            _rootPanel = backdrop.gameObject;

            // Fullscreen layer for hand-drawn Clipboard, Mara's Shop, and Soul Shop art
            var artGo = new GameObject("CustomArtLayer", typeof(RectTransform));
            artGo.transform.SetParent(backdrop, false);
            _customArtLayer = artGo.GetComponent<RectTransform>();
            _customArtLayer.anchorMin = Vector2.zero;
            _customArtLayer.anchorMax = Vector2.one;
            _customArtLayer.offsetMin = Vector2.zero;
            _customArtLayer.offsetMax = Vector2.zero;
            _customArtLayer.gameObject.SetActive(false);

            var frame = TylerlandUIKit.CreatePanel(backdrop, "HubFrame", TylerlandUIKit.PanelDark, false);
            _hubFrame = frame.gameObject;
            frame.anchorMin = new Vector2(0.06f, 0.05f);
            frame.anchorMax = new Vector2(0.94f, 0.95f);
            frame.offsetMin = Vector2.zero;
            frame.offsetMax = Vector2.zero;
            TylerlandUIKit.AddBorder(frame.gameObject, TylerlandUIKit.AccentCrimson, 2.5f);

            var vlg = frame.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(34, 34, 24, 24);
            vlg.spacing = 14f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header Row
            var headerRow = new GameObject("HeaderRow", typeof(RectTransform));
            headerRow.transform.SetParent(frame, false);
            var headerHlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            headerHlg.childForceExpandWidth = true;
            headerHlg.childForceExpandHeight = false;
            headerRow.AddComponent<LayoutElement>().preferredHeight = 78f;

            var titleCol = new GameObject("TitleCol", typeof(RectTransform));
            titleCol.transform.SetParent(headerRow.transform, false);
            var titleVlg = titleCol.AddComponent<VerticalLayoutGroup>();
            titleVlg.spacing = 4f;
            _headerTitle = TylerlandUIKit.CreateText(titleCol.transform, "★ 6:00 AM", 36, TylerlandUIKit.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _headerSub = TylerlandUIKit.CreateText(titleCol.transform, "", 17, TylerlandUIKit.TextMuted, TextAnchor.MiddleLeft, FontStyle.Italic);

            _currencyText = TylerlandUIKit.CreateText(headerRow.transform, "", 20, TylerlandUIKit.TextPrimary, TextAnchor.MiddleRight, FontStyle.Bold);

            // Divider
            var div = TylerlandUIKit.CreatePanel(frame, "Divider", TylerlandUIKit.BorderSubtle, false);
            div.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

            // Feedback Banner
            _feedbackText = TylerlandUIKit.CreateText(frame, "", 17, new Color(0.4f, 0.95f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold);
            _feedbackText.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            // Dynamic Content Area
            var contentObj = new GameObject("ContentContainer", typeof(RectTransform));
            contentObj.transform.SetParent(frame, false);
            var contentVlg = contentObj.AddComponent<VerticalLayoutGroup>();
            contentVlg.spacing = 14f;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;
            contentObj.AddComponent<LayoutElement>().flexibleHeight = 1f;
            _contentContainer = contentObj.transform;

            // Footer Navigation Row
            var footerRow = new GameObject("FooterRow", typeof(RectTransform));
            footerRow.transform.SetParent(frame, false);
            var footerHlg = footerRow.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 18f;
            footerHlg.childForceExpandWidth = true;
            footerHlg.childForceExpandHeight = false;
            footerRow.AddComponent<LayoutElement>().preferredHeight = 60f;

            _secondaryFooterBtn = TylerlandUIKit.CreateButton(footerRow.transform, "📖 CODEX", TylerlandUIKit.BtnNeutral, OnSecondaryFooterClicked, 56f, 20);
            _secondaryFooterBtnText = _secondaryFooterBtn.GetComponentInChildren<Text>();

            _primaryFooterBtn = TylerlandUIKit.CreateButton(footerRow.transform, "▶ START NEXT NIGHT", TylerlandUIKit.AccentEmerald, OnPrimaryFooterClicked, 56f, 22);
            _primaryFooterBtnText = _primaryFooterBtn.GetComponentInChildren<Text>();
        }

        private void ClearContent()
        {
            if (_contentContainer != null)
            {
                for (int i = _contentContainer.childCount - 1; i >= 0; i--)
                {
                    Destroy(_contentContainer.GetChild(i).gameObject);
                }
            }
            if (_customArtLayer != null)
            {
                for (int i = _customArtLayer.childCount - 1; i >= 0; i--)
                {
                    Destroy(_customArtLayer.GetChild(i).gameObject);
                }
            }
            _customCurrencyText = null;
            _customFeedbackText = null;
            _maraKeeperRect = null;
            _maraSignRect = null;
            _tipsJarRect = null;
            _soulKeeperRect = null;
            _deathSkullRect = null;
            _winBannerRect = null;
            _winCheckRect = null;
        }

        private void SetUseCustomArtLayer(bool useCustomArt)
        {
            if (_customArtLayer != null) _customArtLayer.gameObject.SetActive(useCustomArt);
            if (_hubFrame != null) _hubFrame.SetActive(!useCustomArt);
        }

        private void UpdateCurrencyHeader()
        {
            int money = RunManager.HasInstance ? RunManager.Instance.Money : 0;
            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;
            int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
            int total = RunManager.HasInstance ? RunManager.Instance.TotalNights : 7;
            if (_currencyText != null)
            {
                _currencyText.text = $"SALARY: <color=#4ade80>${money}</color>   |   SOUL COINS: <color=#c084fc>✦ {souls}</color>\n<size=15><color=#94a3b8>Night {night} / {total}</color></size>";
            }
            if (_customCurrencyText != null)
            {
                if (_subView == HubSubView.NormalMarket)
                {
                    _customCurrencyText.text = $"<color=#fef08a><b>${money}</b></color>";
                }
                else if (_subView == HubSubView.SoulShop)
                {
                    _customCurrencyText.text = $"<b>{souls}</b>";
                }
                else
                {
                    _customCurrencyText.text = $"SALARY: <color=#4ade80><b>${money}</b></color>   |   SOUL COINS: <color=#e879f9><b>✦ {souls}</b></color>";
                }
            }
        }

        private void ShowFeedback(string msg, bool isError = false)
        {
            Color col = isError ? new Color(1f, 0.45f, 0.45f) : new Color(0.55f, 1f, 0.68f);
            if (_feedbackText != null)
            {
                _feedbackText.color = col;
                _feedbackText.text = msg;
            }
            if (_customFeedbackText != null)
            {
                _customFeedbackText.color = col;
                _customFeedbackText.text = msg;
            }
        }

        private void OpenSubView(HubSubView view)
        {
            _subView = view;
            ClearContent();
            if (_artConfig == null) _artConfig = ShopUIArtConfig.LoadOrResolve();

            int currentNight = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;

            _secondaryFooterBtn.gameObject.SetActive(false);
            _primaryFooterBtn.gameObject.SetActive(false);
            SetUseCustomArtLayer(false);

            switch (view)
            {
                case HubSubView.RouteChoice:
                    _returnFromCodex = HubSubView.RouteChoice;
                    if (_artConfig != null && _artConfig.HasNightEndArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomRouteChoiceView(currentNight);
                    }
                    else
                    {
                        _headerTitle.text = $"★ 6:00 AM — NIGHT {currentNight} COMPLETE";
                        _headerSub.text = "GDD Exclusive Intermission: Choose ONE route before entering the next night.";
                        _secondaryFooterBtn.gameObject.SetActive(true);
                        _secondaryFooterBtnText.text = "📖 VIEW CODEX";
                        _primaryFooterBtn.gameObject.SetActive(true);
                        _primaryFooterBtnText.text = $"⏭ SKIP SHOP — START NIGHT {currentNight + 1}";
                        BuildRouteChoiceView(currentNight);
                    }
                    break;

                case HubSubView.NormalMarket:
                    if (_artConfig != null && _artConfig.HasNormalShopArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomNormalMarketView(currentNight);
                    }
                    else
                    {
                        _headerTitle.text = "🛒 NORMAL MARKET (5 RANDOM OFFERS)";
                        _headerSub.text = "Run-scoped temporary upgrades (Salary $). Leaving starts the next night — Minigame & Soul Shop are locked for this intermission.";
                        _primaryFooterBtn.gameObject.SetActive(true);
                        _primaryFooterBtnText.text = $"▶ LEAVE MARKET & START NIGHT {currentNight + 1}";
                        BuildNormalMarketView();
                    }
                    break;

                case HubSubView.CharacterMinigame:
                    SetUseCustomArtLayer(true);
                    BuildCharacterMinigameView();
                    break;

                case HubSubView.NewspaperClipping:
                    _newspaperPageIndex = 0;
                    if (_artConfig != null && _artConfig.HasNewspaperArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomNewspaperView(_minigameNight, _newspaperPageIndex);
                    }
                    else
                    {
                        _headerTitle.text = "📰 ARCHIVE CLIPPING";
                        _headerSub.text = "Codex entry recorded permanently. Weapon unlocked for all runs (1 use per run).";
                        _primaryFooterBtn.gameObject.SetActive(true);
                        _primaryFooterBtnText.text = "✦ CONTINUE TO SOUL SHOP";
                        BuildNewspaperView(_minigameNight);
                    }
                    break;

                case HubSubView.SoulShop:
                    if (_artConfig != null && _artConfig.HasSoulShopArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomSoulShopView(currentNight);
                    }
                    else
                    {
                        _headerTitle.text = "✦ SOUL SHOP (3 PERMANENT OFFERS)";
                        _headerSub.text = "Permanent cross-run benefits with no trade-offs (Soul Coins ✦). Leaving starts the next night — Normal Market is locked.";
                        _primaryFooterBtn.gameObject.SetActive(true);
                        _primaryFooterBtnText.text = $"▶ LEAVE SOUL SHOP & START NIGHT {currentNight + 1}";
                        BuildSoulShopView();
                    }
                    break;

                case HubSubView.CreateMinigame:
                    SetUseCustomArtLayer(true);
                    BuildCreateMinigameView();
                    break;

                case HubSubView.Night6Transition:
                    _headerTitle.text = "★ VESSEL DEFEATED — PERCIVAL SUMMERS REVEALED";
                    _headerSub.text = "All four components severed. Special Boss Weapon acquired for Night 7 (True Vessel).";
                    _primaryFooterBtn.gameObject.SetActive(true);
                    _primaryFooterBtnText.text = "⚔ ENTER NIGHT 7 — TRUE VESSEL";
                    BuildNight6TransitionView();
                    break;

                case HubSubView.Codex:
                    if (_artConfig != null && _artConfig.HasMainMenuArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomCodexView();
                    }
                    else
                    {
                        _headerTitle.text = "📖 TYLERLAND CODEX";
                        _headerSub.text = "Permanent narrative records unlocked automatically through story progression.";
                        _secondaryFooterBtn.gameObject.SetActive(true);
                        _secondaryFooterBtnText.text = "← BACK";
                        BuildCodexView();
                    }
                    break;

                case HubSubView.Victory:
                    // Run completed (Normal Night 5 Ending or True Night 7 Ending) -> clear saved active run so Continue resets cleanly
                    RunManager.ClearSavedActiveRun();
                    _returnFromCodex = HubSubView.Victory;
                    bool isTrueEnding = RunManager.HasInstance && RunManager.Instance.State.trueEndingCompleted;
                    if (_artConfig != null && _artConfig.HasWinScreenArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomVictoryView(isTrueEnding);
                    }
                    else
                    {
                        _headerTitle.text = isTrueEnding ? "🏆 TRUE ENDING — TRUE VESSEL DEFEATED" : "★ NORMAL ENDING — 5 NIGHTS SURVIVED";
                        _headerSub.text = isTrueEnding
                            ? "Four critical hits landed before 6:00 AM. Percival Summers rests."
                            : "To unlock CREATE, Night 6 Vessel & Night 7 True Vessel: hit all 4 animatronics with their weapons and face all 4 Nightmares in one run.";
                        _secondaryFooterBtn.gameObject.SetActive(true);
                        _secondaryFooterBtnText.text = "📖 VIEW CODEX";
                        BuildVictoryView(isTrueEnding);
                    }
                    break;

                case HubSubView.GameOver:
                    if (_artConfig != null && _artConfig.HasDeathScreenArt)
                    {
                        SetUseCustomArtLayer(true);
                        BuildCustomGameOverView();
                    }
                    else
                    {
                        _headerTitle.text = "☠ SHIFT TERMINATED — RUN RESET";
                        _headerSub.text = "Death returns you to Night 1. Permanent weapon unlocks, Soul Coins, Soul Shop purchases, and Codex remain.";
                        BuildGameOverView();
                    }
                    break;
            }

            UpdateCurrencyHeader();
            ShowFeedback("");
        }

        private void OnSecondaryFooterClicked()
        {
            if (_subView == HubSubView.Codex) OpenSubView(_returnFromCodex);
            else OpenSubView(HubSubView.Codex);
        }

        private void OnPrimaryFooterClicked()
        {
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsTransitioning)
            {
                return;
            }
            if (_subView == HubSubView.NewspaperClipping)
            {
                OpenSubView(HubSubView.SoulShop);
                return;
            }
            if (_subView == HubSubView.Night6Transition)
            {
                if (RunManager.HasInstance) RunManager.Instance.AdvanceToNextNight();
                return;
            }
            if (RunManager.HasInstance)
            {
                if (RunManager.Instance.CurrentNight >= RunManager.Instance.TotalNights)
                {
                    if (GameFlowManager.HasInstance) GameFlowManager.Instance.ReturnToMainMenuScene();
                }
                else
                {
                    RunManager.Instance.AdvanceToNextNight();
                }
            }
        }

        #region Route Choice (Exclusive Normal Market vs Minigame + Soul Shop)
        private void BuildRouteChoiceView(int completedNight)
        {
            // Top Info Strip: Salary + Nightmare Intel
            var infoRow = new GameObject("InfoStrip", typeof(RectTransform));
            infoRow.transform.SetParent(_contentContainer, false);
            var infoHlg = infoRow.AddComponent<HorizontalLayoutGroup>();
            infoHlg.spacing = 18f;
            infoHlg.childForceExpandWidth = true;
            infoRow.AddComponent<LayoutElement>().preferredHeight = 148f;

            // Salary Breakdown
            var payCard = TylerlandUIKit.CreatePanel(infoRow.transform, "PaycheckCard", TylerlandUIKit.CardBg, false);
            TylerlandUIKit.AddBorder(payCard.gameObject, TylerlandUIKit.BorderSubtle, 1.5f);
            var payVlg = payCard.gameObject.AddComponent<VerticalLayoutGroup>();
            payVlg.padding = new RectOffset(20, 20, 12, 12);
            payVlg.spacing = 6f;

            var sb = ResolveSalaryForNight(completedNight);
            string dedLabel = (sb.repairDeductions > 0 && !string.IsNullOrEmpty(sb.damagedSummary))
                ? $"Animatronic Repair Deduction ({sb.damagedSummary})"
                : "Animatronic Repair Deduction";
            TylerlandUIKit.CreateText(payCard, $"NIGHT {completedNight} SALARY BREAKDOWN", 19, TylerlandUIKit.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            TylerlandUIKit.CreateText(payCard,
                $"Base Salary: <color=#4ade80>+${sb.baseSalary}</color>   |   Clean Bonus: <color=#4ade80>+${sb.cleanNightBonus}</color>   |   {dedLabel}: <color=#f87171>-${sb.repairDeductions}</color>\n" +
                $"<b>Net Shift Pay: <color=#38bdf8>+${sb.totalSalary}</color></b>",
                16, TylerlandUIKit.TextPrimary, TextAnchor.UpperLeft);

            // Nightmare Forecast
            var threatCard = TylerlandUIKit.CreatePanel(infoRow.transform, "NightmareCard", TylerlandUIKit.CardBg, false);
            TylerlandUIKit.AddBorder(threatCard.gameObject, TylerlandUIKit.AccentCrimson, 1.5f);
            var threatVlg = threatCard.gameObject.AddComponent<VerticalLayoutGroup>();
            threatVlg.padding = new RectOffset(20, 20, 12, 12);
            threatVlg.spacing = 6f;

            TylerlandUIKit.CreateText(threatCard, $"NIGHT {completedNight + 1} FORM FORECAST", 19, new Color(1f, 0.4f, 0.45f), TextAnchor.MiddleLeft, FontStyle.Bold);
            TylerlandUIKit.CreateText(threatCard, BuildNightmareForecastString(completedNight + 1), 15, TylerlandUIKit.TextPrimary, TextAnchor.UpperLeft);

            // Exclusive Route Cards (2 routes, mutually exclusive!)
            var routesRow = new GameObject("ExclusiveRoutesRow", typeof(RectTransform));
            routesRow.transform.SetParent(_contentContainer, false);
            var rHlg = routesRow.AddComponent<HorizontalLayoutGroup>();
            rHlg.spacing = 28f;
            rHlg.childForceExpandWidth = true;
            rHlg.childForceExpandHeight = true;
            var rLe = routesRow.AddComponent<LayoutElement>();
            rLe.flexibleHeight = 1f;
            rLe.minHeight = 320f;

            BuildRouteCard(
                routesRow.transform,
                "🛒 ROUTE A: NORMAL MARKET",
                "EXCLUSIVE ROUTE — SALARY ($)",
                "Inspect 20 random temporary upgrades per night across 4 animatronic tabs (5 each for Sandy, Orville, Erle, Tyler from the 80-item RNG cycle).\n\n<b>Leaving the Normal Market starts Night " + (completedNight + 1) + " directly.</b>",
                TylerlandUIKit.AccentBlue,
                "ENTER NORMAL MARKET",
                () => OpenSubView(HubSubView.NormalMarket));

            string weaponName = GetWeaponForNightMinigame(completedNight);
            bool alreadyUnlocked = MetaProgressionManager.HasInstance && MetaProgressionManager.Instance.HasUnlockedSoulItem(weaponName);
            string routeBDesc = alreadyUnlocked
                ? $"<b>{weaponName}</b> is already permanently unlocked! You may replay {GetCharacterNameForNight(completedNight)}'s retro minigame or proceed straight into the <b>Soul Shop</b> (3 random permanent upgrades).\n\n<b>Leaving the Soul Shop starts Night {completedNight + 1} directly.</b>"
                : $"Complete <b>{GetCharacterNameForNight(completedNight)}'s</b> retro narrative minigame (no game over) to permanently unlock the <b>{weaponName}</b>, read the newspaper clipping, and enter the <b>Soul Shop</b> (3 random permanent upgrades).\n\n<b>Leaving the Soul Shop starts Night {completedNight + 1} directly.</b>";

            BuildRouteCard(
                routesRow.transform,
                $"🎮 ROUTE B: {GetCharacterNameForNight(completedNight).ToUpper()} MINIGAME + SOUL SHOP",
                alreadyUnlocked ? "WEAPON UNLOCKED — SOUL SHOP (✦)" : $"UNLOCKS {weaponName.ToUpper()} + SOUL SHOP (✦)",
                routeBDesc,
                TylerlandUIKit.AccentPurple,
                alreadyUnlocked ? "ENTER MINIGAME / SOUL SHOP" : $"PLAY {GetCharacterNameForNight(completedNight).ToUpper()} MINIGAME",
                () => StartCharacterMinigame(completedNight));
        }

        private Button BuildRouteCard(Transform parent, string title, string badge, string desc, Color accentColor, string btnText, UnityEngine.Events.UnityAction onClick)
        {
            var card = TylerlandUIKit.CreatePanel(parent, "RouteCard", TylerlandUIKit.CardBg, false);
            TylerlandUIKit.AddBorder(card.gameObject, accentColor, 2f);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(26, 26, 22, 22);
            vlg.spacing = 12f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var strip = TylerlandUIKit.CreatePanel(card, "Bar", accentColor, false);
            strip.gameObject.AddComponent<LayoutElement>().preferredHeight = 6f;

            var b = TylerlandUIKit.CreateText(card, badge, 15, accentColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            var t = TylerlandUIKit.CreateText(card, title, 26, TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;

            var d = TylerlandUIKit.CreateText(card, desc, 17, TylerlandUIKit.TextMuted, TextAnchor.UpperCenter);
            d.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            return TylerlandUIKit.CreateButton(card, btnText, accentColor, onClick, 56f, 20);
        }

        private string BuildNightmareForecastString(int nextNight)
        {
            if (!RunManager.HasInstance) return "No animatronic intel available.";
            var st = RunManager.Instance.State;

            var parts = new List<string>(4);
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                string id = AnimForecastList[i, 0];
                string label = AnimForecastList[i, 1];
                if (st.IsNightmareState(id, nextNight))
                {
                    count++;
                    int shotN = st.GetShotNight(id);
                    parts.Add($"<color=#fde047><b>⚠ {label}: NIGHTMARE</b> (Hit Night {shotN})</color>");
                }
                else
                {
                    parts.Add($"<color=#f1f5f9>{label}: Normal</color>");
                }
            }
            if (count == 0)
            {
                return "All four animatronics remain in Normal form.\n<color=#f8e7d5>Hit all 4 with their special weapons & face all 4 Nightmares in one run for CREATE & Night 6.</color>";
            }
            return string.Join("\n", parts);
        }
        #endregion

        #region Normal Market (5x4 = 20 per Night across 4 Animatronic Tabs) & Soul Shop (3 per Night from 24-Item RNG Cycle)
        private void EnsureNormalOffersRolledForNight()
        {
            if (_rolledNormalOffersByTab != null) return;

            var ownedRun = RunManager.HasInstance ? RunManager.Instance.State.upgrades : null;
            _rolledNormalOffersByTab = new List<ShopItemVariant>[4];
            for (int t = 0; t < 4; t++)
            {
                _rolledNormalOffersByTab[t] = ShopCatalog.RollNormalMarketOffersForAnimatronic(
                    ShopTabAnimIds[t],
                    ShopCatalog.NormalMarketOffersPerNight,
                    ownedRun);
            }
            _purchasedOfferIds.Clear();
        }

        private void BuildNormalMarketView()
        {
            EnsureNormalOffersRolledForNight();
            _selectedNormalShopTab = Mathf.Clamp(_selectedNormalShopTab, 0, 3);

            // 4 Animatronic Tabs (5 items each = 20 items per night)
            var tabRow = new GameObject("AnimatronicTabRow", typeof(RectTransform));
            tabRow.transform.SetParent(_contentContainer, false);
            var tabHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 12f;
            tabHlg.childForceExpandWidth = true;
            tabRow.AddComponent<LayoutElement>().preferredHeight = 42f;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedNormalShopTab == tabIdx);
                var tabBtn = TylerlandUIKit.CreateButton(
                    tabRow.transform,
                    $"{ShopTabAnimLabels[t]} (5)",
                    active ? TylerlandUIKit.AccentGold : TylerlandUIKit.BtnNeutral,
                    () =>
                    {
                        _selectedNormalShopTab = tabIdx;
                        OpenSubView(HubSubView.NormalMarket);
                    },
                    40f, 17);
            }

            var tabOffers = _rolledNormalOffersByTab[_selectedNormalShopTab];

            var row = new GameObject("NormalMarketOffers", typeof(RectTransform));
            row.transform.SetParent(_contentContainer, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            row.AddComponent<LayoutElement>().flexibleHeight = 1f;

            int cash = RunManager.HasInstance ? RunManager.Instance.Money : 0;

            for (int i = 0; i < tabOffers.Count; i++)
            {
                var offer = tabOffers[i];
                bool bought = _purchasedOfferIds.Contains(offer.Id);

                var card = TylerlandUIKit.CreatePanel(row.transform, "Offer_" + offer.Id, TylerlandUIKit.CardBg, false);
                TylerlandUIKit.AddBorder(card.gameObject, bought ? TylerlandUIKit.AccentEmerald : TylerlandUIKit.AccentBlue, 1.5f);
                var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(14, 14, 14, 14);
                vlg.spacing = 8f;
                vlg.childForceExpandWidth = true;

                TylerlandUIKit.CreateText(card, $"{offer.AnimatronicLabel.ToUpper()} • {offer.Id.Replace("_", "-")}", 13, TylerlandUIKit.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
                TylerlandUIKit.CreateText(card, offer.DisplayName, 20, TylerlandUIKit.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);

                var desc = TylerlandUIKit.CreateText(card, offer.Description, 15, TylerlandUIKit.TextMuted, TextAnchor.UpperLeft);
                desc.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

                string btnLabel = bought ? "✓ PURCHASED" : $"BUY (${offer.Cost})";
                var btn = TylerlandUIKit.CreateButton(card, btnLabel, bought ? TylerlandUIKit.AccentEmerald : TylerlandUIKit.AccentBlue, () =>
                {
                    if (bought || !RunManager.HasInstance) return;
                    if (!RunManager.Instance.SpendMoney(offer.Cost))
                    {
                        ShowFeedback($"Need ${offer.Cost} Salary for {offer.DisplayName}.", true);
                        return;
                    }
                    RunManager.Instance.AddUpgrade(offer.Id);
                    if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                    _purchasedOfferIds.Add(offer.Id);
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.NormalMarket);
                    ShowFeedback($"Purchased {offer.DisplayName}!");
                }, 44f, 17);
                btn.interactable = !bought && cash >= offer.Cost;
            }
        }

        private void EnsureSoulOffersRolledForNight()
        {
            if (_rolledSoulOffersByTab != null) return;

            var owned = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.State.unlockedSoulItems : null;
            _rolledSoulOffersByTab = new List<ShopItemVariant>[4];
            for (int t = 0; t < 4; t++)
            {
                _rolledSoulOffersByTab[t] = ShopCatalog.RollSoulShopOffersForAnimatronic(
                    ShopTabAnimIds[t],
                    owned,
                    ShopCatalog.SoulShopOffersPerNight);
            }
            _purchasedOfferIds.Clear();
        }

        private void BuildSoulShopView()
        {
            EnsureSoulOffersRolledForNight();
            _selectedSoulShopTab = Mathf.Clamp(_selectedSoulShopTab, 0, 3);

            // 4 Animatronic Tabs (3 unowned items per tab from each animatronic's 6-item Soul pool)
            var tabRow = new GameObject("SoulAnimatronicTabRow", typeof(RectTransform));
            tabRow.transform.SetParent(_contentContainer, false);
            var tabHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 12f;
            tabHlg.childForceExpandWidth = true;
            tabRow.AddComponent<LayoutElement>().preferredHeight = 42f;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedSoulShopTab == tabIdx);
                TylerlandUIKit.CreateButton(
                    tabRow.transform,
                    $"{ShopTabAnimLabels[t]} ({_rolledSoulOffersByTab[t].Count})",
                    active ? TylerlandUIKit.AccentPurple : TylerlandUIKit.BtnNeutral,
                    () =>
                    {
                        _selectedSoulShopTab = tabIdx;
                        OpenSubView(HubSubView.SoulShop);
                    },
                    40f, 17);
            }

            var tabOffers = _rolledSoulOffersByTab[_selectedSoulShopTab];

            var row = new GameObject("SoulShopOffers", typeof(RectTransform));
            row.transform.SetParent(_contentContainer, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 22f;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            row.AddComponent<LayoutElement>().flexibleHeight = 1f;

            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;

            if (tabOffers.Count == 0)
            {
                TylerlandUIKit.CreateText(row.transform, $"All 6 {ShopTabAnimLabels[_selectedSoulShopTab]} Soul Shop upgrades have been permanently unlocked!", 22, TylerlandUIKit.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
                return;
            }

            for (int i = 0; i < tabOffers.Count; i++)
            {
                var offer = tabOffers[i];
                bool bought = _purchasedOfferIds.Contains(offer.Id);

                var card = TylerlandUIKit.CreatePanel(row.transform, "SoulOffer_" + offer.Id, TylerlandUIKit.CardBg, false);
                TylerlandUIKit.AddBorder(card.gameObject, bought ? TylerlandUIKit.AccentEmerald : TylerlandUIKit.AccentPurple, 2f);
                var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(20, 20, 18, 18);
                vlg.spacing = 10f;
                vlg.childForceExpandWidth = true;

                TylerlandUIKit.CreateText(card, $"{offer.AnimatronicLabel.ToUpper()} • PERMANENT", 14, TylerlandUIKit.AccentPurple, TextAnchor.MiddleLeft, FontStyle.Bold);
                TylerlandUIKit.CreateText(card, offer.DisplayName, 24, TylerlandUIKit.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);

                var desc = TylerlandUIKit.CreateText(card, offer.Description, 17, TylerlandUIKit.TextMuted, TextAnchor.UpperLeft);
                desc.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

                string btnLabel = bought ? "✓ PERMANENTLY OWNED" : $"BUY (✦ {offer.Cost} SOUL COINS)";
                var btn = TylerlandUIKit.CreateButton(card, btnLabel, bought ? TylerlandUIKit.AccentEmerald : TylerlandUIKit.AccentPurple, () =>
                {
                    if (bought || !MetaProgressionManager.HasInstance) return;
                    if (!MetaProgressionManager.Instance.SpendSoulCoins(offer.Cost))
                    {
                        ShowFeedback($"Need ✦ {offer.Cost} Soul Coins for {offer.DisplayName}.", true);
                        return;
                    }
                    MetaProgressionManager.Instance.UnlockSoulItem(offer.Id);
                    if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                    _purchasedOfferIds.Add(offer.Id);
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.SoulShop);
                    ShowFeedback($"Permanently unlocked {offer.DisplayName}!");
                }, 48f, 18);
                btn.interactable = !bought && souls >= offer.Cost;
            }
        }
        #endregion

        #region Custom Hand-Drawn Art Views (Night End Clipboard, Mara's Shop, Soul Shop)
        private static Image CreateArtImage(Transform parent, string name, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax, bool preserveAspect = false, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = raycastTarget;
            return img;
        }

        private static Text CreateShadowedText(Transform parent, string content, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var txt = TylerlandUIKit.CreateText(parent, content, fontSize, color, align, style);
            var shadow = txt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.04f, 0.02f, 0.06f, 0.92f);
            shadow.effectDistance = new Vector2(1.8f, -1.8f);
            return txt;
        }

        private static void ConfigureGridSlot(RectTransform rt, int slotIndex, int cols = 4, int rows = 2, float gapX = 0.012f, float gapY = 0.036f)
        {
            int col = slotIndex % cols;
            int row = slotIndex / cols;
            float cellW = (1f - gapX * (cols - 1)) / cols;
            float cellH = (1f - gapY * (rows - 1)) / rows;
            float x0 = col * (cellW + gapX);
            float x1 = x0 + cellW;
            float y1 = 1f - row * (cellH + gapY);
            float y0 = y1 - cellH;

            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Button CreateSpriteCardButton(Transform parent, string name, Sprite defaultSprite, Sprite hoverSprite, UnityEngine.Events.UnityAction onClick, bool interactable = true, bool preserveAspect = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = defaultSprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = preserveAspect;
            img.color = interactable ? Color.white : new Color(0.74f, 0.74f, 0.78f, 1f);
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            // Configure opaque colors & transition BEFORE setting interactable so Unity never applies a 50% alpha disabled tint
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.92f, 0.90f, 0.96f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.74f, 0.74f, 0.78f, 1f);
            btn.colors = cb;

            if (hoverSprite != null && hoverSprite != defaultSprite)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = hoverSprite,
                    pressedSprite = hoverSprite,
                    selectedSprite = hoverSprite,
                    disabledSprite = defaultSprite
                };
            }
            else
            {
                btn.transition = Selectable.Transition.ColorTint;
            }

            btn.interactable = interactable;

            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        private void BuildCustomRouteChoiceView(int completedNight)
        {
            // 1. Corkboard / Clipboard full-screen backdrop
            CreateArtImage(_customArtLayer, "ClipboardBG", _artConfig.nightEndClipboard, Vector2.zero, Vector2.one, false, false);

            // 2. Top Corkboard Header Strip (above pinned papers)
            var topStrip = new GameObject("TopCorkboardStrip", typeof(RectTransform));
            topStrip.transform.SetParent(_customArtLayer, false);
            var topRt = topStrip.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.042f, 0.768f);
            topRt.anchorMax = new Vector2(0.946f, 0.928f);
            topRt.offsetMin = Vector2.zero;
            topRt.offsetMax = Vector2.zero;
            var topHlg = topStrip.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 18f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = true;

            var titleBox = new GameObject("TitleCol", typeof(RectTransform));
            titleBox.transform.SetParent(topStrip.transform, false);
            var titleVlg = titleBox.AddComponent<VerticalLayoutGroup>();
            titleVlg.spacing = 2f;
            titleVlg.childAlignment = TextAnchor.MiddleLeft;
            titleBox.AddComponent<LayoutElement>().flexibleWidth = 1f;

            CreateShadowedText(titleBox.transform, $"★ 6:00 AM — NIGHT {completedNight} COMPLETE", 38, new Color(1f, 0.92f, 0.62f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(titleBox.transform, $"Exclusive Intermission — Choose ONE route before Night {completedNight + 1}.", 18, new Color(0.92f, 0.88f, 0.82f), TextAnchor.MiddleLeft, FontStyle.Italic);

            var rightCol = new GameObject("TopRightControls", typeof(RectTransform));
            rightCol.transform.SetParent(topStrip.transform, false);
            var rightVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rightVlg.spacing = 8f;
            rightVlg.childAlignment = TextAnchor.MiddleRight;
            var rightLe = rightCol.AddComponent<LayoutElement>();
            rightLe.preferredWidth = 540f;

            _customCurrencyText = CreateShadowedText(rightCol.transform, "", 22, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);

            var topBtns = new GameObject("TopButtons", typeof(RectTransform));
            topBtns.transform.SetParent(rightCol.transform, false);
            var topBtnHlg = topBtns.AddComponent<HorizontalLayoutGroup>();
            topBtnHlg.spacing = 12f;
            topBtnHlg.childAlignment = TextAnchor.MiddleRight;
            topBtnHlg.childForceExpandWidth = true;
            topBtns.AddComponent<LayoutElement>().preferredHeight = 56f;

            CreateNightSummaryPlaqueButton(topBtns.transform, "CodexBtn", "📖 CODEX", _artConfig.nightEndButtonBrown, null, () => OpenSubView(HubSubView.Codex), 54f, 18);
            CreateNightSummaryPlaqueButton(topBtns.transform, "SkipNightBtn", $"⏭ SKIP → NIGHT {completedNight + 1}", _artConfig.nightEndButtonGreen, null, OnPrimaryFooterClicked, 54f, 18);

            // 3. Top-Left Pinned Paycheck Paper (Nightendpaper1)
            var payImg = CreateArtImage(_customArtLayer, "PaycheckPaper", _artConfig.nightEndPaycheckPaper, new Vector2(0.040f, 0.510f), new Vector2(0.484f, 0.742f), false, false);
            var payVlg = payImg.gameObject.AddComponent<VerticalLayoutGroup>();
            payVlg.padding = new RectOffset(34, 130, 34, 20);
            payVlg.spacing = 6f;
            payVlg.childForceExpandWidth = true;
            payVlg.childForceExpandHeight = false;

            var sb = ResolveSalaryForNight(completedNight);
            string dedTag = (sb.repairDeductions > 0 && !string.IsNullOrEmpty(sb.damagedSummary))
                ? $" ({sb.damagedSummary})"
                : "";
            CreateShadowedText(payImg.transform, $"NIGHT {completedNight} PAYCHECK", 23, new Color(1f, 0.93f, 0.62f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(payImg.transform,
                $"Base Salary: <color=#86efac><b>+${sb.baseSalary}</b></color>   |   Clean Bonus: <color=#86efac><b>+${sb.cleanNightBonus}</b></color>\n" +
                $"Repair Deductions{dedTag}: <color=#fca5a5><b>-${sb.repairDeductions}</b></color>\n" +
                $"<b>NET EARNED: <color=#7dd3fc>+${sb.totalSalary}</color></b>",
                18, new Color(0.98f, 0.96f, 0.92f), TextAnchor.UpperLeft);

            // 4. Top-Right Pinned Red Threat Forecast Paper (nightendpaper2)
            var threatImg = CreateArtImage(_customArtLayer, "ForecastPaper", _artConfig.nightEndForecastPaper, new Vector2(0.502f, 0.510f), new Vector2(0.948f, 0.742f), false, false);
            var threatVlg = threatImg.gameObject.AddComponent<VerticalLayoutGroup>();
            threatVlg.padding = new RectOffset(34, 30, 34, 18);
            threatVlg.spacing = 5f;
            threatVlg.childForceExpandWidth = true;
            threatVlg.childForceExpandHeight = false;

            CreateShadowedText(threatImg.transform, $"NIGHT {completedNight + 1} FORM FORECAST", 23, new Color(1f, 0.92f, 0.65f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(threatImg.transform, BuildNightmareForecastString(completedNight + 1), 16, new Color(1f, 0.96f, 0.93f), TextAnchor.UpperLeft);

            // 5. Bottom-Left Parchment Paper — Route A: Mara's Shop (Normal Market)
            Sprite routeDefaultSpr = _artConfig.nightEndButtonBrown != null ? _artConfig.nightEndButtonBrown : _artConfig.shopButtonLavender;
            Sprite routeHoverSpr = _artConfig.nightEndButtonGreen != null ? _artConfig.nightEndButtonGreen : _artConfig.shopButtonTan;

            BuildCustomClipboardRouteCard(
                new Vector2(0.008f, 0.025f),
                new Vector2(0.515f, 0.545f),
                "EXCLUSIVE ROUTE A — SALARY ($)",
                "MARA'S SHOP (NORMAL MARKET)",
                $"Browse 20 random temporary upgrades per night across 4 animatronic tabs (5 each for Sandy, Orville, Erle, Tyler from the 80-item RNG cycle).\n\n<b>Leaving Mara's Shop starts Night {completedNight + 1} directly.</b>",
                "ENTER MARA'S SHOP",
                routeDefaultSpr,
                routeHoverSpr,
                () => OpenSubView(HubSubView.NormalMarket));

            // 6. Bottom-Right Parchment Paper — Route B: Character Minigame + Soul Shop
            string weaponName = GetWeaponForNightMinigame(completedNight);
            string charName = GetCharacterNameForNight(completedNight);
            bool alreadyUnlocked = MetaProgressionManager.HasInstance && MetaProgressionManager.Instance.HasUnlockedSoulItem(weaponName);
            string routeBDesc = alreadyUnlocked
                ? $"<b>{weaponName}</b> is permanently unlocked! Replay {charName}'s retro minigame or head into the <b>Soul Shop</b> (3 random permanent upgrades).\n\n<b>Leaving the Soul Shop starts Night {completedNight + 1} directly.</b>"
                : $"Complete <b>{charName}'s</b> retro narrative minigame (no failure state) to permanently unlock the <b>{weaponName}</b>, read the newspaper clipping, and visit the <b>Soul Shop</b>.\n\n<b>Leaving the Soul Shop starts Night {completedNight + 1} directly.</b>";

            BuildCustomClipboardRouteCard(
                new Vector2(0.485f, 0.025f),
                new Vector2(0.992f, 0.545f),
                alreadyUnlocked ? "EXCLUSIVE ROUTE B — SOUL SHOP (✦)" : $"EXCLUSIVE ROUTE B — UNLOCKS {weaponName.ToUpper()}",
                $"{charName.ToUpper()} MINIGAME + SOUL SHOP",
                routeBDesc,
                alreadyUnlocked ? "MINIGAME / SOUL SHOP" : $"PLAY {charName.ToUpper()} MINIGAME",
                routeDefaultSpr,
                routeHoverSpr,
                () => StartCharacterMinigame(completedNight));
        }

        private Button CreateNightSummaryPlaqueButton(
            Transform parent,
            string name,
            string label,
            Sprite defaultSprite,
            Sprite hoverSprite,
            UnityEngine.Events.UnityAction onClick,
            float height,
            int fontSize)
        {
            if (defaultSprite == null)
            {
                return TylerlandUIKit.CreateButton(parent, label, new Color(0.24f, 0.20f, 0.17f, 0.95f), onClick, height, fontSize);
            }

            var btn = CreateSpriteCardButton(parent, name, defaultSprite, hoverSprite, onClick, true, preserveAspect: false);
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.20f, 1.16f, 1f);
            colors.pressedColor = new Color(0.80f, 0.78f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var txt = CreateShadowedText(btn.transform, label, fontSize, new Color(0.98f, 0.96f, 0.91f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            var trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(14f, 8f);
            trt.offsetMax = new Vector2(-14f, -6f);
            return btn;
        }

        private void BuildCustomClipboardRouteCard(
            Vector2 anchorMin,
            Vector2 anchorMax,
            string badge,
            string title,
            string description,
            string buttonText,
            Sprite btnDefaultSprite,
            Sprite btnHoverSprite,
            UnityEngine.Events.UnityAction onClick)
        {
            var paper = CreateArtImage(_customArtLayer, "RoutePaper_" + title, _artConfig.nightEndRoutePaper, anchorMin, anchorMax, false, false);

            // Safe area strictly inside the solid parchment bounds (compensating for baked shadow margin)
            var safe = new GameObject("SafeContent", typeof(RectTransform));
            safe.transform.SetParent(paper.transform, false);
            var safeRt = safe.GetComponent<RectTransform>();
            safeRt.anchorMin = new Vector2(0.125f, 0.205f);
            safeRt.anchorMax = new Vector2(0.840f, 0.805f);
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;

            var vlg = safe.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 8, 6);
            vlg.spacing = 6f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var b = CreateShadowedText(safe.transform, badge, 15, new Color(1f, 0.90f, 0.52f), TextAnchor.MiddleCenter, FontStyle.Bold);
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            var t = CreateShadowedText(safe.transform, title, 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            var d = CreateShadowedText(safe.transform, description, 15, new Color(0.98f, 0.96f, 0.90f), TextAnchor.UpperCenter);
            d.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Centered wrapper sized cleanly for buttons2.png's wide 470x134 (3.5:1) plaque aspect ratio
            var btnRow = new GameObject("RouteBtnCenterRow", typeof(RectTransform));
            btnRow.transform.SetParent(safe.transform, false);
            var btnHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            btnHlg.childAlignment = TextAnchor.MiddleCenter;
            btnHlg.childForceExpandWidth = false;
            btnHlg.childForceExpandHeight = false;
            btnRow.AddComponent<LayoutElement>().preferredHeight = 84f;

            var btn = CreateSpriteCardButton(btnRow.transform, "RouteActionBtn", btnDefaultSprite, btnHoverSprite, onClick, true, preserveAspect: true);
            var btnLe = btn.gameObject.AddComponent<LayoutElement>();
            btnLe.preferredWidth = 294f;
            btnLe.preferredHeight = 84f;
            var btnTxt = CreateShadowedText(btn.transform, buttonText, 19, new Color(0.98f, 0.96f, 0.91f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            var btnTxtRt = btnTxt.rectTransform;
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.offsetMin = new Vector2(18f, 10f);
            btnTxtRt.offsetMax = new Vector2(-18f, -8f);
        }

        private static readonly Rect SoulButtonCropUv = new Rect(90f / 640f, 98f / 384f, 460f / 640f, 205f / 384f);
        private static readonly Rect SoulDownButtonCropUv = new Rect(103f / 1536f, 54f / 184f, 1330f / 1536f, 58f / 184f);
        private static readonly Rect MaraDownButtonCropUv = new Rect(8f / 1408f, 125f / 312f, 1392f / 1408f, 54f / 312f);

        private static Button CreateCroppedRawCardButton(
            Transform parent,
            string name,
            Texture texture,
            Rect uvRect,
            UnityEngine.Events.UnityAction onClick,
            bool interactable = true,
            Color? normalTint = null,
            Color? hoverTint = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(Button));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = texture;
            raw.uvRect = uvRect;
            raw.color = Color.white;
            raw.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = raw;
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors;
            cb.normalColor = normalTint ?? Color.white;
            cb.highlightedColor = hoverTint ?? new Color(1.18f, 1.18f, 1.24f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.90f, 1f);
            cb.selectedColor = hoverTint ?? Color.white;
            cb.disabledColor = new Color(0.70f, 0.70f, 0.74f, 1f);
            btn.colors = cb;
            btn.interactable = interactable;

            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        private static GameObject BuildBareIconTabButton(
            Transform parent,
            string label,
            Sprite iconSprite,
            bool active,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("BareCharIcon_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.sprite = iconSprite;
            img.preserveAspect = true;
            img.raycastTarget = true;
            img.color = Color.white;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors;
            cb.normalColor = active ? Color.white : new Color(0.72f, 0.72f, 0.76f, 0.92f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.88f, 0.88f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;

            go.transform.localScale = active ? new Vector3(1.12f, 1.12f, 1f) : new Vector3(0.94f, 0.94f, 1f);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return go;
        }

        private void BuildCustomNormalMarketView(int completedNight)
        {
            EnsureNormalOffersRolledForNight();
            _selectedNormalShopTab = Mathf.Clamp(_selectedNormalShopTab, 0, 3);
            var activeTabOffers = _rolledNormalOffersByTab[_selectedNormalShopTab];

            // Layer 1: Dark wavy purple wall backdrop (shop.background.ver2)
            CreateArtImage(_customArtLayer, "MaraWallBG", _artConfig.normalShopBackground, Vector2.zero, Vector2.one, false, false);

            // Layer 2: Ceiling hanging-stars decor strip (shop.decor: 1920x256 -> top 23.7% of screen)
            if (_artConfig.normalShopDecor != null)
            {
                CreateArtImage(_customArtLayer, "MaraCeilingDecor", _artConfig.normalShopDecor, new Vector2(0f, 0.763f), new Vector2(1f, 1.0f), false, false);
            }

            // Layer 3: Hanging yellow tilted "MARA'S SHOP" sign (shop.shopsign.ver2)
            if (_artConfig.normalShopSign != null)
            {
                var sign = CreateArtImage(_customArtLayer, "MaraSign", _artConfig.normalShopSign, new Vector2(0.015f, 0.700f), new Vector2(0.405f, 1.005f), true, false);
                _maraSignRect = sign.rectTransform;
                _maraSignRect.pivot = new Vector2(0.5f, 1.0f);
            }

            // Layer 4: Purple counter & recessed dark tray foreground (shop.foreground.ver2: 1920x632 -> bottom 58.52% of screen; counter top sits at y=0.537)
            CreateArtImage(_customArtLayer, "MaraCounterFG", _artConfig.normalShopForeground, Vector2.zero, new Vector2(1f, 0.5852f), false, false);

            // Layer 5: Mara the Jester shopkeeper (shop.shopkeeper.ver2: bottom resting arm planted flush at y=0.538 on the counter)
            if (_artConfig.normalShopKeeper != null)
            {
                var keeper = CreateArtImage(_customArtLayer, "MaraShopkeeper", _artConfig.normalShopKeeper, new Vector2(0.515f, 0.484f), new Vector2(0.881f, 0.960f), false, false);
                _maraKeeperRect = keeper.rectTransform;
                _maraKeeperRect.pivot = new Vector2(0.5f, 0.0f);
                _maraBaseAnchorY = _maraKeeperRect.anchoredPosition.y;
            }

            // Layer 6: Interactive "Tips" jar resting flush on the purple counter (shop.jar.ver2)
            if (_artConfig.normalShopTipsJar != null)
            {
                var jarImg = CreateArtImage(_customArtLayer, "MaraTipsJar", _artConfig.normalShopTipsJar, new Vector2(0.860f, 0.478f), new Vector2(0.950f, 0.695f), false, true);
                _tipsJarRect = jarImg.rectTransform;
                var jarBtn = jarImg.gameObject.AddComponent<Button>();
                jarBtn.targetGraphic = jarImg;
                jarBtn.onClick.AddListener(OnMaraTipsJarClicked);
            }

            // Layer 7: 4 Bare Hand-Drawn Character Icons directly under "MARA'S SHOP" sign (matching mockup — NO boxes!)
            var iconRow = new GameObject("MaraBareCharacterIcons", typeof(RectTransform));
            iconRow.transform.SetParent(_customArtLayer, false);
            var iconRt = iconRow.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.036f, 0.554f);
            iconRt.anchorMax = new Vector2(0.398f, 0.696f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            var iconHlg = iconRow.AddComponent<HorizontalLayoutGroup>();
            iconHlg.spacing = 12f;
            iconHlg.childAlignment = TextAnchor.MiddleCenter;
            iconHlg.childForceExpandWidth = true;
            iconHlg.childForceExpandHeight = true;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedNormalShopTab == tabIdx);
                BuildBareIconTabButton(
                    iconRow.transform,
                    ShopTabAnimLabels[t],
                    _artConfig.GetNormalCharacterIcon(t),
                    active,
                    () =>
                    {
                        if (_selectedNormalShopTab == tabIdx) return;
                        _selectedNormalShopTab = tabIdx;
                        AudioSettingsManager.PlayTestTone(false);
                        OpenSubView(HubSubView.NormalMarket);
                    });
            }

            // Compact Cash & Mara Feedback readout floating cleanly between the 4 character icons and Mara
            var cashCol = new GameObject("MaraCashReadout", typeof(RectTransform));
            cashCol.transform.SetParent(_customArtLayer, false);
            var cashRt = cashCol.GetComponent<RectTransform>();
            cashRt.anchorMin = new Vector2(0.405f, 0.548f);
            cashRt.anchorMax = new Vector2(0.558f, 0.700f);
            cashRt.offsetMin = Vector2.zero;
            cashRt.offsetMax = Vector2.zero;
            var cashVlg = cashCol.AddComponent<VerticalLayoutGroup>();
            cashVlg.spacing = 2f;
            cashVlg.childAlignment = TextAnchor.LowerLeft;
            cashVlg.childForceExpandWidth = true;
            cashVlg.childForceExpandHeight = false;

            _customCurrencyText = CreateShadowedText(cashCol.transform, "", 32, new Color(1f, 0.94f, 0.55f), TextAnchor.MiddleLeft, FontStyle.Bold);
            _customCurrencyText.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            _customFeedbackText = CreateShadowedText(cashCol.transform, "", 13, new Color(0.98f, 0.92f, 0.74f), TextAnchor.UpperLeft, FontStyle.Italic);
            _customFeedbackText.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            // Layer 8: Recessed Dark Item Tray — 4 columns x 2 rows matching Mara's mockup exact proportions!
            var tray = new GameObject("MaraTrayGrid", typeof(RectTransform));
            tray.transform.SetParent(_customArtLayer, false);
            var trayRt = tray.GetComponent<RectTransform>();
            trayRt.anchorMin = new Vector2(0.068f, 0.095f);
            trayRt.anchorMax = new Vector2(0.932f, 0.490f);
            trayRt.offsetMin = Vector2.zero;
            trayRt.offsetMax = Vector2.zero;

            int cash = RunManager.HasInstance ? RunManager.Instance.Money : 0;

            for (int i = 0; i < activeTabOffers.Count && i < ShopCatalog.NormalMarketOffersPerNight; i++)
            {
                var offer = activeTabOffers[i];
                bool bought = _purchasedOfferIds.Contains(offer.Id);
                bool canAfford = !bought && cash >= offer.Cost;

                // shop.buttons.ver2: Lavender Mara-mask (_1) default, Gold/Tan Lion (_0) on hover/select
                var cardBtn = CreateSpriteCardButton(tray.transform, "MaraOffer_" + offer.Id, _artConfig.shopButtonLavender, _artConfig.shopButtonTan, () =>
                {
                    if (bought || !RunManager.HasInstance) return;
                    if (!RunManager.Instance.SpendMoney(offer.Cost))
                    {
                        ShowFeedback($"Need ${offer.Cost} for {offer.DisplayName}!", true);
                        return;
                    }
                    RunManager.Instance.AddUpgrade(offer.Id);
                    if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                    _purchasedOfferIds.Add(offer.Id);
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.NormalMarket);
                    ShowFeedback($"Purchased {offer.DisplayName}!");
                }, canAfford);

                ConfigureGridSlot(cardBtn.GetComponent<RectTransform>(), i, cols: 4, rows: 2, gapX: 0.012f, gapY: 0.040f);
                PopulateShopCardVisual(
                    cardBtn.transform,
                    $"{offer.AnimatronicLabel.ToUpper()} • {offer.Id.Replace("_", "-")}",
                    bought ? "<color=#86efac>✓ OWNED</color>" : (canAfford ? $"<color=#fef08a>${offer.Cost}</color>" : $"<color=#fca5a5>${offer.Cost}</color>"),
                    offer.DisplayName,
                    offer.Description);
            }

            // Layer 9: Full-Width UV-Cropped Bottom Bar tucked cleanly in the lower purple counter margin (matching mockup!)
            if (_artConfig.normalShopDownButton != null && _artConfig.normalShopDownButton.texture != null)
            {
                var downBtn = CreateCroppedRawCardButton(
                    _customArtLayer,
                    "LeaveMaraShopDownBtn",
                    _artConfig.normalShopDownButton.texture,
                    MaraDownButtonCropUv,
                    OnPrimaryFooterClicked,
                    true,
                    normalTint: Color.white,
                    hoverTint: new Color(1.12f, 1.06f, 0.90f, 1f));
                var downRt = downBtn.GetComponent<RectTransform>();
                downRt.anchorMin = new Vector2(0.135f, 0.016f);
                downRt.anchorMax = new Vector2(0.865f, 0.068f);
                downRt.offsetMin = Vector2.zero;
                downRt.offsetMax = Vector2.zero;

                var downTxt = CreateShadowedText(downBtn.transform, $"▶ LEAVE MARA'S SHOP — START NIGHT {completedNight + 1}", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                downTxt.rectTransform.anchorMin = Vector2.zero;
                downTxt.rectTransform.anchorMax = Vector2.one;
                downTxt.rectTransform.offsetMin = Vector2.zero;
                downTxt.rectTransform.offsetMax = Vector2.zero;
            }
        }

        private void OnMaraTipsJarClicked()
        {
            _tipsJarBounceTimer = 1f;
            if (RunManager.HasInstance && RunManager.Instance.SpendMoney(1))
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetMaraTipClip(paidCoin: true), 1.0f, ignoreListenerPause: true);
                string quote = MaraTipQuotes[_tipsGivenCount % MaraTipQuotes.Length];
                _tipsGivenCount++;
                ShowFeedback($"Tipped Mara $1! {quote}");
            }
            else
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetMaraTipClip(paidCoin: false), 0.9f, ignoreListenerPause: true);
                ShowFeedback("\"No coins to spare? That's fine — just survive till 6 AM!\"");
            }
        }

        private void BuildCustomSoulShopView(int completedNight)
        {
            EnsureSoulOffersRolledForNight();
            _selectedSoulShopTab = Mathf.Clamp(_selectedSoulShopTab, 0, 3);
            var activeTabOffers = _rolledSoulOffersByTab[_selectedSoulShopTab];

            // Layer 1: Full-brightness stark monochrome TV static backdrop (soulshop.background — matches mockup!)
            CreateArtImage(_customArtLayer, "SoulShopBG", _artConfig.soulShopBackground, Vector2.zero, Vector2.one, false, false);

            // Layer 2: Starry sky & pine-tree frame with transparent inner cutout (x=0.104..0.896, y=0.041..0.598)
            CreateArtImage(_customArtLayer, "SoulShopFG", _artConfig.soulShopForeground, Vector2.zero, Vector2.one, false, false);

            // Layer 3: Stitched-lion Soul Shopkeeper holding the Moon & Sun resting flush atop the cutout border
            if (_artConfig.soulShopKeeper != null)
            {
                var keeper = CreateArtImage(_customArtLayer, "SoulShopkeeper", _artConfig.soulShopKeeper, new Vector2(0.015f, 0.514f), new Vector2(0.985f, 0.990f), false, false);
                _soulKeeperRect = keeper.rectTransform;
                _soulKeeperRect.pivot = new Vector2(0.5f, 0.0f);
            }

            // Layer 4A: Top-Left inside cutout — 4 Bare Monochrome Character Icons (matching mockup — NO boxes!)
            var iconRow = new GameObject("SoulBareCharacterIcons", typeof(RectTransform));
            iconRow.transform.SetParent(_customArtLayer, false);
            var iconRt = iconRow.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.112f, 0.506f);
            iconRt.anchorMax = new Vector2(0.306f, 0.588f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            var iconHlg = iconRow.AddComponent<HorizontalLayoutGroup>();
            iconHlg.spacing = 6f;
            iconHlg.childAlignment = TextAnchor.MiddleLeft;
            iconHlg.childForceExpandWidth = true;
            iconHlg.childForceExpandHeight = true;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedSoulShopTab == tabIdx);
                BuildBareIconTabButton(
                    iconRow.transform,
                    ShopTabAnimLabels[t],
                    _artConfig.GetSoulCharacterIcon(t),
                    active,
                    () =>
                    {
                        if (_selectedSoulShopTab == tabIdx) return;
                        _selectedSoulShopTab = tabIdx;
                        AudioSettingsManager.PlayTestTone(false);
                        OpenSubView(HubSubView.SoulShop);
                    });
            }

            // Layer 4B: Top-Center inside cutout — Bold stark black "CHOOSE YOUR POWER" title directly on the static
            var titleCol = new GameObject("SoulTitleCol", typeof(RectTransform));
            titleCol.transform.SetParent(_customArtLayer, false);
            var titleRt = titleCol.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.315f, 0.504f);
            titleRt.anchorMax = new Vector2(0.695f, 0.590f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;

            var powerTxt = TylerlandUIKit.CreateText(titleCol.transform, "CHOOSE YOUR POWER", 34, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold);
            var powerOutline = powerTxt.gameObject.AddComponent<Outline>();
            powerOutline.effectColor = new Color(1f, 1f, 1f, 0.55f);
            powerOutline.effectDistance = new Vector2(1.4f, -1.4f);
            powerTxt.rectTransform.anchorMin = new Vector2(0f, 0.30f);
            powerTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            powerTxt.rectTransform.offsetMin = Vector2.zero;
            powerTxt.rectTransform.offsetMax = Vector2.zero;

            _customFeedbackText = TylerlandUIKit.CreateText(titleCol.transform, "", 15, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold);
            var fbOutline = _customFeedbackText.gameObject.AddComponent<Outline>();
            fbOutline.effectColor = new Color(1f, 1f, 1f, 0.80f);
            fbOutline.effectDistance = new Vector2(1.2f, -1.2f);
            _customFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _customFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            _customFeedbackText.rectTransform.offsetMin = Vector2.zero;
            _customFeedbackText.rectTransform.offsetMax = Vector2.zero;

            // Layer 4C: Top-Right inside cutout — Stark black Soul Coin count + Black Soul Icon directly on the static
            var walletRow = new GameObject("SoulWalletTopRight", typeof(RectTransform));
            walletRow.transform.SetParent(_customArtLayer, false);
            var walletRt = walletRow.GetComponent<RectTransform>();
            walletRt.anchorMin = new Vector2(0.760f, 0.512f);
            walletRt.anchorMax = new Vector2(0.884f, 0.584f);
            walletRt.offsetMin = Vector2.zero;
            walletRt.offsetMax = Vector2.zero;
            var walletHlg = walletRow.AddComponent<HorizontalLayoutGroup>();
            walletHlg.spacing = 6f;
            walletHlg.childAlignment = TextAnchor.MiddleRight;
            walletHlg.childForceExpandWidth = false;
            walletHlg.childForceExpandHeight = false;

            _customCurrencyText = TylerlandUIKit.CreateText(walletRow.transform, "", 36, Color.black, TextAnchor.MiddleRight, FontStyle.Bold);
            var curOutline = _customCurrencyText.gameObject.AddComponent<Outline>();
            curOutline.effectColor = new Color(1f, 1f, 1f, 0.65f);
            curOutline.effectDistance = new Vector2(1.4f, -1.4f);

            if (_artConfig.soulShopSoulIconsSheet != null && _artConfig.soulShopSoulIconsSheet.texture != null)
            {
                CreateSoulCoinIconRawImage(walletRow.transform, _artConfig.soulShopSoulIconsSheet.texture, lightVariant: false, size: 38f);
            }

            // Layer 5: STRICTLY 3 FIXED EQUAL-WIDTH SLOTS (cols: 3, rows: 1) inside the cutout window!
            // Cards NEVER stretch horizontally even if only 1 or 2 items remain unowned in this tab.
            var grid = new GameObject("SoulShopThreeSlots", typeof(RectTransform));
            grid.transform.SetParent(_customArtLayer, false);
            var gridRt = grid.GetComponent<RectTransform>();
            gridRt.anchorMin = new Vector2(0.122f, 0.165f);
            gridRt.anchorMax = new Vector2(0.878f, 0.470f);
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;

            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;
            Texture soulCardTex = _artConfig.soulShopButton != null ? _artConfig.soulShopButton.texture : null;
            Texture soulIconsTex = _artConfig.soulShopSoulIconsSheet != null ? _artConfig.soulShopSoulIconsSheet.texture : null;

            for (int slotIdx = 0; slotIdx < 3; slotIdx++)
            {
                bool hasOffer = slotIdx < activeTabOffers.Count;
                if (hasOffer)
                {
                    var offer = activeTabOffers[slotIdx];
                    bool bought = _purchasedOfferIds.Contains(offer.Id);
                    bool canAfford = !bought && souls >= offer.Cost;

                    var cardBtn = CreateCroppedRawCardButton(
                        grid.transform,
                        "SoulOffer_" + offer.Id,
                        soulCardTex,
                        SoulButtonCropUv,
                        () =>
                        {
                            if (bought || !MetaProgressionManager.HasInstance) return;
                            if (!MetaProgressionManager.Instance.SpendSoulCoins(offer.Cost))
                            {
                                ShowFeedback($"Need {offer.Cost} Soul Coins!", true);
                                return;
                            }
                            MetaProgressionManager.Instance.UnlockSoulItem(offer.Id);
                            if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                            _purchasedOfferIds.Add(offer.Id);
                            AudioSettingsManager.PlayTestTone(false);
                            OpenSubView(HubSubView.SoulShop);
                            ShowFeedback($"Unlocked {offer.DisplayName}!");
                        },
                        canAfford,
                        normalTint: Color.white,
                        hoverTint: new Color(1.22f, 1.22f, 1.28f, 1f));

                    ConfigureGridSlot(cardBtn.GetComponent<RectTransform>(), slotIdx, cols: 3, rows: 1, gapX: 0.024f, gapY: 0f);
                    PopulateSoulShopCardVisual(
                        cardBtn.transform,
                        offer.DisplayName,
                        offer.Description,
                        bought ? "<color=#86efac>✓ OWNED</color>" : (canAfford ? $"<color=#e2e8f0>{offer.Cost}</color>" : $"<color=#fca5a5>{offer.Cost}</color>"),
                        !bought ? soulIconsTex : null);
                }
                else
                {
                    // Empty / already-owned slot keeps the exact 3-slot symmetry matching the stitched-skull card style
                    var emptyBtn = CreateCroppedRawCardButton(
                        grid.transform,
                        "SoulEmptySlot_" + slotIdx,
                        soulCardTex,
                        SoulButtonCropUv,
                        null,
                        interactable: false,
                        normalTint: new Color(0.75f, 0.75f, 0.78f, 1f));
                    ConfigureGridSlot(emptyBtn.GetComponent<RectTransform>(), slotIdx, cols: 3, rows: 1, gapX: 0.024f, gapY: 0f);
                    PopulateSoulShopCardVisual(
                        emptyBtn.transform,
                        "EMPTY SLOT",
                        slotIdx == 0 && activeTabOffers.Count == 0
                            ? $"All {ShopTabAnimLabels[_selectedSoulShopTab]} permanent relics have been claimed."
                            : "No additional relic offered in this slot tonight.",
                        "",
                        null);
                }
            }

            // Layer 6: Full-Width UV-Cropped Black & Silver Bottom Exit Bar (soulshop.downbutton.png)
            Texture soulDownTex = _artConfig.soulShopDownButton != null ? _artConfig.soulShopDownButton.texture : soulCardTex;
            Rect soulDownUv = _artConfig.soulShopDownButton != null ? SoulDownButtonCropUv : SoulButtonCropUv;
            var leaveBtn = CreateCroppedRawCardButton(
                _customArtLayer,
                "LeaveSoulShopDownBtn",
                soulDownTex,
                soulDownUv,
                OnPrimaryFooterClicked,
                true,
                normalTint: Color.white,
                hoverTint: new Color(1.24f, 1.24f, 1.30f, 1f));
            var leaveRt = leaveBtn.GetComponent<RectTransform>();
            leaveRt.anchorMin = new Vector2(0.148f, 0.056f);
            leaveRt.anchorMax = new Vector2(0.852f, 0.118f);
            leaveRt.offsetMin = Vector2.zero;
            leaveRt.offsetMax = Vector2.zero;

            var leaveTxt = CreateShadowedText(leaveBtn.transform, $"▶ LEAVE SOUL SHOP — START NIGHT {completedNight + 1}", 21, new Color(0.95f, 0.95f, 0.98f), TextAnchor.MiddleCenter, FontStyle.Bold);
            leaveTxt.rectTransform.anchorMin = Vector2.zero;
            leaveTxt.rectTransform.anchorMax = Vector2.one;
            leaveTxt.rectTransform.offsetMin = Vector2.zero;
            leaveTxt.rectTransform.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Renders either the silver (lightVariant=true) or black (lightVariant=false) soul icon from soulshop.soulicons.png
        /// using UV cropping (safe on non-readable Sprite textures in Standalone Builds).
        /// </summary>
        private static void CreateSoulCoinIconRawImage(Transform parent, Texture tex, bool lightVariant, float size)
        {
            var go = new GameObject("SoulCoinIcon", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            raw.uvRect = lightVariant
                ? new Rect(0.625f, 0.365f, 0.150f, 0.270f)
                : new Rect(0.225f, 0.365f, 0.150f, 0.270f);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
        }

        /// <summary>
        /// Populates a UV-cropped black stitched-skull Soul Shop card matching the WhatsApp reference mockup:
        /// Title + Description cleanly inside the silver border, with Price + Silver Soul Icon centered at the bottom.
        /// </summary>
        private static void PopulateSoulShopCardVisual(Transform cardRoot, string titleText, string descText, string priceText, Texture soulIconsTex)
        {
            var vlg = cardRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 22, 18);
            vlg.spacing = 8f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var title = CreateShadowedText(cardRoot, titleText, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            var desc = CreateShadowedText(cardRoot, descText, 17, new Color(0.84f, 0.84f, 0.88f), TextAnchor.UpperLeft);
            desc.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            if (!string.IsNullOrEmpty(priceText))
            {
                var bottomRow = new GameObject("CardPriceBottomRow", typeof(RectTransform));
                bottomRow.transform.SetParent(cardRoot, false);
                var hlg = bottomRow.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                bottomRow.AddComponent<LayoutElement>().preferredHeight = 34f;

                CreateShadowedText(bottomRow.transform, priceText, 24, new Color(0.88f, 0.88f, 0.92f), TextAnchor.MiddleRight, FontStyle.Bold);
                if (soulIconsTex != null)
                {
                    CreateSoulCoinIconRawImage(bottomRow.transform, soulIconsTex, lightVariant: true, size: 28f);
                }
            }
        }

        private static void PopulateShopCardVisual(Transform cardRoot, string tagText, string priceText, string titleText, string descText)
        {
            var vlg = cardRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(22, 22, 16, 16);
            vlg.spacing = 6f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Top Row: Variant Tag (left) + Cost / Status Badge (right)
            var topRow = new GameObject("CardTopRow", typeof(RectTransform));
            topRow.transform.SetParent(cardRoot, false);
            var hlg = topRow.AddComponent<HorizontalLayoutGroup>();
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            topRow.AddComponent<LayoutElement>().preferredHeight = 24f;

            CreateShadowedText(topRow.transform, tagText, 14, new Color(1f, 0.94f, 0.72f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(topRow.transform, priceText, 18, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);

            // Title
            var title = CreateShadowedText(cardRoot, titleText, 21, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            // Description
            var desc = CreateShadowedText(cardRoot, descText, 14, new Color(0.97f, 0.95f, 1f), TextAnchor.UpperLeft);
            desc.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        }
        #endregion

        #region 4 Retro Character Narrative Minigames (GDD pp.28-29) & Newspaper Clippings
        /// <summary>
        /// Debug/playtest entry point to immediately preview any of the 5 FNAF/VHS minigames
        /// (1=Sandy, 2=Orville, 3=Erle, 4=Tyler, 5=Vessel CREATE).
        /// </summary>
        public void DebugLaunchMinigame(int minigameIndex)
        {
            SetVisible(true);
            if (minigameIndex >= 5)
            {
                StartCreateSequence();
            }
            else
            {
                StartCharacterMinigame(Mathf.Clamp(minigameIndex, 1, 4));
            }
        }

        private void StartCharacterMinigame(int night)
        {
            _minigameNight = Mathf.Clamp(night, 1, 4);
            OpenSubView(HubSubView.CharacterMinigame);
        }

        private static string GetCharacterNameForNight(int night)
        {
            switch (night)
            {
                case 1: return "Sandy";
                case 2: return "Orville";
                case 3: return "Erle";
                default: return "Tyler";
            }
        }

        private static string GetWeaponForNightMinigame(int night)
        {
            switch (night)
            {
                case 1: return "Spiked Mace";
                case 2: return "Harpoon";
                case 3: return "Electric Gun";
                default: return "Shotgun";
            }
        }

        private void BuildCharacterMinigameView()
        {
            RetroMinigameType type = (RetroMinigameType)Mathf.Clamp(_minigameNight, 1, 4);

            RetroMinigamePlayer.Mount(
                _customArtLayer,
                type,
                allowSkip: false,
                onComplete: () => CompleteCharacterMinigame(_minigameNight),
                onSkipReplay: null);
        }

        private void CompleteCharacterMinigame(int night)
        {
            string weapon = GetWeaponForNightMinigame(night);
            if (SpecialWeaponSystem.HasInstance)
            {
                SpecialWeaponSystem.Instance.UnlockWeaponFromMinigame(weapon);
            }
            else if (MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockSoulItem(weapon);
            }

            // Unlock corresponding permanent Codex newspaper entry
            if (MetaProgressionManager.HasInstance)
            {
                string[] codexIds = { "CODEX_SANDY_NEWSPAPER", "CODEX_ORVILLE_NEWSPAPER", "CODEX_ERLE_NEWSPAPER", "CODEX_TYLER_NEWSPAPER" };
                MetaProgressionManager.Instance.UnlockLoreFlag(codexIds[Mathf.Clamp(night - 1, 0, 3)]);
                MetaProgressionManager.Instance.SaveToDisk();
            }

            OpenSubView(HubSubView.NewspaperClipping);
        }

        private readonly struct NewspaperIssueData
        {
            public readonly string PaperName;
            public readonly string DateLine;
            public readonly string IssueTag;
            public readonly string Headline;
            public readonly string Subheadline;
            public readonly string BodyText;
            public readonly string PullQuote;
            public readonly string PhotoCaption;
            public readonly int PhotoDioramaIndex; // 0=Erle, 1=Tyler, 2=Orville, 3=Sandy
            public readonly string ReverseHeader;
            public readonly string ReverseUnitTag;
            public readonly string ReverseBodyText;
            public readonly string ReverseEmphasisLine;

            public NewspaperIssueData(
                string paperName, string dateLine, string issueTag, string headline, string subheadline,
                string bodyText, string pullQuote, string photoCaption, int photoDioramaIndex,
                string reverseHeader, string reverseUnitTag, string reverseBodyText, string reverseEmphasisLine)
            {
                PaperName = paperName;
                DateLine = dateLine;
                IssueTag = issueTag;
                Headline = headline;
                Subheadline = subheadline;
                BodyText = bodyText;
                PullQuote = pullQuote;
                PhotoCaption = photoCaption;
                PhotoDioramaIndex = photoDioramaIndex;
                ReverseHeader = reverseHeader;
                ReverseUnitTag = reverseUnitTag;
                ReverseBodyText = reverseBodyText;
                ReverseEmphasisLine = reverseEmphasisLine;
            }
        }

        private static NewspaperIssueData GetNewspaperIssueData(int night)
        {
            switch (Mathf.Clamp(night, 1, 4))
            {
                case 1: // Sandy the Snake (exact official two-page clipping)
                    return new NewspaperIssueData(
                        paperName: "DALLAS COUNTY GAZETTE",
                        dateLine: "May 12, 1988",
                        issueTag: "VOL. XLII — NO. 133",
                        headline: "MAINTENANCE ACCIDENT AT REOPENED TYLERLAND",
                        subheadline: "Employee seriously injured by restaurant's maintenance mascot.",
                        bodyText:
                            "Only months after its reopening, Tylerland: Animal Kingdom has reported a serious incident involving Sandy the Snake, its popular maintenance animatronic.\n\n" +
                            "Witnesses claim that Sandy repeatedly identified an employee's arm as a damaged mechanical component before attempting to repair it.\n\n" +
                            "Grail Robotics has described the incident as an isolated programming malfunction and assured the public that the restaurant remains safe.\n\n" +
                            "“She wasn't attacking him. She thought she was fixing him,” an employee stated.\n\n" +
                            "The injured worker remains hospitalized.",
                        pullQuote: "“She wasn't attacking him.\nShe thought she was fixing him.”",
                        photoCaption: "UNIT S-01 (“SANDY”) — MAINTENANCE BAY",
                        photoDioramaIndex: 3,
                        reverseHeader: "REVERSE SIDE — CONFIDENTIAL",
                        reverseUnitTag: "GRAIL ROBOTICS — UNIT S-01",
                        reverseBodyText:
                            "Following severe structural damage, Sandy may leave deceptive copies of herself visible on surveillance cameras.\n\n" +
                            "Do not trust every image.\n\n" +
                            "The mask is no longer effective.\n\n" +
                            "Three separate bursts of bright light appear to interrupt her behavior.",
                        reverseEmphasisLine: "One flash is not enough.");

                case 2: // Orville the Orca (exact official two-page clipping)
                    return new NewspaperIssueData(
                        paperName: "DALLAS COUNTY GAZETTE",
                        dateLine: "August 3, 1988",
                        issueTag: "VOL. XLII — NO. 216",
                        headline: "MEDICAL MASCOT UNDER INVESTIGATION",
                        subheadline: "Parents demand answers following disturbing incident at Tylerland.",
                        bodyText:
                            "Several children were injured following a malfunction involving Orville the Orca, Tylerland's automated first-aid mascot.\n\n" +
                            "According to witnesses, the animatronic continued its medical procedures despite repeated attempts by employees to interrupt the treatment.\n\n" +
                            "Grail Robotics has temporarily suspended Orville's medical services pending an internal investigation.\n\n" +
                            "“He kept telling them everything would be all right. He never stopped smiling,” one witness reported.\n\n" +
                            "Management declined to comment further.",
                        pullQuote: "“He kept telling them everything would be all right.\nHe never stopped smiling.”",
                        photoCaption: "UNIT O-02 (“ORVILLE”) — MEDICAL BAY",
                        photoDioramaIndex: 2,
                        reverseHeader: "REVERSE SIDE — CONFIDENTIAL",
                        reverseUnitTag: "GRAIL ROBOTICS — UNIT O-02",
                        reverseBodyText:
                            "Orville's damaged medical sensors display unusual reactions to surveillance.\n\n" +
                            "Watching him for too long accelerates his movement. Leaving him unobserved for extended periods is equally dangerous.\n\n" +
                            "Direct flashlight exposure provokes an immediate hostile response.\n\n" +
                            "Concealing the face with a mask appears to interrupt patient recognition.",
                        reverseEmphasisLine: "Do not let the doctor identify you.");

                case 3: // Erle the Eagle (exact official two-page clipping)
                    return new NewspaperIssueData(
                        paperName: "DALLAS COUNTY GAZETTE",
                        dateLine: "February 17, 1989",
                        issueTag: "VOL. XLIII — NO. 48",
                        headline: "TYLERLAND SHERIFF LINKED TO FATAL INCIDENT",
                        subheadline: "Authorities investigate malfunction of automated security mascot.",
                        bodyText:
                            "A fatal incident involving Sheriff Erle, Tylerland's law enforcement-themed animatronic, has raised further concerns regarding the restaurant's safety.\n\n" +
                            "Investigators believe that the animatronic incorrectly identified an individual as a criminal during a routine patrol.\n\n" +
                            "The victim was later discovered near the patrol vehicle.\n\n" +
                            "Employees reported that Erle repeatedly announced that a criminal had been apprehended, even after the incident had ended.\n\n" +
                            "Grail Robotics has denied that the unit was programmed to use lethal force.\n\n" +
                            "Authorities have launched a formal investigation.",
                        pullQuote: "“Erle repeatedly announced that a criminal had been apprehended.”",
                        photoCaption: "UNIT E-03 (“SHERIFF ERLE”) — PATROL UNIT",
                        photoDioramaIndex: 0,
                        reverseHeader: "REVERSE SIDE — CONFIDENTIAL",
                        reverseUnitTag: "GRAIL ROBOTICS — UNIT E-03",
                        reverseBodyText:
                            "Following severe damage, Erle appears to alternate between two behavioral routines.\n\n" +
                            "GOOD COP — Allow facial identification using a flashlight.\n\n" +
                            "BAD COP — Conceal your identity using the mask.\n\n" +
                            "The active routine can be identified through his voice.\n\n" +
                            "Listen carefully before responding.",
                        reverseEmphasisLine: "Not every sheriff wants to see your face.");

                default: // Tyler the Lion (exact official two-page clipping)
                    return new NewspaperIssueData(
                        paperName: "DALLAS COUNTY GAZETTE",
                        dateLine: "June 21, 1990",
                        issueTag: "VOL. XLIV — NO. 172",
                        headline: "THE END OF AN ANIMAL KINGDOM",
                        subheadline: "Fatal stage incident forces Tylerland to close indefinitely.",
                        bodyText:
                            "Tylerland: Animal Kingdom has announced its indefinite closure following a fatal incident involving its flagship animatronic, Tyler the Lion.\n\n" +
                            "The incident occurred near the restaurant's main stage, bringing an end to the troubled reopening of what was once one of Dallas's most celebrated family restaurants.\n\n" +
                            "Tyler, originally designed by the late Percival Summers, had remained the company's most recognizable character since its opening in 1978.\n\n" +
                            "Following years of safety concerns and increasingly serious incidents, authorities have ordered the suspension of all restaurant operations.\n\n" +
                            "Grail Robotics co-founder Elliot Mercer declined to discuss the future of the establishment.\n\n" +
                            "For now, the kingdom has fallen silent.",
                        pullQuote: "“For now, the kingdom has fallen silent.”",
                        photoCaption: "UNIT T-04 (“TYLER THE LION”) — MAIN STAGE",
                        photoDioramaIndex: 1,
                        reverseHeader: "REVERSE SIDE — CONFIDENTIAL",
                        reverseUnitTag: "GRAIL ROBOTICS — UNIT T-04",
                        reverseBodyText:
                            "Tyler no longer follows his original performance routine. Instead, he issues verbal commands.\n\n" +
                            "“LOOK AT ME.” — Use the flashlight.\n" +
                            "“HIDE YOUR FACE.” — Equip the mask.\n" +
                            "“DON'T MOVE.” — Remain completely still.\n\n" +
                            "Tyler may issue two consecutive commands. Both must be followed in the correct order.\n" +
                            "Do not interrupt his performance.",
                        reverseEmphasisLine: "LONG LIVE THE KING.");
            }
        }

        private void FlipNewspaperToPage(int night, int targetPage)
        {
            _newspaperPageIndex = Mathf.Clamp(targetPage, 0, 1);
            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetMaskToggleClip(false), 0.72f);

            // Rebuild strictly the custom art layer for the new page
            if (_customArtLayer != null)
            {
                for (int i = _customArtLayer.childCount - 1; i >= 0; i--)
                {
                    Destroy(_customArtLayer.GetChild(i).gameObject);
                }
            }
            BuildCustomNewspaperView(night, _newspaperPageIndex);
        }

        private void BuildCustomNewspaperView(int night, int pageIndex)
        {
            NewspaperIssueData issue = GetNewspaperIssueData(night);
            string weapon = GetWeaponForNightMinigame(night);

            // 1. Fullscreen crumpled vintage newsprint backdrop (Assets/Sprites/Newspaper.png)
            var bgRt = CreateAnchoredSprite(_customArtLayer, "NewspaperBg", _artConfig.newspaperBackground, Vector2.zero, Vector2.one, preserveAspect: false);
            if (pageIndex == 1)
            {
                // Flip texture horizontally on Page 2 so it genuinely looks like turning the exact sheet over!
                bgRt.localScale = new Vector3(-1f, 1f, 1f);
                bgRt.GetComponent<Image>().color = new Color(0.84f, 0.80f, 0.74f, 1f);
            }

            // Warm 1988 newsprint paper wash so dark charcoal ink reads cleanly over the creases
            Color washCol = pageIndex == 0
                ? new Color(0.86f, 0.80f, 0.69f, 0.34f)
                : new Color(0.80f, 0.75f, 0.66f, 0.30f);
            var wash = TylerlandUIKit.CreatePanel(_customArtLayer, "NewspaperWash", washCol, true);
            wash.GetComponent<Image>().raycastTarget = false;

            Color inkDark = new Color(0.09f, 0.075f, 0.065f, 0.96f);
            Color inkSub  = new Color(0.18f, 0.15f, 0.125f, 0.94f);
            Color inkRule = new Color(0.11f, 0.09f, 0.075f, 0.88f);
            Color stampRed = new Color(0.58f, 0.09f, 0.09f, 0.94f);

            if (pageIndex == 0)
            {
                // =========================================================================
                // PAGE 1 — CLASSIC FNAF 2 FRONT BROADSHEET (NO SKIP BUTTON; CLICK TO FLIP!)
                // =========================================================================
                var sheet = new GameObject("NewspaperFrontSheet", typeof(RectTransform));
                sheet.transform.SetParent(_customArtLayer, false);
                var sheetRt = sheet.GetComponent<RectTransform>();
                sheetRt.anchorMin = new Vector2(0.075f, 0.085f);
                sheetRt.anchorMax = new Vector2(0.925f, 0.945f);
                sheetRt.offsetMin = Vector2.zero;
                sheetRt.offsetMax = Vector2.zero;

                var vlg = sheet.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(32, 32, 16, 12);
                vlg.spacing = 10f;
                vlg.childAlignment = TextAnchor.UpperCenter;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                // Heavy top newspaper border rule
                var topThick = TylerlandUIKit.CreatePanel(sheet.transform, "TopThickRule", inkRule, false);
                topThick.gameObject.AddComponent<LayoutElement>().preferredHeight = 6f;

                // Masthead ("DALLAS COUNTY GAZETTE")
                var masthead = TylerlandUIKit.CreateText(sheet.transform, issue.PaperName, 54, inkDark, TextAnchor.MiddleCenter, FontStyle.Normal);
                masthead.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

                // Thin rule + Volume / Date / Price metadata strip
                var metaRuleTop = TylerlandUIKit.CreatePanel(sheet.transform, "MetaRuleTop", inkRule, false);
                metaRuleTop.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

                var metaRow = new GameObject("MetaRow", typeof(RectTransform));
                metaRow.transform.SetParent(sheet.transform, false);
                var metaHlg = metaRow.AddComponent<HorizontalLayoutGroup>();
                metaHlg.childForceExpandWidth = true;
                metaHlg.childForceExpandHeight = true;
                metaRow.AddComponent<LayoutElement>().preferredHeight = 28f;

                TylerlandUIKit.CreateText(metaRow.transform, issue.IssueTag, 18, inkSub, TextAnchor.MiddleLeft, FontStyle.Normal);
                TylerlandUIKit.CreateText(metaRow.transform, issue.DateLine.ToUpper(), 20, inkDark, TextAnchor.MiddleCenter, FontStyle.Normal);
                TylerlandUIKit.CreateText(metaRow.transform, "FINAL EDITION  •  25¢", 18, inkSub, TextAnchor.MiddleRight, FontStyle.Normal);

                var metaRuleBot = TylerlandUIKit.CreatePanel(sheet.transform, "MetaRuleBot", inkRule, false);
                metaRuleBot.gameObject.AddComponent<LayoutElement>().preferredHeight = 4f;

                // Giant Main Broadsheet Headline + Italic Subheadline Deck
                var headline = TylerlandUIKit.CreateText(sheet.transform, issue.Headline, 42, inkDark, TextAnchor.MiddleCenter, FontStyle.Normal);
                headline.lineSpacing = 1.08f;
                headline.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;

                var subhead = TylerlandUIKit.CreateText(sheet.transform, issue.Subheadline, 23, inkSub, TextAnchor.MiddleCenter, FontStyle.Italic);
                subhead.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

                var headDivider = TylerlandUIKit.CreatePanel(sheet.transform, "HeadDivider", inkRule, false);
                headDivider.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

                // FNAF 2 Two-Column Broadsheet Body: Left Photo + Pull Quote | Vertical Rule | Right Article Column
                var cols = new GameObject("ArticleColumns", typeof(RectTransform));
                cols.transform.SetParent(sheet.transform, false);
                var colsHlg = cols.AddComponent<HorizontalLayoutGroup>();
                colsHlg.spacing = 24f;
                colsHlg.childForceExpandWidth = false;
                colsHlg.childForceExpandHeight = true;
                cols.AddComponent<LayoutElement>().flexibleHeight = 1f;

                // LEFT COLUMN (Photo Box + Caption + Pull Quote)
                var leftCol = new GameObject("LeftPhotoColumn", typeof(RectTransform));
                leftCol.transform.SetParent(cols.transform, false);
                var leftLe = leftCol.AddComponent<LayoutElement>();
                leftLe.preferredWidth = 490f;
                leftLe.flexibleHeight = 1f;
                var leftVlg = leftCol.AddComponent<VerticalLayoutGroup>();
                leftVlg.spacing = 10f;
                leftVlg.childForceExpandWidth = true;
                leftVlg.childForceExpandHeight = false;

                // Centered exact-square transparent PNG close-up headshot (zero stretch + tight head zoom + zero gray box!)
                var photoAlignWrap = new GameObject("PhotoAlignWrap", typeof(RectTransform));
                photoAlignWrap.transform.SetParent(leftCol.transform, false);
                var wrapLe = photoAlignWrap.AddComponent<LayoutElement>();
                wrapLe.preferredHeight = 330f;
                var wrapHlg = photoAlignWrap.AddComponent<HorizontalLayoutGroup>();
                wrapHlg.childAlignment = TextAnchor.MiddleCenter;
                wrapHlg.childForceExpandWidth = false;
                wrapHlg.childForceExpandHeight = false;

                var photoFrameGo = new GameObject("PhotoFrame", typeof(RectTransform), typeof(RectMask2D));
                photoFrameGo.transform.SetParent(photoAlignWrap.transform, false);
                var photoFrame = photoFrameGo.GetComponent<RectTransform>();
                var frameLe = photoFrameGo.AddComponent<LayoutElement>();
                frameLe.preferredWidth = 330f;
                frameLe.preferredHeight = 330f;

                // Crisp thin ink photo outline (4 edge lines — no opaque background fill!)
                CreateInkBorderEdges(photoFrame, inkDark, 2.5f);

                Sprite photoSpr = (_artConfig != null && _artConfig.dioramaDoorwayNormal != null
                    && issue.PhotoDioramaIndex >= 0 && issue.PhotoDioramaIndex < _artConfig.dioramaDoorwayNormal.Length)
                    ? _artConfig.dioramaDoorwayNormal[issue.PhotoDioramaIndex]
                    : null;
                if (photoSpr != null && photoSpr.texture != null)
                {
                    var headGo = new GameObject("HeadshotPhoto", typeof(RectTransform), typeof(RawImage));
                    headGo.transform.SetParent(photoFrame, false);
                    var headRt = headGo.GetComponent<RectTransform>();
                    headRt.anchorMin = new Vector2(0.015f, 0.015f);
                    headRt.anchorMax = new Vector2(0.985f, 0.985f);
                    headRt.offsetMin = Vector2.zero;
                    headRt.offsetMax = Vector2.zero;

                    var raw = headGo.GetComponent<RawImage>();
                    raw.texture = photoSpr.texture;
                    raw.raycastTarget = false;

                    // Mathematically exact 1:1 pixel-square UV crop centered tightly on the head & collar (zero stretch!)
                    float texW = Mathf.Max(1f, photoSpr.texture.width);
                    float texH = Mathf.Max(1f, photoSpr.texture.height);
                    float cropPx;
                    float topPx;
                    switch (issue.PhotoDioramaIndex)
                    {
                        case 0: cropPx = 250f; topPx = 25f; break; // Erle head + sheriff hat
                        case 1: cropPx = 285f; topPx = 8f;  break; // Tyler lion head + mane
                        case 2: cropPx = 250f; topPx = 32f; break; // Orville head + collar
                        default: cropPx = 240f; topPx = 94f; break; // Sandy head + repair cap (tight zoom!)
                    }
                    float uvW = cropPx / texW;
                    float uvH = cropPx / texH;
                    float uvX = 0.5f - uvW * 0.5f;
                    float uvY = Mathf.Clamp01(1f - (topPx + cropPx) / texH);
                    raw.uvRect = new Rect(uvX, uvY, uvW, uvH);
                    raw.color = new Color(0.96f, 0.92f, 0.86f, 0.96f);
                }

                var capTxt = TylerlandUIKit.CreateText(leftCol.transform, issue.PhotoCaption, 16, inkSub, TextAnchor.MiddleCenter, FontStyle.Italic);
                capTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

                var quoteTopRule = TylerlandUIKit.CreatePanel(leftCol.transform, "QuoteTop", inkRule, false);
                quoteTopRule.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

                var quoteTxt = TylerlandUIKit.CreateText(leftCol.transform, issue.PullQuote, 21, inkDark, TextAnchor.MiddleCenter, FontStyle.Italic);
                quoteTxt.lineSpacing = 1.25f;
                quoteTxt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

                var quoteBotRule = TylerlandUIKit.CreatePanel(leftCol.transform, "QuoteBot", inkRule, false);
                quoteBotRule.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

                // VERTICAL COLUMN DIVIDER
                var vDiv = TylerlandUIKit.CreatePanel(cols.transform, "ColumnDivider", inkRule, false);
                var vDivLe = vDiv.gameObject.AddComponent<LayoutElement>();
                vDivLe.preferredWidth = 2f;
                vDivLe.flexibleHeight = 1f;

                // RIGHT COLUMN (Main Broadsheet Story Copy)
                var rightCol = new GameObject("RightStoryColumn", typeof(RectTransform));
                rightCol.transform.SetParent(cols.transform, false);
                var rightLe = rightCol.AddComponent<LayoutElement>();
                rightLe.flexibleWidth = 1f;
                rightLe.flexibleHeight = 1f;
                var rightVlg = rightCol.AddComponent<VerticalLayoutGroup>();
                rightVlg.padding = new RectOffset(6, 6, 4, 4);
                rightVlg.childForceExpandWidth = true;
                rightVlg.childForceExpandHeight = true;

                var bodyTxt = TylerlandUIKit.CreateText(rightCol.transform, issue.BodyText, 22, inkDark, TextAnchor.UpperLeft, FontStyle.Normal);
                bodyTxt.lineSpacing = 1.32f;

                // Bottom click-to-flip prompt (NO skip button on Page 1!)
                var promptWrap = new GameObject("FlipPromptWrap", typeof(RectTransform));
                promptWrap.transform.SetParent(_customArtLayer, false);
                var pRt = promptWrap.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.08f, 0.022f);
                pRt.anchorMax = new Vector2(0.92f, 0.072f);
                pRt.offsetMin = Vector2.zero;
                pRt.offsetMax = Vector2.zero;

                var promptTxt = TylerlandUIKit.CreateText(
                    promptWrap.transform,
                    "PAGE 1 / 2   —   CLICK ANYWHERE TO TURN PAGE OVER  ▸",
                    20,
                    inkDark,
                    TextAnchor.MiddleCenter,
                    FontStyle.Normal);
                promptTxt.rectTransform.anchorMin = Vector2.zero;
                promptTxt.rectTransform.anchorMax = Vector2.one;
                promptTxt.rectTransform.offsetMin = Vector2.zero;
                promptTxt.rectTransform.offsetMax = Vector2.zero;

                // Full-screen invisible click layer so clicking anywhere flips to Page 2 (Reverse Side — Confidential)
                var clickOverlay = new GameObject("NewspaperFlipClickArea", typeof(RectTransform), typeof(Image), typeof(Button));
                clickOverlay.transform.SetParent(_customArtLayer, false);
                var cRt = clickOverlay.GetComponent<RectTransform>();
                cRt.anchorMin = Vector2.zero;
                cRt.anchorMax = Vector2.one;
                cRt.offsetMin = Vector2.zero;
                cRt.offsetMax = Vector2.zero;
                clickOverlay.GetComponent<Image>().color = Color.clear;
                clickOverlay.GetComponent<Button>().onClick.AddListener(() => FlipNewspaperToPage(night, 1));
            }
            else
            {
                // =========================================================================
                // PAGE 2 — REVERSE SIDE — CONFIDENTIAL (CONTINUE BUTTON UNLOCKED HERE!)
                // =========================================================================
                // Stamped red "REVERSE SIDE — CONFIDENTIAL" header box
                var stampBox = TylerlandUIKit.CreatePanel(_customArtLayer, "ConfidentialStampBox", new Color(0.58f, 0.09f, 0.09f, 0.07f), false);
                stampBox.anchorMin = new Vector2(0.18f, 0.785f);
                stampBox.anchorMax = new Vector2(0.82f, 0.905f);
                stampBox.offsetMin = Vector2.zero;
                stampBox.offsetMax = Vector2.zero;
                stampBox.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
                TylerlandUIKit.AddBorder(stampBox.gameObject, stampRed, 4.5f);

                var stampHeader = TylerlandUIKit.CreateText(stampBox, issue.ReverseHeader, 44, stampRed, TextAnchor.MiddleCenter, FontStyle.Normal);
                stampHeader.rectTransform.anchorMin = Vector2.zero;
                stampHeader.rectTransform.anchorMax = Vector2.one;
                stampHeader.rectTransform.offsetMin = Vector2.zero;
                stampHeader.rectTransform.offsetMax = Vector2.zero;

                // Technical Grail Robotics Dossier Column
                var dossier = new GameObject("ConfidentialDossier", typeof(RectTransform));
                dossier.transform.SetParent(_customArtLayer, false);
                var dosRt = dossier.GetComponent<RectTransform>();
                dosRt.anchorMin = new Vector2(0.14f, 0.245f);
                dosRt.anchorMax = new Vector2(0.86f, 0.745f);
                dosRt.offsetMin = Vector2.zero;
                dosRt.offsetMax = Vector2.zero;

                var dosVlg = dossier.AddComponent<VerticalLayoutGroup>();
                dosVlg.padding = new RectOffset(36, 36, 16, 16);
                dosVlg.spacing = 18f;
                dosVlg.childAlignment = TextAnchor.UpperCenter;
                dosVlg.childForceExpandWidth = true;
                dosVlg.childForceExpandHeight = false;

                var unitTxt = TylerlandUIKit.CreateText(dossier.transform, issue.ReverseUnitTag, 32, inkDark, TextAnchor.MiddleCenter, FontStyle.Normal);
                unitTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

                var unitRule = TylerlandUIKit.CreatePanel(dossier.transform, "UnitRule", inkRule, false);
                unitRule.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;

                var revBody = TylerlandUIKit.CreateText(dossier.transform, issue.ReverseBodyText, 22, inkDark, TextAnchor.MiddleCenter, FontStyle.Normal);
                revBody.lineSpacing = 1.28f;
                revBody.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

                // Bold highlighted final warning ("One flash is not enough.")
                var warnBox = TylerlandUIKit.CreatePanel(dossier.transform, "EmphasisBox", new Color(0.58f, 0.09f, 0.09f, 0.11f), false);
                warnBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
                TylerlandUIKit.AddBorder(warnBox.gameObject, stampRed, 2.5f);
                var warnTxt = TylerlandUIKit.CreateText(warnBox, issue.ReverseEmphasisLine, 32, stampRed, TextAnchor.MiddleCenter, FontStyle.Normal);
                warnTxt.rectTransform.anchorMin = Vector2.zero;
                warnTxt.rectTransform.anchorMax = Vector2.one;
                warnTxt.rectTransform.offsetMin = Vector2.zero;
                warnTxt.rectTransform.offsetMax = Vector2.zero;

                // Permanent Weapon Unlock Stamp
                var weapPanel = TylerlandUIKit.CreatePanel(_customArtLayer, "WeaponStamp", new Color(0.10f, 0.085f, 0.075f, 0.90f), false);
                weapPanel.anchorMin = new Vector2(0.18f, 0.155f);
                weapPanel.anchorMax = new Vector2(0.82f, 0.222f);
                weapPanel.offsetMin = Vector2.zero;
                weapPanel.offsetMax = Vector2.zero;
                var weapTxt = TylerlandUIKit.CreateText(
                    weapPanel,
                    $"★ PERMANENT WEAPON UNLOCKED: <color=#4ade80>{weapon.ToUpper()}</color>   (1 USE PER RUN)",
                    22,
                    TylerlandUIKit.BoneText,
                    TextAnchor.MiddleCenter,
                    FontStyle.Normal);
                weapTxt.rectTransform.anchorMin = Vector2.zero;
                weapTxt.rectTransform.anchorMax = Vector2.one;
                weapTxt.rectTransform.offsetMin = Vector2.zero;
                weapTxt.rectTransform.offsetMax = Vector2.zero;

                // Bottom Navigation Row: Front Page flip-back + Continue to Soul Shop (ONLY on Page 2!)
                var btnRow = new GameObject("NewspaperPage2Buttons", typeof(RectTransform));
                btnRow.transform.SetParent(_customArtLayer, false);
                var btnRt = btnRow.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0.20f, 0.042f);
                btnRt.anchorMax = new Vector2(0.80f, 0.128f);
                btnRt.offsetMin = Vector2.zero;
                btnRt.offsetMax = Vector2.zero;

                var btnHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
                btnHlg.spacing = 22f;
                btnHlg.childForceExpandWidth = false;
                btnHlg.childForceExpandHeight = true;

                var backBtn = TylerlandUIKit.CreateGothicButton(btnRow.transform, "◂ FRONT PAGE", isExitStyle: false, () =>
                {
                    FlipNewspaperToPage(night, 0);
                }, 66f, 22);
                backBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 310f;

                var contBtn = TylerlandUIKit.CreateGothicButton(btnRow.transform, "CONTINUE TO SOUL SHOP", isExitStyle: false, () =>
                {
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.SoulShop);
                }, 66f, 24);
                contBtn.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        private void BuildNewspaperView(int night)
        {
            int codexIdx = Mathf.Clamp(night, 1, 4); // CodexEntries[1..4] are Sandy, Orville, Erle, Tyler newspapers
            var entry = ShopCatalog.CodexEntries[codexIdx];
            string weapon = GetWeaponForNightMinigame(night);

            var paper = TylerlandUIKit.CreatePanel(_contentContainer, "NewspaperCard", new Color(0.14f, 0.13f, 0.11f, 1f), false);
            TylerlandUIKit.AddBorder(paper.gameObject, TylerlandUIKit.AccentGold, 2f);
            var vlg = paper.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(36, 36, 28, 28);
            vlg.spacing = 14f;
            vlg.childForceExpandWidth = true;
            paper.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TylerlandUIKit.CreateText(paper, entry.Title.ToUpper(), 28, TylerlandUIKit.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var body = TylerlandUIKit.CreateText(paper, entry.Body, 20, TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter);
            body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TylerlandUIKit.CreateText(paper, $"★ PERMANENT WEAPON UNLOCKED: <color=#4ade80><b>{weapon}</b></color> (1 use per run; available on later nights & future runs)", 18, TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        #endregion

        #region Vessel CREATE Minigame (GDD §8 p.35 — No Newspaper) & Night 6 Transition
        private void StartCreateSequence()
        {
            OpenSubView(HubSubView.CreateMinigame);
        }

        private void BuildCreateMinigameView()
        {
            RetroMinigamePlayer.Mount(
                _customArtLayer,
                RetroMinigameType.VesselCreate,
                allowSkip: false,
                onComplete: CompleteCreateSequence,
                onSkipReplay: null);
        }

        private void CompleteCreateSequence()
        {
            if (RunManager.HasInstance) RunManager.Instance.State.hasCompletedCreateSequence = true;
            if (MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockLoreFlag("CODEX_VESSEL_REVEAL");
                MetaProgressionManager.Instance.SaveToDisk();
            }
            // No newspaper clipping after CREATE; Night 6 begins directly (GDD p.35)
            if (RunManager.HasInstance) RunManager.Instance.AdvanceToNextNight();
        }

        private void BuildNight6TransitionView()
        {
            var box = TylerlandUIKit.CreatePanel(_contentContainer, "Night6Box", TylerlandUIKit.CardBg, false);
            TylerlandUIKit.AddBorder(box.gameObject, TylerlandUIKit.AccentGold, 2f);
            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(34, 34, 28, 28);
            vlg.spacing = 14f;
            box.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TylerlandUIKit.CreateText(box,
                "All four mimicked animatronic parts have been torn away from Vessel.\n\n" +
                "<b>PERCIVAL SUMMERS</b> emerges as <b>TRUE VESSEL</b>.\n\n" +
                "<color=#ffd700>★ SPECIAL BOSS WEAPON ACQUIRED</color>\n" +
                "Night 7 Rules: 6 hourly phases (12 AM – 6 AM). Build <b>Stagger</b> via camera & door defenses to open an <b>Attack QTE</b> (max 1 critical hit per hour). Land <b>4 critical hits before 6:00 AM</b> for the True Ending!",
                20, TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter);
        }
        #endregion

        #region Codex, Victory & Game Over
        /// <summary>
        /// Custom Gothic Codex View built with the Settings Menu asset suite (mainmenu.panel.png carved lion frame,
        /// mainmenu.button.png bone double-bordered buttons, mainmenu.littlebutton_0/1 star-ring unlock badges, and bone-ivory scrollbar).
        /// </summary>
        private void BuildCustomCodexView()
        {
            // Fullscreen dark dim backdrop (matching Settings overlay framing)
            TylerlandUIKit.CreatePanel(_customArtLayer, "CodexBackdrop", new Color(0.02f, 0.02f, 0.03f, 0.96f), true);

            // Main Gothic Panel (exact same dimensions & mainmenu.panel.png header bar as SettingsPanelUI)
            var panel = TylerlandUIKit.CreateGothicPanel(_customArtLayer, "CodexGothicPanel", withHeaderBar: true);
            panel.anchorMin = new Vector2(0.125f, 0.045f);
            panel.anchorMax = new Vector2(0.875f, 0.955f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;

            // Top Header Band — dead-center inside mainmenu.panel.png's carved top banner (y = 89.2%..97.8%)
            var headerBand = new GameObject("CodexHeaderBand", typeof(RectTransform));
            headerBand.transform.SetParent(panel, false);
            var hrt = headerBand.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.03f, 0.892f);
            hrt.anchorMax = new Vector2(0.97f, 0.978f);
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            var hhlg = headerBand.AddComponent<HorizontalLayoutGroup>();
            hhlg.spacing = 14f;
            hhlg.childAlignment = TextAnchor.MiddleCenter;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = false;

            if (_artConfig != null && _artConfig.mainMenuToggleRing != null)
            {
                CreateCodexStarBadge(headerBand.transform, unlocked: true, size: 32f);
            }
            var title = TylerlandUIKit.CreateText(headerBand.transform, "TYLERLAND CODEX — ARCHIVE & RECORDS", 32, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Body Content Area strictly below mainmenu.panel.png's top ivory divider bar
            var body = new GameObject("CodexBody", typeof(RectTransform));
            body.transform.SetParent(panel, false);
            var brt = body.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.028f, 0.032f);
            brt.anchorMax = new Vector2(0.972f, 0.876f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;

            var vlg = body.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 10, 12);
            vlg.spacing = 12f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Count unlocked entries for the Gothic section sub-header
            int unlockedCount = 0;
            int totalCount = ShopCatalog.CodexEntries.Length;
            for (int i = 0; i < totalCount; i++)
            {
                if (MetaProgressionManager.HasInstance &&
                    MetaProgressionManager.Instance.State.unlockedLoreFlags.Contains(ShopCatalog.CodexEntries[i].Id))
                {
                    unlockedCount++;
                }
            }

            var subHdr = TylerlandUIKit.CreateText(
                body.transform,
                $"PERMANENT NARRATIVE ARCHIVE   •   UNLOCKED RECORDS: {unlockedCount} / {totalCount}",
                17,
                TylerlandUIKit.BoneTextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            subHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Scrollable Records Container + Bone-Styled Vertical Scrollbar
            var scrollRow = new GameObject("CodexScrollRow", typeof(RectTransform));
            scrollRow.transform.SetParent(body.transform, false);
            var scrollRowLe = scrollRow.AddComponent<LayoutElement>();
            scrollRowLe.flexibleHeight = 1f;
            scrollRowLe.minHeight = 320f;

            var scrollGo = new GameObject("CodexScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(scrollRow.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = new Vector2(-22f, 0f);
            scrollGo.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.035f, 0.55f);
            CreateInkBorderEdges(scrollGo.transform, new Color(0.84f, 0.80f, 0.72f, 0.28f), 1.5f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(10f, 10f);
            vpRt.offsetMax = new Vector2(-10f, -10f);

            var content = new GameObject("CodexList", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            var listVlg = content.AddComponent<VerticalLayoutGroup>();
            listVlg.padding = new RectOffset(8, 8, 6, 12);
            listVlg.spacing = 14f;
            listVlg.childForceExpandWidth = true;
            listVlg.childForceExpandHeight = false;

            var csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Vertical Scrollbar styled with Settings DarkTrack + BoneFill
            var sbGo = new GameObject("CodexScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(scrollRow.transform, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.offsetMin = new Vector2(-12f, 2f);
            sbRt.offsetMax = new Vector2(-2f, -2f);
            sbGo.GetComponent<Image>().color = TylerlandUIKit.DarkTrack;

            var sbSlide = new GameObject("SlidingArea", typeof(RectTransform));
            sbSlide.transform.SetParent(sbGo.transform, false);
            var sbSlideRt = sbSlide.GetComponent<RectTransform>();
            sbSlideRt.anchorMin = Vector2.zero;
            sbSlideRt.anchorMax = Vector2.one;
            sbSlideRt.offsetMin = new Vector2(1f, 2f);
            sbSlideRt.offsetMax = new Vector2(-1f, -2f);

            var sbHandle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            sbHandle.transform.SetParent(sbSlide.transform, false);
            var sbHandleRt = sbHandle.GetComponent<RectTransform>();
            sbHandleRt.anchorMin = Vector2.zero;
            sbHandleRt.anchorMax = Vector2.one;
            sbHandleRt.offsetMin = Vector2.zero;
            sbHandleRt.offsetMax = Vector2.zero;
            var sbHandleImg = sbHandle.GetComponent<Image>();
            sbHandleImg.color = TylerlandUIKit.BoneFill;

            var scrollbar = sbGo.GetComponent<Scrollbar>();
            scrollbar.handleRect = sbHandleRt;
            scrollbar.targetGraphic = sbHandleImg;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.verticalScrollbar = scrollbar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 38f;

            // Populate Gothic Codex Record Cards
            for (int i = 0; i < totalCount; i++)
            {
                var entry = ShopCatalog.CodexEntries[i];
                bool unlocked = MetaProgressionManager.HasInstance &&
                    MetaProgressionManager.Instance.State.unlockedLoreFlags.Contains(entry.Id);

                Color cardBg = unlocked
                    ? new Color(0.055f, 0.053f, 0.050f, 0.90f)
                    : new Color(0.035f, 0.035f, 0.038f, 0.78f);
                Color borderCol = unlocked
                    ? new Color(0.84f, 0.80f, 0.72f, 0.72f)
                    : new Color(0.42f, 0.40f, 0.37f, 0.42f);

                var card = TylerlandUIKit.CreatePanel(content.transform, "Codex_" + entry.Id, cardBg, false);
                CreateInkBorderEdges(card, borderCol, unlocked ? 1.8f : 1.2f);
                var cvlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                cvlg.padding = new RectOffset(22, 22, 16, 16);
                cvlg.spacing = 10f;
                cvlg.childForceExpandWidth = true;
                cvlg.childForceExpandHeight = false;

                // Card Title Row with Settings Star-Ring Badge (filled dot = unlocked, empty ring = locked)
                var titleRow = new GameObject("TitleRow", typeof(RectTransform));
                titleRow.transform.SetParent(card, false);
                var thlg = titleRow.AddComponent<HorizontalLayoutGroup>();
                thlg.spacing = 12f;
                thlg.childAlignment = TextAnchor.MiddleLeft;
                thlg.childForceExpandWidth = false;
                thlg.childForceExpandHeight = false;

                CreateCodexStarBadge(titleRow.transform, unlocked, size: 28f);

                var titleTxt = TylerlandUIKit.CreateText(
                    titleRow.transform,
                    unlocked
                        ? $"{entry.Title}   <size=17><color=#a8a296>— {entry.Subtitle}</color></size>"
                        : $"[LOCKED RECORD]   <size=18><color=#78736a>{entry.Subtitle}</color></size>",
                    23,
                    unlocked ? TylerlandUIKit.BoneText : TylerlandUIKit.BoneTextMuted,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                titleTxt.lineSpacing = 1.2f;
                titleTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                if (unlocked)
                {
                    // Thin bone divider line inside unlocked dossier card
                    var rule = TylerlandUIKit.CreatePanel(card, "Rule", new Color(0.84f, 0.80f, 0.72f, 0.24f), false);
                    rule.gameObject.AddComponent<LayoutElement>().preferredHeight = 1.5f;

                    var bodyTxt = TylerlandUIKit.CreateText(card, entry.Body, 20, new Color(0.91f, 0.89f, 0.84f, 1f), TextAnchor.UpperLeft, FontStyle.Normal);
                    bodyTxt.lineSpacing = 1.32f;
                }
            }

            // Footer Row using Settings Menu Gothic Button (mainmenu.button.png)
            var footer = new GameObject("CodexFooter", typeof(RectTransform));
            footer.transform.SetParent(body.transform, false);
            var footerHlg = footer.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 22f;
            footerHlg.childForceExpandWidth = true;
            footer.AddComponent<LayoutElement>().preferredHeight = 64f;

            string backLabel = _returnFromCodex == HubSubView.Victory ? "←  BACK TO ENDING" : "←  BACK";
            TylerlandUIKit.CreateGothicButton(footer.transform, backLabel, isExitStyle: false, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                OpenSubView(_returnFromCodex);
            }, 62f, 20);
        }

        private void CreateCodexStarBadge(Transform parent, bool unlocked, float size)
        {
            var badgeGo = new GameObject("StarBadge", typeof(RectTransform));
            badgeGo.transform.SetParent(parent, false);
            var le = badgeGo.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.minWidth = size;
            le.preferredHeight = size;
            le.minHeight = size;

            if (_artConfig != null && _artConfig.mainMenuToggleRing != null)
            {
                var ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(badgeGo.transform, false);
                var rrt = ringGo.GetComponent<RectTransform>();
                rrt.anchorMin = Vector2.zero;
                rrt.anchorMax = Vector2.one;
                rrt.offsetMin = Vector2.zero;
                rrt.offsetMax = Vector2.zero;
                var ringImg = ringGo.GetComponent<Image>();
                ringImg.sprite = _artConfig.mainMenuToggleRing;
                ringImg.preserveAspect = true;
                ringImg.color = unlocked ? Color.white : new Color(0.55f, 0.52f, 0.48f, 0.65f);
                ringImg.raycastTarget = false;

                if (unlocked && _artConfig.mainMenuToggleDot != null)
                {
                    var dotGo = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                    dotGo.transform.SetParent(ringGo.transform, false);
                    var drt = dotGo.GetComponent<RectTransform>();
                    drt.anchorMin = new Vector2(0.24f, 0.24f);
                    drt.anchorMax = new Vector2(0.76f, 0.76f);
                    drt.offsetMin = Vector2.zero;
                    drt.offsetMax = Vector2.zero;
                    var dotImg = dotGo.GetComponent<Image>();
                    dotImg.sprite = _artConfig.mainMenuToggleDot;
                    dotImg.preserveAspect = true;
                    dotImg.color = Color.white;
                    dotImg.raycastTarget = false;
                }
            }
        }

        private void BuildCodexView()
        {
            // 7A: Crisp scrollable Codex with generous larger KNYuanmo-Regular font (20-23px) & open line spacing (zero blur!)
            var scrollGo = new GameObject("CodexScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_contentContainer, false);
            scrollGo.GetComponent<Image>().color = new Color(0.03f, 0.035f, 0.055f, 0.55f);
            scrollGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(8f, 8f);
            vpRt.offsetMax = new Vector2(-8f, -8f);

            var content = new GameObject("CodexList", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 14);
            vlg.spacing = 14f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            for (int i = 0; i < ShopCatalog.CodexEntries.Length; i++)
            {
                var entry = ShopCatalog.CodexEntries[i];
                bool unlocked = MetaProgressionManager.HasInstance && MetaProgressionManager.Instance.State.unlockedLoreFlags.Contains(entry.Id);

                var card = TylerlandUIKit.CreatePanel(content.transform, "Codex_" + entry.Id, new Color(0.055f, 0.06f, 0.09f, 0.97f), false);
                TylerlandUIKit.AddBorder(card.gameObject, unlocked ? TylerlandUIKit.AccentGold : TylerlandUIKit.BorderSubtle, 1.5f);
                var cvlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                cvlg.padding = new RectOffset(22, 22, 16, 16);
                cvlg.spacing = 8f;
                cvlg.childForceExpandWidth = true;
                cvlg.childForceExpandHeight = false;

                var titleTxt = TylerlandUIKit.CreateText(
                    card,
                    unlocked
                        ? $"★ {entry.Title}   <size=17><color=#b5b0a4>— {entry.Subtitle}</color></size>"
                        : $"[LOCKED]   {entry.Subtitle}",
                    23,
                    unlocked ? TylerlandUIKit.AccentGold : TylerlandUIKit.BoneTextMuted,
                    TextAnchor.MiddleLeft,
                    FontStyle.Normal);
                titleTxt.lineSpacing = 1.2f;

                if (unlocked)
                {
                    var bodyTxt = TylerlandUIKit.CreateText(card, entry.Body, 20, new Color(0.93f, 0.91f, 0.87f, 1f), TextAnchor.UpperLeft, FontStyle.Normal);
                    bodyTxt.lineSpacing = 1.32f;
                }
            }
        }

        private static void CreateInkBorderEdges(Transform parent, Color col, float thickness)
        {
            void Edge(string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = min;
                rt.anchorMax = max;
                rt.offsetMin = offMin;
                rt.offsetMax = offMax;
                var img = go.GetComponent<Image>();
                img.color = col;
                img.raycastTarget = false;
            }
            Edge("BorderTop",    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
            Edge("BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
            Edge("BorderLeft",   new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
            Edge("BorderRight",  new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);
        }

        private static void AddDropShadow(Text txt, float dist = 3f)
        {
            if (txt == null) return;
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.92f);
            sh.effectDistance = new Vector2(dist, -dist);
        }

        private static RectTransform CreateAnchoredSprite(Transform parent, string name, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax, bool preserveAspect = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return rt;
        }

        private void BuildCustomVictoryView(bool isTrueEnding)
        {
            int money = RunManager.HasInstance ? RunManager.Instance.Money : 0;
            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;

            // 1. Fullscreen blurred red-curtain Tyler stage backdrop (winscreen.background.png)
            CreateAnchoredSprite(_customArtLayer, "WinBg", _artConfig.winScreenBackground, Vector2.zero, Vector2.one, preserveAspect: false);

            // Subtle dark top/bottom scrim so handwritten banner & bottom controls read cleanly
            var scrim = TylerlandUIKit.CreatePanel(_customArtLayer, "WinScrim", new Color(0f, 0f, 0f, 0.22f), true);
            scrim.GetComponent<Image>().raycastTarget = false;

            // 2. Top handwritten "Good job!!!" banner (winscreen.win.png)
            _winBannerRect = CreateAnchoredSprite(_customArtLayer, "WinBanner", _artConfig.winScreenBanner, new Vector2(0.24f, 0.72f), new Vector2(0.76f, 0.965f), preserveAspect: true);

            // 3. Center paycheck ("You're fired :)" / "$ 200.00" — winscreen.check.png)
            _winCheckRect = CreateAnchoredSprite(_customArtLayer, "WinPaycheck", _artConfig.winScreenCheck, new Vector2(0.14f, 0.245f), new Vector2(0.86f, 0.725f), preserveAspect: true);
            _winCheckRect.localRotation = Quaternion.Euler(0f, 0f, -1.1f);

            // 4. Crisp KNYuanmo ending badge & shift summary strip directly below the paycheck
            var infoBox = new GameObject("WinInfoStrip", typeof(RectTransform));
            infoBox.transform.SetParent(_customArtLayer, false);
            var infoRt = infoBox.GetComponent<RectTransform>();
            infoRt.anchorMin = new Vector2(0.10f, 0.145f);
            infoRt.anchorMax = new Vector2(0.90f, 0.240f);
            infoRt.offsetMin = Vector2.zero;
            infoRt.offsetMax = Vector2.zero;

            var infoVlg = infoBox.AddComponent<VerticalLayoutGroup>();
            infoVlg.spacing = 4f;
            infoVlg.childAlignment = TextAnchor.MiddleCenter;
            infoVlg.childForceExpandWidth = true;
            infoVlg.childForceExpandHeight = false;

            string heading = isTrueEnding
                ? "<color=#ffd700>★ TRUE ENDING COMPLETE — TRUE VESSEL DEFEATED ★</color>"
                : "<color=#dfd7c8>★ NORMAL ENDING COMPLETE — 5 NIGHTS SURVIVED ★</color>";
            var headTxt = TylerlandUIKit.CreateText(infoBox.transform, heading, 26, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddDropShadow(headTxt, 2.5f);

            string subLine = isTrueEnding
                ? $"FINAL SALARY: <color=#4ade80>${money}</color>    |    SOUL COINS: <color=#e879f9>✦ {souls}</color>    |    PERCIVAL SUMMERS RESTS"
                : $"FINAL SALARY: <color=#4ade80>${money}</color>    |    SOUL COINS: <color=#e879f9>✦ {souls}</color>    |    <color=#c8bfb0>DEFEAT ALL 4 NIGHTMARES IN ONE RUN FOR TRUE ENDING</color>";
            var subTxt = TylerlandUIKit.CreateText(infoBox.transform, subLine, 18, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddDropShadow(subTxt, 2f);

            // 5. Bottom action buttons (bone-gothic buttons using KNYuanmo-Regular)
            var btnRow = new GameObject("WinButtons", typeof(RectTransform));
            btnRow.transform.SetParent(_customArtLayer, false);
            var btnRt = btnRow.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.16f, 0.042f);
            btnRt.anchorMax = new Vector2(0.84f, 0.132f);
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;

            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TylerlandUIKit.CreateGothicButton(btnRow.transform, "CODEX", isExitStyle: false, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                OpenSubView(HubSubView.Codex);
            }, 68f, 24);

            TylerlandUIKit.CreateGothicButton(btnRow.transform, "PLAY AGAIN", isExitStyle: false, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.BeginGameplayFromMenu(newRun: true, targetNight: 1);
            }, 68f, 24);

            TylerlandUIKit.CreateGothicButton(btnRow.transform, "MAIN MENU", isExitStyle: true, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.ReturnToMainMenuScene();
            }, 68f, 24);
        }

        private void BuildCustomGameOverView()
        {
            int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;

            // 1. Fullscreen black canvas with crisp red border (deathscreen.background.png)
            CreateAnchoredSprite(_customArtLayer, "DeathBg", _artConfig.deathScreenBackground, Vector2.zero, Vector2.one, preserveAspect: false);

            // 2. Top crimson title (KNYuanmo-Regular)
            var titleGo = new GameObject("DeathTitleWrap", typeof(RectTransform));
            titleGo.transform.SetParent(_customArtLayer, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.08f, 0.845f);
            titleRt.anchorMax = new Vector2(0.92f, 0.955f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            var titleTxt = TylerlandUIKit.CreateText(titleGo.transform, "YOU DIED", 68, new Color(0.86f, 0.13f, 0.15f, 1f), TextAnchor.MiddleCenter, FontStyle.Normal);
            titleTxt.rectTransform.anchorMin = Vector2.zero;
            titleTxt.rectTransform.anchorMax = Vector2.one;
            titleTxt.rectTransform.offsetMin = Vector2.zero;
            titleTxt.rectTransform.offsetMax = Vector2.zero;
            AddDropShadow(titleTxt, 4f);

            // 3. Centerpiece red-eyed skull (deathscreen.foreground.png)
            _deathSkullRect = CreateAnchoredSprite(_customArtLayer, "DeathSkull", _artConfig.deathScreenForeground, new Vector2(0.32f, 0.34f), new Vector2(0.68f, 0.835f), preserveAspect: true);

            // 4. Death details & persistent meta strip below skull (KNYuanmo-Regular)
            var infoBox = new GameObject("DeathInfoStrip", typeof(RectTransform));
            infoBox.transform.SetParent(_customArtLayer, false);
            var infoRt = infoBox.GetComponent<RectTransform>();
            infoRt.anchorMin = new Vector2(0.10f, 0.165f);
            infoRt.anchorMax = new Vector2(0.90f, 0.325f);
            infoRt.offsetMin = Vector2.zero;
            infoRt.offsetMax = Vector2.zero;

            var infoVlg = infoBox.AddComponent<VerticalLayoutGroup>();
            infoVlg.spacing = 6f;
            infoVlg.childAlignment = TextAnchor.MiddleCenter;
            infoVlg.childForceExpandWidth = true;
            infoVlg.childForceExpandHeight = false;

            string killerLabel = FormatKillerName(_lastKillerId);
            string causeLine = string.IsNullOrEmpty(killerLabel)
                ? $"NIGHT {night} — SHIFT TERMINATED"
                : $"NIGHT {night} — ELIMINATED BY <color=#ef4444>{killerLabel}</color>";
            var causeTxt = TylerlandUIKit.CreateText(infoBox.transform, causeLine, 28, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddDropShadow(causeTxt, 2.5f);

            string metaLine = $"Run reset to Night 1.   <color=#e879f9>✦ {souls} Soul Coins</color>, Soul Shop upgrades, unlocked weapons & Codex remain.";
            var metaTxt = TylerlandUIKit.CreateText(infoBox.transform, metaLine, 19, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddDropShadow(metaTxt, 2f);

            // 5. Bottom action buttons (bone-gothic buttons using KNYuanmo-Regular)
            var btnRow = new GameObject("DeathButtons", typeof(RectTransform));
            btnRow.transform.SetParent(_customArtLayer, false);
            var btnRt = btnRow.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.22f, 0.052f);
            btnRt.anchorMax = new Vector2(0.78f, 0.142f);
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;

            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 28f;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TylerlandUIKit.CreateGothicButton(btnRow.transform, "TRY AGAIN (NIGHT 1)", isExitStyle: false, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.BeginGameplayFromMenu(newRun: true, targetNight: 1);
            }, 68f, 24);

            TylerlandUIKit.CreateGothicButton(btnRow.transform, "MAIN MENU", isExitStyle: true, () =>
            {
                AudioSettingsManager.PlayTestTone(false);
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.ReturnToMainMenuScene();
            }, 68f, 24);
        }

        private static string FormatKillerName(string killerId)
        {
            if (string.IsNullOrEmpty(killerId)) return "";
            string lower = killerId.ToLowerInvariant();
            if (lower.Contains("true") && lower.Contains("vessel")) return "TRUE VESSEL";
            if (lower.Contains("vessel") || lower.Contains("boss")) return "THE VESSEL";
            if (lower.Contains("erle")) return "ERLE THE EAGLE";
            if (lower.Contains("tyler")) return "TYLER THE LION";
            if (lower.Contains("orville")) return "ORVILLE THE ORCA";
            if (lower.Contains("sandy")) return "SANDY THE SNAKE";
            return killerId.ToUpperInvariant();
        }

        private void BuildVictoryView(bool isTrueEnding)
        {
            int money = RunManager.HasInstance ? RunManager.Instance.Money : 0;
            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;

            var summary = TylerlandUIKit.CreateText(
                _contentContainer,
                (isTrueEnding
                    ? "<color=#ffd700><b>TRUE ENDING COMPLETE!</b></color>\nAll 4 Nightmares, CREATE, Vessel, and True Vessel conquered in one qualifying run.\n\n"
                    : "<b>NORMAL ENDING COMPLETE!</b>\nNights 1–5 survived. Permanent weapon unlocks, Soul Coins, Soul Shop purchases, and Codex entries carry into your next run.\n\n") +
                $"Final Shift Salary: <color=#4ade80>${money}</color>   |   Persistent Soul Coins: <color=#c084fc>✦ {souls}</color>",
                22,
                TylerlandUIKit.TextPrimary,
                TextAnchor.MiddleCenter);
            summary.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TylerlandUIKit.CreateButton(_contentContainer, "🏠 RETURN TO MAIN MENU", TylerlandUIKit.AccentEmerald, () =>
            {
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.ReturnToMainMenuScene();
            }, 60f, 22);
        }

        private void BuildGameOverView()
        {
            int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;

            var summary = TylerlandUIKit.CreateText(
                _contentContainer,
                $"You did not survive <b>Night {night}</b>.\n\n" +
                $"Salary, Normal Market items, Shattered/Nightmare damage, and boss progress have reset to Night 1.\n" +
                $"Your <color=#c084fc>✦ {souls} Soul Coins</color>, Soul Shop upgrades, permanent weapon unlocks (restored to 1 use), and Codex entries remain.",
                21,
                TylerlandUIKit.TextPrimary,
                TextAnchor.MiddleCenter);
            summary.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var btnRow = new GameObject("GameOverButtons", typeof(RectTransform));
            btnRow.transform.SetParent(_contentContainer, false);
            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childForceExpandWidth = true;
            btnRow.AddComponent<LayoutElement>().preferredHeight = 62f;

            TylerlandUIKit.CreateButton(btnRow.transform, "🔄 START NEW RUN (NIGHT 1)", TylerlandUIKit.AccentCrimson, () =>
            {
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.BeginGameplayFromMenu(newRun: true, targetNight: 1);
            }, 60f, 22);

            TylerlandUIKit.CreateButton(btnRow.transform, "🏠 RETURN TO MAIN MENU", TylerlandUIKit.BtnNeutral, () =>
            {
                if (GameFlowManager.HasInstance) GameFlowManager.Instance.ReturnToMainMenuScene();
            }, 60f, 22);
        }
        #endregion
    }
}
