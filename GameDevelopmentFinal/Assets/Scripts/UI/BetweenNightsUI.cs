using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Tylerland.Core;
using Tylerland.Config;
using Tylerland.Animatronics;
using Tylerland.Office;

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

        private static readonly string[] ShopTabAnimIds = { "sandy", "orville", "erle", "tyler" };
        private static readonly string[] ShopTabAnimLabels = { "SANDY", "ORVILLE", "ERLE", "TYLER" };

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

        // Subtle Mara's Shop idle animation targets
        private RectTransform _maraKeeperRect;
        private float _maraBaseAnchorY;
        private RectTransform _maraSignRect;
        private RectTransform _tipsJarRect;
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

        // Character Minigame & CREATE step state
        private int _minigameNight = 1;
        private int _minigameStep = 0;
        private readonly bool[] _createVisited = new bool[4]; // 0=Sandy, 1=Orville, 2=Erle, 3=Tyler
        private bool _createDialoguePhase = false;
        private int _createDialogueLine = 0;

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
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            GameEvents.OnSalaryCalculated += HandleSalaryCalculated;
            GameEvents.OnMoneyChanged += HandleCurrencyChanged;
            GameEvents.OnSoulCoinsChanged += HandleCurrencyChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnSalaryCalculated -= HandleSalaryCalculated;
            GameEvents.OnMoneyChanged -= HandleCurrencyChanged;
            GameEvents.OnSoulCoinsChanged -= HandleCurrencyChanged;
        }

        private void Start()
        {
            if (GameFlowManager.HasInstance)
            {
                HandleGameStateChanged(GameFlowManager.Instance.CurrentState, GameFlowManager.Instance.CurrentState);
            }
        }

        private void HandleSalaryCalculated(SalaryBreakdown sb) => _lastSalary = sb;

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
                    _customCurrencyText.text = $"SALARY: <color=#4ade80><b>${money}</b></color>   <color=#d8b4fe>|   SOUL COINS: ✦ {souls}</color>";
                }
                else if (_subView == HubSubView.SoulShop)
                {
                    _customCurrencyText.text = $"<color=#f0abfc>✦ SOUL COINS: <b>{souls}</b></color>";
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
                    _headerTitle.text = GetMinigameHeader(_minigameNight);
                    _headerSub.text = "Retro narrative sequence (no failure state) — permanently unlocks weapon & opens Soul Shop.";
                    BuildCharacterMinigameView();
                    break;

                case HubSubView.NewspaperClipping:
                    _headerTitle.text = "📰 TYLERLAND HERALD — ARCHIVE CLIPPING";
                    _headerSub.text = "Codex entry recorded permanently. Weapon unlocked for all runs (1 use per run).";
                    _primaryFooterBtn.gameObject.SetActive(true);
                    _primaryFooterBtnText.text = "✦ CONTINUE TO SOUL SHOP";
                    BuildNewspaperView(_minigameNight);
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
                    _headerTitle.text = "◈ CREATE — UNDERGROUND CENTER";
                    _headerSub.text = "All four Nightmare forms encountered in one run. Complete the four creation interactions.";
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
                    _headerTitle.text = "📖 TYLERLAND CODEX";
                    _headerSub.text = "Permanent narrative records unlocked automatically through story progression.";
                    _secondaryFooterBtn.gameObject.SetActive(true);
                    _secondaryFooterBtnText.text = "← BACK";
                    BuildCodexView();
                    break;

                case HubSubView.Victory:
                    _returnFromCodex = HubSubView.Victory;
                    bool isTrueEnding = RunManager.HasInstance && RunManager.Instance.State.trueEndingCompleted;
                    _headerTitle.text = isTrueEnding ? "🏆 TRUE ENDING — TRUE VESSEL DEFEATED" : "★ NORMAL ENDING — 5 NIGHTS SURVIVED";
                    _headerSub.text = isTrueEnding
                        ? "Four critical hits landed before 6:00 AM. Percival Summers rests."
                        : "To unlock CREATE, Night 6 Vessel & Night 7 True Vessel: hit all 4 animatronics with their weapons and face all 4 Nightmares in one run.";
                    _secondaryFooterBtn.gameObject.SetActive(true);
                    _secondaryFooterBtnText.text = "📖 VIEW CODEX";
                    BuildVictoryView(isTrueEnding);
                    break;

                case HubSubView.GameOver:
                    _headerTitle.text = "☠ SHIFT TERMINATED — RUN RESET";
                    _headerSub.text = "Death returns you to Night 1. Permanent weapon unlocks, Soul Coins, Soul Shop purchases, and Codex remain.";
                    BuildGameOverView();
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

            var sb = _lastSalary ?? new SalaryBreakdown(completedNight, 100 + (completedNight - 1) * 50, 0, 0, 100 + (completedNight - 1) * 50);
            TylerlandUIKit.CreateText(payCard, $"NIGHT {completedNight} SALARY BREAKDOWN", 19, TylerlandUIKit.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            TylerlandUIKit.CreateText(payCard,
                $"Base Salary: <color=#4ade80>+${sb.baseSalary}</color>   |   Clean Bonus: <color=#4ade80>+${sb.cleanNightBonus}</color>   |   Animatronic Repair Deduction: <color=#f87171>-${sb.repairDeductions}</color>\n" +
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
            topBtns.AddComponent<LayoutElement>().preferredHeight = 44f;

            TylerlandUIKit.CreateButton(topBtns.transform, "📖 CODEX", new Color(0.26f, 0.19f, 0.16f, 0.95f), () => OpenSubView(HubSubView.Codex), 42f, 17);
            TylerlandUIKit.CreateButton(topBtns.transform, $"⏭ SKIP → NIGHT {completedNight + 1}", new Color(0.22f, 0.28f, 0.22f, 0.95f), OnPrimaryFooterClicked, 42f, 17);

            // 3. Top-Left Pinned Paycheck Paper (Nightendpaper1)
            var payImg = CreateArtImage(_customArtLayer, "PaycheckPaper", _artConfig.nightEndPaycheckPaper, new Vector2(0.040f, 0.510f), new Vector2(0.484f, 0.742f), false, false);
            var payVlg = payImg.gameObject.AddComponent<VerticalLayoutGroup>();
            payVlg.padding = new RectOffset(34, 130, 34, 20);
            payVlg.spacing = 6f;
            payVlg.childForceExpandWidth = true;
            payVlg.childForceExpandHeight = false;

            var sb = _lastSalary ?? new SalaryBreakdown(completedNight, 100 + (completedNight - 1) * 50, 0, 0, 100 + (completedNight - 1) * 50);
            CreateShadowedText(payImg.transform, $"NIGHT {completedNight} PAYCHECK", 23, new Color(1f, 0.93f, 0.62f), TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(payImg.transform,
                $"Base Salary: <color=#86efac><b>+${sb.baseSalary}</b></color>   |   Clean Bonus: <color=#86efac><b>+${sb.cleanNightBonus}</b></color>\n" +
                $"Repair Deductions: <color=#fca5a5><b>-${sb.repairDeductions}</b></color>\n" +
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
            BuildCustomClipboardRouteCard(
                new Vector2(0.008f, 0.025f),
                new Vector2(0.515f, 0.545f),
                "EXCLUSIVE ROUTE A — SALARY ($)",
                "MARA'S SHOP (NORMAL MARKET)",
                $"Browse 20 random temporary upgrades per night across 4 animatronic tabs (5 each for Sandy, Orville, Erle, Tyler from the 80-item RNG cycle).\n\n<b>Leaving Mara's Shop starts Night {completedNight + 1} directly.</b>",
                "ENTER\nMARA'S SHOP",
                _artConfig.shopButtonLavender,
                _artConfig.shopButtonTan,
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
                alreadyUnlocked ? "MINIGAME /\nSOUL SHOP" : $"PLAY {charName.ToUpper()}\nMINIGAME",
                _artConfig.shopButtonLavender,
                _artConfig.shopButtonSoulDiamond,
                () => StartCharacterMinigame(completedNight));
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

            // Centered wrapper so the 402x203 button sprite keeps its exact 2:1 aspect ratio without stretching
            var btnRow = new GameObject("RouteBtnCenterRow", typeof(RectTransform));
            btnRow.transform.SetParent(safe.transform, false);
            var btnHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            btnHlg.childAlignment = TextAnchor.MiddleCenter;
            btnHlg.childForceExpandWidth = false;
            btnHlg.childForceExpandHeight = false;
            btnRow.AddComponent<LayoutElement>().preferredHeight = 96f;

            var btn = CreateSpriteCardButton(btnRow.transform, "RouteActionBtn", btnDefaultSprite, btnHoverSprite, onClick, true, preserveAspect: true);
            var btnLe = btn.gameObject.AddComponent<LayoutElement>();
            btnLe.preferredWidth = 190f;
            btnLe.preferredHeight = 96f;
            var btnTxt = CreateShadowedText(btn.transform, buttonText, 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var btnTxtRt = btnTxt.rectTransform;
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.offsetMin = new Vector2(14f, 8f);
            btnTxtRt.offsetMax = new Vector2(-14f, -8f);
        }

        private void BuildCustomNormalMarketView(int completedNight)
        {
            EnsureNormalOffersRolledForNight();
            _selectedNormalShopTab = Mathf.Clamp(_selectedNormalShopTab, 0, 3);
            var activeTabOffers = _rolledNormalOffersByTab[_selectedNormalShopTab];

            // Layer 1: Dark wavy purple wall backdrop
            CreateArtImage(_customArtLayer, "MaraWallBG", _artConfig.normalShopBackground, Vector2.zero, Vector2.one, false, false);

            // Layer 2: Hanging yellow "MARA'S SHOP" sign (top-left)
            if (_artConfig.normalShopSign != null)
            {
                var sign = CreateArtImage(_customArtLayer, "MaraSign", _artConfig.normalShopSign, new Vector2(0.032f, 0.715f), new Vector2(0.422f, 1.005f), true, false);
                _maraSignRect = sign.rectTransform;
                _maraSignRect.pivot = new Vector2(0.5f, 1.0f);
            }

            // Layer 3: Pink counter & recessed dark purple item tray foreground
            CreateArtImage(_customArtLayer, "MaraCounterFG", _artConfig.normalShopForeground, Vector2.zero, Vector2.one, false, false);

            // Layer 4: Mara the Jester shopkeeper (1 layer ABOVE counter, planted flush onto the pink surface; compensates for 3% bottom PNG padding)
            if (_artConfig.normalShopKeeper != null)
            {
                var keeper = CreateArtImage(_customArtLayer, "MaraShopkeeper", _artConfig.normalShopKeeper, new Vector2(0.500f, 0.504f), new Vector2(0.868f, 0.994f), false, false);
                _maraKeeperRect = keeper.rectTransform;
                _maraKeeperRect.pivot = new Vector2(0.5f, 0.0f);
                _maraBaseAnchorY = _maraKeeperRect.anchoredPosition.y;
            }

            // Layer 5: Interactive "Tips" jar resting flush on the pink counter (compensates for 25% bottom PNG padding)
            if (_artConfig.normalShopTipsJar != null)
            {
                var jarImg = CreateArtImage(_customArtLayer, "MaraTipsJar", _artConfig.normalShopTipsJar, new Vector2(0.856f, 0.475f), new Vector2(0.932f, 0.655f), false, true);
                _tipsJarRect = jarImg.rectTransform;
                var jarBtn = jarImg.gameObject.AddComponent<Button>();
                jarBtn.targetGraphic = jarImg;
                jarBtn.onClick.AddListener(OnMaraTipsJarClicked);
            }

            // Layer 6: Counter-Top HUD Strip + 4 Animatronic Tabs (left wall under sign, above pink counter)
            var hudStrip = new GameObject("MaraHudStrip", typeof(RectTransform));
            hudStrip.transform.SetParent(_customArtLayer, false);
            var hudRt = hudStrip.GetComponent<RectTransform>();
            hudRt.anchorMin = new Vector2(0.044f, 0.536f);
            hudRt.anchorMax = new Vector2(0.525f, 0.706f);
            hudRt.offsetMin = Vector2.zero;
            hudRt.offsetMax = Vector2.zero;

            var hudVlg = hudStrip.AddComponent<VerticalLayoutGroup>();
            hudVlg.spacing = 6f;
            hudVlg.childAlignment = TextAnchor.LowerLeft;
            hudVlg.childForceExpandWidth = true;
            hudVlg.childForceExpandHeight = false;

            _customCurrencyText = CreateShadowedText(hudStrip.transform, "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            _customCurrencyText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            _customFeedbackText = CreateShadowedText(hudStrip.transform, "", 16, new Color(0.98f, 0.92f, 0.70f), TextAnchor.MiddleLeft, FontStyle.Italic);
            _customFeedbackText.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // 4 Animatronic Shop Tabs (5 items per tab = 20 items total tonight)
            var tabRow = new GameObject("MaraAnimatronicTabs", typeof(RectTransform));
            tabRow.transform.SetParent(hudStrip.transform, false);
            var tabHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 10f;
            tabHlg.childForceExpandWidth = true;
            tabRow.AddComponent<LayoutElement>().preferredHeight = 40f;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedNormalShopTab == tabIdx);
                var tabBtn = TylerlandUIKit.CreateButton(
                    tabRow.transform,
                    ShopTabAnimLabels[t],
                    active ? new Color(0.76f, 0.56f, 0.36f, 0.98f) : new Color(0.30f, 0.18f, 0.42f, 0.92f),
                    () =>
                    {
                        if (_selectedNormalShopTab == tabIdx) return;
                        _selectedNormalShopTab = tabIdx;
                        AudioSettingsManager.PlayTestTone(false);
                        OpenSubView(HubSubView.NormalMarket);
                    },
                    38f, 16);
                if (active)
                {
                    TylerlandUIKit.AddBorder(tabBtn.gameObject, new Color(1f, 0.92f, 0.62f, 0.95f), 2f);
                }
            }

            // Layer 7: Recessed Dark Item Tray (4 columns x 2 rows)
            var tray = new GameObject("MaraTrayGrid", typeof(RectTransform));
            tray.transform.SetParent(_customArtLayer, false);
            var trayRt = tray.GetComponent<RectTransform>();
            trayRt.anchorMin = new Vector2(0.068f, 0.088f);
            trayRt.anchorMax = new Vector2(0.932f, 0.482f);
            trayRt.offsetMin = Vector2.zero;
            trayRt.offsetMax = Vector2.zero;

            int cash = RunManager.HasInstance ? RunManager.Instance.Money : 0;

            for (int i = 0; i < activeTabOffers.Count && i < ShopCatalog.NormalMarketOffersPerNight; i++)
            {
                var offer = activeTabOffers[i];
                bool bought = _purchasedOfferIds.Contains(offer.Id);
                bool canAfford = !bought && cash >= offer.Cost;

                // All Normal Market buttons default to lavender (_1) and highlight to tan (_0) on hover/select
                var cardBtn = CreateSpriteCardButton(tray.transform, "MaraOffer_" + offer.Id, _artConfig.shopButtonLavender, _artConfig.shopButtonTan, () =>
                {
                    if (bought || !RunManager.HasInstance) return;
                    if (!RunManager.Instance.SpendMoney(offer.Cost))
                    {
                        ShowFeedback($"Need ${offer.Cost} Salary for {offer.DisplayName}!", true);
                        return;
                    }
                    RunManager.Instance.AddUpgrade(offer.Id);
                    if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                    _purchasedOfferIds.Add(offer.Id);
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.NormalMarket);
                    ShowFeedback($"Purchased {offer.DisplayName}!");
                }, canAfford);

                ConfigureGridSlot(cardBtn.GetComponent<RectTransform>(), i);
                PopulateShopCardVisual(
                    cardBtn.transform,
                    $"{offer.AnimatronicLabel.ToUpper()} • {offer.Id.Replace("_", "-")}",
                    bought ? "<color=#86efac>✓ OWNED</color>" : (canAfford ? $"<color=#fef08a>${offer.Cost}</color>" : $"<color=#fca5a5>${offer.Cost}</color>"),
                    offer.DisplayName,
                    offer.Description);
            }

            // Slot 5 (Row 2, Col 2): Leave Mara's Shop & Start Next Night (same default lavender, tan on hover)
            var leaveBtn = CreateSpriteCardButton(tray.transform, "LeaveMaraShopBtn", _artConfig.shopButtonLavender, _artConfig.shopButtonTan, OnPrimaryFooterClicked, true);
            ConfigureGridSlot(leaveBtn.GetComponent<RectTransform>(), 5);
            PopulateShopCardVisual(
                leaveBtn.transform,
                "EXIT SHOP",
                $"<color=#86efac>NIGHT {completedNight + 1}</color>",
                "▶ LEAVE MARA'S SHOP",
                $"Begin Night {completedNight + 1} immediately.\n(Minigame & Soul Shop are locked this intermission.)");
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
            var ownedList = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.State.unlockedSoulItems : null;
            EnsureSoulOffersRolledForNight();
            _selectedSoulShopTab = Mathf.Clamp(_selectedSoulShopTab, 0, 3);
            var activeTabOffers = _rolledSoulOffersByTab[_selectedSoulShopTab];

            // Layer 1: Swirling pink/purple Soul Shop background (visible through cutout window)
            CreateArtImage(_customArtLayer, "SoulShopBG", _artConfig.soulShopBackground, Vector2.zero, Vector2.one, false, false);

            // Layer 2: Pixel-art "SOUL SHOP" header & cutout window foreground frame
            CreateArtImage(_customArtLayer, "SoulShopFG", _artConfig.soulShopForeground, Vector2.zero, Vector2.one, false, false);

            // Layer 3: 4 Animatronic Tabs cleanly aligned along the top inside edge of the Soul Shop cutout
            var tabRow = new GameObject("SoulAnimatronicTabs", typeof(RectTransform));
            tabRow.transform.SetParent(_customArtLayer, false);
            var tabRt = tabRow.GetComponent<RectTransform>();
            tabRt.anchorMin = new Vector2(0.069f, 0.474f);
            tabRt.anchorMax = new Vector2(0.931f, 0.512f);
            tabRt.offsetMin = Vector2.zero;
            tabRt.offsetMax = Vector2.zero;
            var tabHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 12f;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                bool active = (_selectedSoulShopTab == tabIdx);
                var tabBtn = TylerlandUIKit.CreateButton(
                    tabRow.transform,
                    $"{ShopTabAnimLabels[t]}",
                    active ? new Color(0.56f, 0.34f, 0.78f, 0.98f) : new Color(0.14f, 0.08f, 0.24f, 0.94f),
                    () =>
                    {
                        if (_selectedSoulShopTab == tabIdx) return;
                        _selectedSoulShopTab = tabIdx;
                        AudioSettingsManager.PlayTestTone(false);
                        OpenSubView(HubSubView.SoulShop);
                    },
                    36f, 16);
                if (active)
                {
                    TylerlandUIKit.AddBorder(tabBtn.gameObject, new Color(0.96f, 0.76f, 1f, 0.98f), 2f);
                }
            }

            // Layer 4: Cutout Window 4x2 Grid below the tab strip
            var grid = new GameObject("SoulShopGrid", typeof(RectTransform));
            grid.transform.SetParent(_customArtLayer, false);
            var gridRt = grid.GetComponent<RectTransform>();
            gridRt.anchorMin = new Vector2(0.069f, 0.094f);
            gridRt.anchorMax = new Vector2(0.931f, 0.464f);
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;

            int souls = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;
            int ownedCount = ShopCatalog.CountOwnedSoulShopItems(ownedList);

            if (activeTabOffers.Count == 0)
            {
                var emptyCard = CreateSpriteCardButton(grid.transform, "AllOwnedCard", _artConfig.shopButtonLavender, _artConfig.shopButtonLavender, null, false);
                ConfigureGridSlot(emptyCard.GetComponent<RectTransform>(), 0);
                PopulateShopCardVisual(emptyCard.transform, $"{ShopTabAnimLabels[_selectedSoulShopTab]} COMPLETE", "✦ 6/6", "ALL ITEMS OWNED", $"All 6 permanent {ShopTabAnimLabels[_selectedSoulShopTab]} Soul Shop upgrades are unlocked!");
            }
            else
            {
                for (int i = 0; i < activeTabOffers.Count && i < ShopCatalog.SoulShopOffersPerNight; i++)
                {
                    var offer = activeTabOffers[i];
                    bool bought = _purchasedOfferIds.Contains(offer.Id);
                    bool canAfford = !bought && souls >= offer.Cost;

                    // All Soul Shop buttons default to lavender (_1) and highlight to the diamond-bordered card (_2) on hover/select
                    var cardBtn = CreateSpriteCardButton(grid.transform, "SoulOffer_" + offer.Id, _artConfig.shopButtonLavender, _artConfig.shopButtonSoulDiamond, () =>
                    {
                        if (bought || !MetaProgressionManager.HasInstance) return;
                        if (!MetaProgressionManager.Instance.SpendSoulCoins(offer.Cost))
                        {
                            ShowFeedback($"Need ✦ {offer.Cost} Soul Coins for {offer.DisplayName}!", true);
                            return;
                        }
                        MetaProgressionManager.Instance.UnlockSoulItem(offer.Id);
                        if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ApplyUpgradesToAllDoors();
                        _purchasedOfferIds.Add(offer.Id);
                        AudioSettingsManager.PlayTestTone(false);
                        OpenSubView(HubSubView.SoulShop);
                        ShowFeedback($"Permanently unlocked {offer.DisplayName}!");
                    }, canAfford);

                    ConfigureGridSlot(cardBtn.GetComponent<RectTransform>(), i);
                    PopulateShopCardVisual(
                        cardBtn.transform,
                        $"{offer.AnimatronicLabel.ToUpper()} • PERMANENT",
                        bought ? "<color=#86efac>✓ OWNED</color>" : (canAfford ? $"<color=#f0abfc>✦ {offer.Cost}</color>" : $"<color=#fca5a5>✦ {offer.Cost}</color>"),
                        offer.DisplayName,
                        offer.Description);
                }
            }

            // Slot 3 (Row 1, Col 4): Soul Coin Wallet & Progress Info Card
            var walletImg = CreateArtImage(grid.transform, "SoulWalletCard", _artConfig.shopButtonLavender, Vector2.zero, Vector2.one, false, false);
            ConfigureGridSlot(walletImg.rectTransform, 3);
            var wVlg = walletImg.gameObject.AddComponent<VerticalLayoutGroup>();
            wVlg.padding = new RectOffset(22, 22, 16, 16);
            wVlg.spacing = 6f;
            wVlg.childForceExpandWidth = true;
            wVlg.childForceExpandHeight = false;

            CreateShadowedText(walletImg.transform, $"SOUL ARCHIVE  •  {ownedCount}/{ShopCatalog.SoulShopTotalCount} OWNED", 14, new Color(1f, 0.90f, 0.65f), TextAnchor.MiddleLeft, FontStyle.Bold);
            _customCurrencyText = CreateShadowedText(walletImg.transform, "", 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            CreateShadowedText(walletImg.transform, "3 permanent offers cycle nightly per animatronic tab (24 total).", 14, new Color(0.95f, 0.92f, 1f), TextAnchor.UpperLeft);
            _customFeedbackText = CreateShadowedText(walletImg.transform, "", 15, new Color(0.55f, 1f, 0.68f), TextAnchor.LowerLeft, FontStyle.Bold);
            _customFeedbackText.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Slot 4 (Row 2, Col 1): Leave Soul Shop & Start Next Night (Slots 5, 6, 7 stay open for the swirling pink backdrop!)
            var leaveSoul = CreateSpriteCardButton(grid.transform, "LeaveSoulShopBtn", _artConfig.shopButtonLavender, _artConfig.shopButtonSoulDiamond, OnPrimaryFooterClicked, true);
            ConfigureGridSlot(leaveSoul.GetComponent<RectTransform>(), 4);
            PopulateShopCardVisual(
                leaveSoul.transform,
                "EXIT SOUL SHOP",
                $"<color=#86efac>NIGHT {completedNight + 1}</color>",
                "▶ LEAVE SOUL SHOP",
                $"Begin Night {completedNight + 1} immediately.\n(Normal Market is locked this intermission.)");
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
        private void StartCharacterMinigame(int night)
        {
            _minigameNight = Mathf.Clamp(night, 1, 4);
            _minigameStep = 0;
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

        private static string GetMinigameHeader(int night)
        {
            switch (night)
            {
                case 1: return "🔧 MINIGAME 1 — SANDY'S REPAIR SHIFT";
                case 2: return "🩹 MINIGAME 2 — ORVILLE'S MEDICAL BAY";
                case 3: return "🚔 MINIGAME 3 — SHERIFF ERLE'S PATROL";
                default: return "🎤 MINIGAME 4 — TYLER'S STAGE SHOW";
            }
        }

        private void BuildCharacterMinigameView()
        {
            string weapon = GetWeaponForNightMinigame(_minigameNight);
            bool alreadyUnlocked = MetaProgressionManager.HasInstance && MetaProgressionManager.Instance.HasUnlockedSoulItem(weapon);

            // Retro CRT Stage Box
            var stage = TylerlandUIKit.CreatePanel(_contentContainer, "RetroStage", new Color(0.02f, 0.03f, 0.04f, 1f), false);
            TylerlandUIKit.AddBorder(stage.gameObject, _minigameStep >= 2 ? TylerlandUIKit.AccentCrimson : TylerlandUIKit.AccentGold, 2.5f);
            var vlg = stage.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(36, 36, 32, 32);
            vlg.spacing = 18f;
            vlg.childForceExpandWidth = true;
            stage.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            GetMinigameStepContent(_minigameNight, _minigameStep, out int totalSteps, out string sceneTitle, out string sceneDesc, out string actionLabel, out bool isHorrorBeat);

            TylerlandUIKit.CreateText(stage, $"STEP {_minigameStep + 1} / {totalSteps}   —   {sceneTitle}", 24, isHorrorBeat ? TylerlandUIKit.AccentCrimsonHover : TylerlandUIKit.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var body = TylerlandUIKit.CreateText(stage, sceneDesc, 21, isHorrorBeat ? new Color(1f, 0.72f, 0.72f) : TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter);
            body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TylerlandUIKit.CreateButton(stage, actionLabel, isHorrorBeat ? TylerlandUIKit.AccentCrimson : TylerlandUIKit.AccentEmerald, () =>
            {
                AudioSettingsManager.PlayTestTone(isHorrorBeat);
                _minigameStep++;
                if (_minigameStep >= totalSteps)
                {
                    CompleteCharacterMinigame(_minigameNight);
                }
                else
                {
                    OpenSubView(HubSubView.CharacterMinigame);
                }
            }, 60f, 22);

            // GDD p.29: Minigames do not have to be replayed on later runs if weapon is already unlocked
            if (alreadyUnlocked)
            {
                TylerlandUIKit.CreateButton(_contentContainer, $"⏭ SKIP REPLAY ({weapon} ALREADY UNLOCKED) → SOUL SHOP", TylerlandUIKit.BtnNeutral, () =>
                {
                    OpenSubView(HubSubView.SoulShop);
                }, 46f, 18);
            }
        }

        private static void GetMinigameStepContent(int night, int step, out int totalSteps, out string title, out string desc, out string btn, out bool isHorror)
        {
            isHorror = false;
            if (night == 1) // Sandy: 4 repair tasks
            {
                totalSteps = 4;
                switch (step)
                {
                    case 0:
                        title = "REPAIR TASK 1: BROKEN CHAIR";
                        desc = "A wooden dining chair in the family steakhouse has a loose leg.\nSandy inspects the joint cheerfully with his wrench.";
                        btn = "🔧 REPAIR CHAIR";
                        return;
                    case 1:
                        title = "REPAIR TASK 2: WOBBLY TABLE";
                        desc = "A booth table near the stage needs its brackets tightened.\nEverything fits together like building blocks.";
                        btn = "🔧 REPAIR TABLE";
                        return;
                    case 2:
                        title = "REPAIR TASK 3: BACKSTAGE DOOR";
                        desc = "The maintenance hinge squeaks slightly.\nSandy unscrews, realigns, and bolts the frame back together.";
                        btn = "🔧 REPAIR DOOR";
                        return;
                    default:
                        isHorror = true;
                        title = "REPAIR TASK 4: 'DEFECTIVE PART'";
                        desc = "A staff member stands near the workbench. Sandy's optical feed glitches red around their arm.\n\n<b>\"His arm is too defective. I need to remove it and put it back properly!\"</b>";
                        btn = "⚠ COMPLETE SEQUENCE";
                        return;
                }
            }
            if (night == 2) // Orville: 3 injured children
            {
                totalSteps = 3;
                switch (step)
                {
                    case 0:
                        title = "PATIENT 1: SCRAPED KNEE";
                        desc = "Orville kneels beside the first child with a bandage.\nA faint scent of blood registers in his sensors — a brief visual glitch ripples across the screen.";
                        btn = "🩹 APPLY BANDAGE";
                        return;
                    case 1:
                        isHorror = true;
                        title = "PATIENT 2: 'BRRR, BRRR'";
                        desc = "Orville wraps the second child's hand. Static interference intensifies.\nA low mechanical vibration — <i>\"brrr, brrr\"</i> — shakes his jaw assembly.";
                        btn = "🩹 APPLY BANDAGE";
                        return;
                    default:
                        isHorror = true;
                        title = "PATIENT 3: CARE PROTOCOL COLLAPSE";
                        desc = "The third child cries near the first-aid table. Orville's corrupted care system flags the patient itself as the injury.\n\n<b>He loses control and lunges at the child's head.</b>";
                        btn = "⚠ COMPLETE SEQUENCE";
                        return;
                }
            }
            if (night == 3) // Erle: 3 police-car pursuits
            {
                totalSteps = 3;
                switch (step)
                {
                    case 0:
                        title = "PURSUIT 1: PATROL ROUTINE";
                        desc = "Sheriff Erle flashes his siren across the arcade floor and intercepts a fleeing 'suspect'.\n\"Howdy, partner! Justice served!\"";
                        btn = "🚔 APPREHEND SUSPECT";
                        return;
                    case 1:
                        title = "PURSUIT 2: SECOND APPREHENSION";
                        desc = "Erle corners another figure near the western archway.\nHis identity scanner flashes green-red, logging another 'criminal caught.'";
                        btn = "🚔 APPREHEND SUSPECT";
                        return;
                    default:
                        isHorror = true;
                        title = "PURSUIT 3: SCANNER BREAKDOWN";
                        desc = "Erle celebrates catching the third suspect — then the retro overlay cracks away.\n\n<b>There were no criminals. He has run people over.</b>";
                        btn = "⚠ COMPLETE SEQUENCE";
                        return;
                }
            }

            // Night 4: Tyler — 3 stage entrances
            totalSteps = 3;
            switch (step)
            {
                case 0:
                    title = "STAGE ENTRANCE 1: OPENING NUMBER";
                    desc = "The crimson curtains part. Tyler the Lion steps into the spotlight to cheers and music.";
                    btn = "🎤 ENTER STAGE";
                    return;
                case 1:
                    title = "STAGE ENTRANCE 2: ENCORE";
                    desc = "The cheerful Tylerland melody plays again. Tyler takes center stage, smiling down at the crowd.";
                    btn = "🎤 ENTER STAGE";
                    return;
                default:
                    isHorror = true;
                    title = "STAGE ENTRANCE 3: 'GREAT SHOW!'";
                    desc = "The curtains tear open. Tyler emerges bloodstained, looks down at the motionless bodies before the stage, and roars mockingly.\n\n<b><size=30>GREAT SHOW!</size></b>";
                    btn = "⚠ COMPLETE SEQUENCE";
                    return;
            }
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
            for (int i = 0; i < 4; i++) _createVisited[i] = false;
            _createDialoguePhase = false;
            _createDialogueLine = 0;
            OpenSubView(HubSubView.CreateMinigame);
        }

        private static readonly string[] CreateDialogueLines =
        {
            "\"WE ARE THE ONE.\"",
            "\"WE ARE TOGETHER.\"",
            "\"WE ARE PERCY.\"",
            "\"PERCIVAL SUMMERS.\""
        };

        private void BuildCreateMinigameView()
        {
            var stage = TylerlandUIKit.CreatePanel(_contentContainer, "CreateStage", new Color(0.02f, 0.01f, 0.03f, 1f), false);
            TylerlandUIKit.AddBorder(stage.gameObject, TylerlandUIKit.AccentCrimson, 2.5f);
            var vlg = stage.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(32, 32, 26, 26);
            vlg.spacing = 16f;
            vlg.childForceExpandWidth = true;
            stage.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            if (_createDialoguePhase)
            {
                TylerlandUIKit.CreateText(stage, "THE FOUR ANIMATRONICS EMERGE FROM THEIR DOORS AND FACE VESSEL.", 20, TylerlandUIKit.TextMuted, TextAnchor.MiddleCenter, FontStyle.Italic);

                string lines = "";
                for (int i = 0; i <= _createDialogueLine && i < CreateDialogueLines.Length; i++)
                {
                    lines += (i > 0 ? "\n\n" : "") + $"<size=30><b>{CreateDialogueLines[i]}</b></size>";
                }
                var dlg = TylerlandUIKit.CreateText(stage, lines, 28, TylerlandUIKit.AccentCrimsonHover, TextAnchor.MiddleCenter, FontStyle.Bold);
                dlg.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

                bool isLast = _createDialogueLine >= CreateDialogueLines.Length - 1;
                TylerlandUIKit.CreateButton(stage, isLast ? "⚔ BEGIN NIGHT 6 — VESSEL" : "CONTINUE...", TylerlandUIKit.AccentCrimson, () =>
                {
                    AudioSettingsManager.PlayTestTone(true);
                    if (!isLast)
                    {
                        _createDialogueLine++;
                        OpenSubView(HubSubView.CreateMinigame);
                    }
                    else
                    {
                        if (RunManager.HasInstance) RunManager.Instance.State.hasCompletedCreateSequence = true;
                        if (MetaProgressionManager.HasInstance)
                        {
                            MetaProgressionManager.Instance.UnlockLoreFlag("CODEX_VESSEL_REVEAL");
                            MetaProgressionManager.Instance.SaveToDisk();
                        }
                        // No newspaper clipping after CREATE; Night 6 begins directly
                        if (RunManager.HasInstance) RunManager.Instance.AdvanceToNextNight();
                    }
                }, 58f, 22);
                return;
            }

            bool allDone = _createVisited[0] && _createVisited[1] && _createVisited[2] && _createVisited[3];
            TylerlandUIKit.CreateText(stage,
                allDone
                    ? "All four CREATE interactions complete. Return to the center of underground Tylerland."
                    : "Vessel stands at the center of underground Tylerland. Complete the four directional CREATE interactions:",
                20, TylerlandUIKit.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            var grid = new GameObject("CreateDirections", typeof(RectTransform));
            grid.transform.SetParent(stage, false);
            var hlg = grid.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childForceExpandWidth = true;
            grid.AddComponent<LayoutElement>().flexibleHeight = 1f;

            string[] dirNames = { "REAR: CREATE SANDY", "RIGHT: CREATE ORVILLE", "LEFT: CREATE ERLE", "CENTER: CREATE TYLER" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                bool done = _createVisited[idx];
                var btn = TylerlandUIKit.CreateButton(grid.transform, done ? $"✓ {dirNames[i]}" : dirNames[i], done ? TylerlandUIKit.AccentEmerald : TylerlandUIKit.AccentPurple, () =>
                {
                    _createVisited[idx] = true;
                    AudioSettingsManager.PlayTestTone(false);
                    OpenSubView(HubSubView.CreateMinigame);
                }, 90f, 18);
                btn.interactable = !done;
            }

            if (allDone)
            {
                TylerlandUIKit.CreateButton(stage, "◈ RETURN TO CENTER", TylerlandUIKit.AccentCrimson, () =>
                {
                    _createDialoguePhase = true;
                    _createDialogueLine = 0;
                    OpenSubView(HubSubView.CreateMinigame);
                }, 58f, 22);
            }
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
        private void BuildCodexView()
        {
            var list = new GameObject("CodexList", typeof(RectTransform));
            list.transform.SetParent(_contentContainer, false);
            var vlg = list.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childForceExpandWidth = true;
            list.AddComponent<LayoutElement>().flexibleHeight = 1f;

            for (int i = 0; i < ShopCatalog.CodexEntries.Length; i++)
            {
                var entry = ShopCatalog.CodexEntries[i];
                bool unlocked = MetaProgressionManager.HasInstance && MetaProgressionManager.Instance.State.unlockedLoreFlags.Contains(entry.Id);

                var card = TylerlandUIKit.CreatePanel(list.transform, "Codex_" + entry.Id, TylerlandUIKit.CardBg, false);
                TylerlandUIKit.AddBorder(card.gameObject, unlocked ? TylerlandUIKit.AccentGold : TylerlandUIKit.BorderSubtle, 1.2f);
                var cvlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
                cvlg.padding = new RectOffset(16, 16, 8, 8);
                cvlg.spacing = 4f;

                TylerlandUIKit.CreateText(card, unlocked ? $"★ {entry.Title}  —  <size=14><color=#94a3b8>{entry.Subtitle}</color></size>" : $"🔒 [LOCKED]  {entry.Subtitle}", 17, unlocked ? TylerlandUIKit.AccentGold : TylerlandUIKit.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (unlocked)
                {
                    TylerlandUIKit.CreateText(card, entry.Body, 14, TylerlandUIKit.TextPrimary, TextAnchor.UpperLeft);
                }
            }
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
