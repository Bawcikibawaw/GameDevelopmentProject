using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;
using Tylerland.Config;
using Tylerland.Animatronics;

namespace Tylerland.Office
{
    /// <summary>
    /// Section 7.4 & GDD Section 4: Office Diegetic HUD, Directional Threat Pointers & Diagnostics.
    /// Draws the on-screen shift stats:
    /// - Night & Clock display
    /// - 4 Door Energy, Durability & Live Animatronic Location Pointers
    /// - On-screen Directional Arrow Pointers (Left/Top/Right/Bottom) & Reaction Time Countdown Bars whenever an animatronic leaves its room for a door
    /// - Special Counter-Weapons status ('Q': Electric Gun, Shotgun, Harpoon, Spiked Mace)
    /// - Monitor status & Subtitles for phone calls
    /// </summary>
    public class OfficeHUD : MonoBehaviour
    {
        [Header("HUD Visibility")]
        [SerializeField] private bool _showHUD = true;
        [Tooltip("If false (GDD default), hides animatronic room stages from the office HUD so players must observe via cameras.")]
        [SerializeField] private bool _showStageHintsOnHud = false;

        [Header("Performance Diagnostics")]
        [SerializeField] private bool _showFpsCounter = true;
        private float _fpsAccumulator = 0f;
        private int _fpsFrameCount = 0;
        private float _fpsTimeLeft = 0.35f;
        private float _currentFps = 60f;
        private string _cachedFpsLabel = "60 FPS (16.7ms)";

        // Cached static lookup arrays & GUIStyles (eliminates per-frame OnGUI allocations)
        private static readonly string[] DoorLabels =
        {
            "1. Left (Erle)",
            "2. Center (Tyler)",
            "3. Right (Orville)",
            "4. Rear (Sandy)"
        };
        private static readonly string[] AnimIds = { "erle", "tyler", "orville", "sandy" };
        private static readonly string[,] WeaponTable =
        {
            { "Electric Gun", "Left (Erle)",    "erle" },
            { "Shotgun",      "Center (Tyler)", "tyler" },
            { "Harpoon",      "Right (Orville)","orville" },
            { "Spiked Mace",  "Rear (Sandy)",   "sandy" }
        };

        private GUIStyle _fpsStyle;
        private GUIStyle _timeStyle;
        private GUIStyle _timeShadowStyle;
        private GUIStyle _nightStyle;
        private GUIStyle _msgStyle;
        private GUIStyle _warnStyle;
        private GUIStyle _edgeStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _subStyle;
        private GUIStyle _compStyle;
        private GUIStyle _menuTitleStyle;
        private GUIStyle _menuSubStyle;
        private GUIStyle _menuStatStyle;
        private GUIStyle _menuHintStyle;
        private GUIStyle _doorRowStyle;
        private GUIStyle _panelHeaderStyle;
        private GUIStyle _transparentGrayBtnStyle;
        private GUIStyle _transparentGrayBoxStyle;
        private GUIStyle _tabletTabBtnStyle;

        // Openable / Closeable Slide-Out Left Office Status Tablet (click side tab or press Z / I)
        private ShopUIArtConfig _artConfig;
        private bool _isStatusTabletOpen = false;
        private float _panelSlideT = 0f;
        private GameState _lastObservedHudState = GameState.Boot;

        private static Texture2D _grayBtnNormalTex;
        private static Texture2D _grayBtnHoverTex;
        private static Texture2D _grayBtnActiveTex;
        private static Texture2D _grayBoxTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticHudTextures()
        {
            _grayBtnNormalTex = null;
            _grayBtnHoverTex = null;
            _grayBtnActiveTex = null;
            _grayBoxTex = null;
        }

        // Exact pixel-measured UV crop for office.panel.front.png & office.panel.back.png (575x512 -> visible 0..495, y=53..400)
        private static readonly Rect OfficePanelCropUv = new Rect(0f, 112f / 512f, 495f / 575f, 347f / 512f);

        private static Texture2D MakeSolidTex(Color col)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, col);
            t.Apply(false, true);
            return t;
        }

        private void EnsureGuiStyles()
        {
            if (_fpsStyle != null) return;
            if (_artConfig == null) _artConfig = ShopUIArtConfig.LoadOrResolve();

            if (_grayBtnNormalTex == null) _grayBtnNormalTex = MakeSolidTex(new Color(0.18f, 0.19f, 0.21f, 0.58f));
            if (_grayBtnHoverTex == null)  _grayBtnHoverTex  = MakeSolidTex(new Color(0.28f, 0.29f, 0.32f, 0.74f));
            if (_grayBtnActiveTex == null) _grayBtnActiveTex = MakeSolidTex(new Color(0.12f, 0.13f, 0.15f, 0.80f));
            if (_grayBoxTex == null)       _grayBoxTex       = MakeSolidTex(new Color(0.10f, 0.11f, 0.13f, 0.48f));

            _fpsStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            _fpsStyle.normal.textColor = Color.white;

            // Bigger, bold top-right FNAF clock ("bigger" annotation in reference)
            _timeStyle = new GUIStyle(GUI.skin.label) { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _timeStyle.normal.textColor = Color.white;

            _timeShadowStyle = new GUIStyle(_timeStyle);
            _timeShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

            _nightStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, richText = true };
            _nightStyle.normal.textColor = new Color(0.82f, 0.84f, 0.88f);

            _doorRowStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft, richText = true, wordWrap = false };
            _doorRowStyle.normal.textColor = new Color(0.92f, 0.94f, 0.92f);

            _panelHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            _panelHeaderStyle.normal.textColor = new Color(0.95f, 0.92f, 0.62f);

            // Sleek transparent gray action buttons with crisp text (replaces all gradient/colored buttons)
            _transparentGrayBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                padding = new RectOffset(10, 10, 6, 6)
            };
            _transparentGrayBtnStyle.normal.background = _grayBtnNormalTex;
            _transparentGrayBtnStyle.hover.background = _grayBtnHoverTex;
            _transparentGrayBtnStyle.active.background = _grayBtnActiveTex;
            _transparentGrayBtnStyle.focused.background = _grayBtnNormalTex;
            _transparentGrayBtnStyle.normal.textColor = new Color(0.93f, 0.93f, 0.95f, 0.96f);
            _transparentGrayBtnStyle.hover.textColor = Color.white;
            _transparentGrayBtnStyle.active.textColor = new Color(0.82f, 0.82f, 0.86f, 1f);

            _transparentGrayBoxStyle = new GUIStyle(GUI.skin.box);
            _transparentGrayBoxStyle.normal.background = _grayBoxTex;

            _tabletTabBtnStyle = new GUIStyle(_transparentGrayBtnStyle)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                padding = new RectOffset(2, 2, 4, 4)
            };

            _msgStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _msgStyle.normal.textColor = new Color(0.4f, 1f, 0.55f);

            _warnStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            _warnStyle.normal.textColor = Color.white;

            _edgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _edgeStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);

            _centerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, richText = true };
            _centerStyle.normal.textColor = Color.white;

            _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _subStyle.normal.textColor = Color.yellow;

            _compStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, richText = true };
            _compStyle.normal.textColor = Color.white;

            _menuTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _menuTitleStyle.normal.textColor = new Color(0.95f, 0.25f, 0.25f);

            _menuSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
            _menuSubStyle.normal.textColor = new Color(0.7f, 0.7f, 0.8f);

            _menuStatStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, richText = true };
            _menuStatStyle.normal.textColor = Color.yellow;

            _menuHintStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _menuHintStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f);
        }

        private void OnGUI()
        {
            if (!_showHUD) return;
            EnsureGuiStyles();

            int screenW = Screen.width;
            int screenH = Screen.height;

            var state = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;

            // Dedicated UGUI Pause Menu & Between-Nights Hub handle Pause, NightEnd, Choice, Shop, Minigame, Dead, Victory
            if (state == GameState.Menu || state == GameState.Boot)
            {
                if (_showFpsCounter && AudioSettingsManager.ShowFpsCounter) DrawFpsCounter();
                if (!Application.CanStreamedLevelBeLoaded("MainMenu"))
                {
                    DrawMainMenuScreen(screenW, screenH);
                }
                return;
            }

            if (state != GameState.NightActive)
            {
                if (_showFpsCounter && AudioSettingsManager.ShowFpsCounter) DrawFpsCounter();
                return;
            }

            // Hide Office HUD during Pause or Jumpscare so IMGUI buttons never overlap jumpscare or menus
            if ((GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused) ||
                (JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying))
            {
                if (_showFpsCounter && AudioSettingsManager.ShowFpsCounter) DrawFpsCounter();
                return;
            }

            // 0. TOP LEFT: Performance Diagnostics (FPS Counter — controlled by Settings)
            if (_showFpsCounter && AudioSettingsManager.ShowFpsCounter)
            {
                DrawFpsCounter();
            }

            // 0.5. MASK VISOR OVERLAY (when Central Desk Mask is equipped — 30 Nov GDD)
            DrawMaskVisorOverlay(screenW, screenH);

            // 1. TOP RIGHT: Bigger Night & Shift Clock Display
            DrawClockWidget(screenW);

            // 2. SLIDING LEFT OFFICE MONITOR PANEL (Battery + 4 Door Durabilities + 4 Weapon Icons)
            DrawSlidingOfficeStatusPanel(screenW, screenH);

            // 3. BOTTOM CENTER: Compass / Location (Central Desk vs Station) & Controls
            DrawViewCompassWidget(screenW, screenH);

            // 5. DIRECTIONAL THREAT POINTERS & SPOKEN CUE / DEFENSE PROGRESS BANNERS
            DrawDirectionalThreatPointers(screenW, screenH);
            DrawSpokenCueAndDefenseProgressBanner(screenW, screenH);

            // 6. TOP CENTER: Subtitles (if phone call is active)
            DrawSubtitlesWidget(screenW);

            // 7. HUB-AND-STATION INTERACTIVE MOUSE CONTROLS (Station Travel, Mask, Local Monitor, Door/Flashlight)
            DrawDoorAndComputerMouseControls(screenW, screenH);

            // 8. BOSS HUD (Night 6 Vessel / Night 7 True Vessel)
            DrawBossEncounterBanner(screenW);

            // 9. BRIGHTNESS OVERLAY (wires AudioSettingsManager.Brightness live!)
            DrawBrightnessOverlay(screenW, screenH);
        }

        private static void DrawBrightnessOverlay(int screenW, int screenH)
        {
            float b = AudioSettingsManager.Brightness;
            if (Mathf.Abs(b - 1f) < 0.01f) return;

            if (b < 1f)
            {
                // Darken screen smoothly (0.7 -> 0.45 black alpha)
                float alpha = Mathf.Clamp01((1f - b) * 1.5f);
                GUI.color = new Color(0f, 0f, 0f, alpha);
                GUI.DrawTexture(new Rect(0, 0, screenW, screenH), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            else
            {
                // Subtle gamma lift veil (1.3 -> 0.14 white alpha)
                float alpha = Mathf.Clamp01((b - 1f) * 0.45f);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(0, 0, screenW, screenH), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        private void DrawBossEncounterBanner(int screenW)
        {
            if (!BossController.HasInstance || !BossController.Instance.IsBossActive) return;
            var boss = BossController.Instance;

            float w = 520f;
            float h = 58f;
            Rect r = new Rect((screenW - w) * 0.5f, 16f, w, h);
            GUI.color = new Color(0.18f, 0.03f, 0.08f, 0.94f);
            GUI.Box(r, "");
            GUI.color = Color.white;

            if (boss.IsNight6VesselActive)
            {
                GUI.Label(r,
                    $"<b><color=#ff66aa>NIGHT 6: VESSEL</color></b>  |  Parts Removed: <color=#ffd700><b>{boss.VesselComponentsRemovedCount}/4</b></color>\n" +
                    $"Mimicking: <color=#38bdf8>{boss.ActiveMimicLabel}</color>  •  Counter: <color=#4ade80>{boss.ActiveMimicRequiredWeapon}</color> [Q]  (Mask Disabled)",
                    _warnStyle);
            }
            else if (boss.IsNight7TrueVesselActive)
            {
                float stag = boss.TrueVesselStaggerNormalized;
                GUI.Label(new Rect(r.x, r.y + 4, r.width, 36),
                    $"<b><color=#ffd700>NIGHT 7: TRUE VESSEL</color></b>  |  Critical Hits: <color=#4ade80><b>{boss.TrueVesselCriticalHits}/4</b></color>  |  Stagger: <b>{Mathf.RoundToInt(stag * 100f)}%</b>",
                    _warnStyle);
                Rect bg = new Rect(r.x + 20, r.y + 42, r.width - 40, 8);
                GUI.color = new Color(0.12f, 0.12f, 0.16f, 1f);
                GUI.DrawTexture(bg, Texture2D.whiteTexture);
                GUI.color = boss.HitLandedThisHour ? Color.green : Color.Lerp(Color.yellow, Color.red, stag);
                GUI.DrawTexture(new Rect(bg.x, bg.y, bg.width * (boss.HitLandedThisHour ? 1f : stag), bg.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        private void UpdateFpsCounter()
        {
            float dt = Time.unscaledDeltaTime;
            _fpsTimeLeft -= dt;
            _fpsAccumulator += dt > 0f ? (1f / dt) : 0f;
            _fpsFrameCount++;

            if (_fpsTimeLeft <= 0f)
            {
                _currentFps = _fpsFrameCount > 0 ? (_fpsAccumulator / _fpsFrameCount) : 0f;
                _fpsAccumulator = 0f;
                _fpsFrameCount = 0;
                _fpsTimeLeft = 0.30f;

                string hex = _currentFps >= 55f ? "4DFF66" : (_currentFps >= 30f ? "FFE633" : "FF4D4D");
                float ms = _currentFps > 0.01f ? (1000f / _currentFps) : 0f;
                _cachedFpsLabel = $"<b><color=#{hex}>{_currentFps:F0} FPS</color></b> <size=10><color=#888888>({ms:F1}ms)</color></size>";
            }
        }

        /// <summary>
        /// Top-Left live FPS counter with color coding and frame render time.
        /// </summary>
        private void DrawFpsCounter()
        {
            Rect rect = new Rect(20, 20, 115, 32);
            GUI.color = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            GUI.Box(rect, "");
            GUI.color = Color.white;
            GUI.Label(rect, _cachedFpsLabel, _fpsStyle);
        }

        private void DrawClockWidget(int screenW)
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 1.35f);
            _timeStyle.fontSize = Mathf.RoundToInt(54f * scale);
            _timeShadowStyle.fontSize = _timeStyle.fontSize;
            _nightStyle.fontSize = Mathf.RoundToInt(20f * scale);

            float w = 360f * scale;
            float h = 104f * scale;
            float x = screenW - w - 26f * scale;
            float y = 14f * scale;

            int night = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
            string time = NightClock.HasInstance ? NightClock.Instance.GetDisplayTimeString() : "12 AM";

            bool allNightmares = RunManager.HasInstance && RunManager.Instance.State.AllFourNightmaresActive;
            string nightLabel = allNightmares
                ? "<color=#ff44aa>★ ALL 4 NIGHTMARES</color>"
                : $"<color=#c8ccd4>NIGHT {night}</color>";

            Rect timeRect = new Rect(x, y, w, 66f * scale);
            GUI.Label(new Rect(timeRect.x + 2f, timeRect.y + 2f, timeRect.width, timeRect.height), time, _timeShadowStyle);
            GUI.Label(timeRect, time, _timeStyle);

            Rect nightRect = new Rect(x, y + 60f * scale, w - 4f, 34f * scale);
            GUI.Label(nightRect, nightLabel, _nightStyle);
        }

        private void ToggleStatusTablet()
        {
            _isStatusTabletOpen = !_isStatusTabletOpen;
            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetFlashlightClickClip(_isStatusTabletOpen), 0.45f);
        }

        /// <summary>
        /// Draws the openable / closeable Office Status Tablet on the left edge (office.panel.back + office.panel.front + office.panel.icons).
        /// Operates like a physical side-mounted security tablet: click the pull-tab handle or press [Z] / [I] to smoothly slide open/closed.
        /// Displays: 1. Flashlight Battery bar, 2. All 4 Door Durability rows, 3. Active Tools, 4. Weapon Icons (bright green = ready, dark = used).
        /// </summary>
        private void DrawSlidingOfficeStatusPanel(int screenW, int screenH)
        {
            // Hide status tablet cleanly while the local security camera monitor is raised
            bool isCameraMonitorUp = (PlayerViewController.HasInstance && PlayerViewController.Instance.IsMonitorOpen)
                || (CameraMonitorSystem.HasInstance && (CameraMonitorSystem.Instance.IsMonitorRaised || CameraMonitorSystem.Instance.AnimProgress > 0.05f));
            if (isCameraMonitorUp) return;

            if (_artConfig == null) _artConfig = ShopUIArtConfig.LoadOrResolve();

            float scale = Mathf.Clamp(screenH / 1080f, 0.70f, 1.25f);
            float panelW = Mathf.Round(476f * scale);
            float panelH = Mathf.Round(panelW * (347f / 495f)); // Exact aspect of cropped bezel
            float panelY = Mathf.Round(screenH * 0.165f);

            float easedT = Mathf.SmoothStep(0f, 1f, _panelSlideT);
            float panelX = Mathf.Lerp(-panelW, 0f, easedT);
            Rect panelRect = new Rect(panelX, panelY, panelW, panelH);

            // Draw monitor body & interior only while visible (> 0.1% extended)
            if (_panelSlideT > 0.001f)
            {
                // Layer 1: Dark monitor backing (office.panel.back.png)
                if (_artConfig != null && _artConfig.officePanelBack != null && _artConfig.officePanelBack.texture != null)
                {
                    GUI.DrawTextureWithTexCoords(panelRect, _artConfig.officePanelBack.texture, OfficePanelCropUv, true);
                }
                else
                {
                    GUI.Box(panelRect, "", _transparentGrayBoxStyle);
                }

                // Inner screen cutout strictly matching office.panel.front.png transparent window (x=8.7%..95.4%, y=7.8%..91.4%)
                Rect inner = new Rect(
                    panelRect.x + panelW * 0.095f,
                    panelRect.y + panelH * 0.088f,
                    panelW * 0.850f,
                    panelH * 0.818f);

                // 1. TOP: Flashlight Battery header + golden bar
                float cursorY = inner.y + 8f * scale;
                if (PlayerViewController.HasInstance)
                {
                    var view = PlayerViewController.Instance;
                    float battPct = view.FlashlightBatteryPercent;
                    float battNorm = view.FlashlightBatteryNormalized;

                    _panelHeaderStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(13f * scale));
                    string stateTag = view.IsFlashlightDepleted
                        ? "<color=#ff4444>DEPLETED</color>"
                        : (view.IsFlashlightOn ? "<color=#fde047>[ON]</color>" : "<color=#9ca3af>[OFF]</color>");

                    GUI.Label(new Rect(inner.x, cursorY, inner.width, 20f * scale),
                        $"FLASHLIGHT BATTERY: {battPct:F0}%  {stateTag}", _panelHeaderStyle);
                    cursorY += 22f * scale;

                    Rect barBg = new Rect(inner.x + 8f * scale, cursorY, inner.width - 16f * scale, 11f * scale);
                    GUI.color = new Color(0.14f, 0.14f, 0.16f, 1f);
                    GUI.DrawTexture(barBg, Texture2D.whiteTexture);
                    GUI.color = battNorm > 0.5f
                        ? new Color(0.88f, 0.85f, 0.44f, 1f)
                        : (battNorm > 0.2f ? new Color(0.95f, 0.58f, 0.18f, 1f) : new Color(0.92f, 0.24f, 0.24f, 1f));
                    GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * battNorm, barBg.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    cursorY += 24f * scale;
                }

                // 2. MIDDLE: 4 Door Durability rows (richText enabled!)
                _doorRowStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(13f * scale));
                float rowH = 22f * scale;
                for (int i = 0; i < 4; i++)
                {
                    var door = DoorSystemManager.HasInstance ? DoorSystemManager.Instance.GetDoor(i) : null;
                    string line;
                    if (door != null)
                    {
                        float duraPct = door.DurabilityNormalized * 100f;
                        string state = door.IsBroken
                            ? "<color=#f87171>[BROKEN]</color>"
                            : (door.IsClosed ? "<color=#fde047>[CLOSED]</color>" : "<color=#9ca3af>[OPEN]</color>");
                        string colorHex = duraPct > 50f ? "4ADE80" : (duraPct > 20f ? "FACC15" : "F87171");
                        string labelColorHex = door.IsClosed ? "FDE047" : (door.IsBroken ? "F87171" : "4ADE80");
                        line = $"<color=#{labelColorHex}><b>{DoorLabels[i]}</b></color> {state} <color=#{colorHex}>Durability: {duraPct:F0}% ({door.RemainingDurabilityBars}/{door.MaxDurabilityBars} bars)</color>";
                    }
                    else
                    {
                        line = $"<b>{DoorLabels[i]}</b> - Ready";
                    }

                    GUI.Label(new Rect(inner.x + 8f * scale, cursorY, inner.width - 14f * scale, rowH), line, _doorRowStyle);
                    cursorY += rowH;
                }

                // Compact Baton / Late Repair Kit line if active
                string tools = "";
                if (RunManager.HasInstance && RunManager.Instance.HasElectricBaton)
                {
                    tools += "<color=#38bdf8>[Baton Ready]</color>  ";
                }
                if (RunManager.HasInstance && RunManager.Instance.HasAvailableLateRepairKit)
                {
                    bool after3Am = NightClock.HasInstance && NightClock.Instance.CurrentHourProgress >= 3.0f;
                    tools += after3Am
                        ? "<color=#4ade80>[Repair Kit READY: R]</color>"
                        : "<color=#9ca3af>[Repair Kit @ 3 AM]</color>";
                }
                if (!string.IsNullOrEmpty(tools))
                {
                    GUI.Label(new Rect(inner.x + 8f * scale, cursorY, inner.width - 14f * scale, 18f * scale), tools, _doorRowStyle);
                }

                // 3. BOTTOM: 4 Weapon Silhouette Icons (office.panel.icons.png — bright green = not used, dark/faded = used!)
                float iconRowH = 44f * scale;
                Rect iconRowRect = new Rect(inner.x + 12f * scale, inner.yMax - iconRowH - 6f * scale, inner.width - 24f * scale, iconRowH);
                if (BossController.HasInstance && BossController.Instance.IsNight7TrueVesselActive)
                {
                    var boss = BossController.Instance;
                    string readyTag = boss.IsSoulBreakerReady
                        ? "<color=#4ade80><b>[READY — Q]</b></color>"
                        : $"<color=#facc15>[{boss.SoulBreakerCooldownRemaining:F1}s]</color>";
                    GUI.Label(iconRowRect, $"<color=#ffd700><b>★ SOUL BREAKER</b></color> {readyTag}  •  HITS: <b>{boss.TrueVesselCriticalHits}/4</b>", _panelHeaderStyle);
                }
                else
                {
                    DrawPanelWeaponIcons(iconRowRect);
                }

                // Layer 3: Textured monitor bezel frame (office.panel.front.png) drawn ON TOP of the screen
                if (_artConfig != null && _artConfig.officePanelFront != null && _artConfig.officePanelFront.texture != null)
                {
                    GUI.DrawTextureWithTexCoords(panelRect, _artConfig.officePanelFront.texture, OfficePanelCropUv, true);
                }
            }

            // Attached Rear-Tablet Pull-Tab Handle (always anchored to the right edge of the sliding tablet)
            float tabW = Mathf.Round(56f * scale);
            float tabH = Mathf.Round(86f * scale);
            float tabX = Mathf.Max(0f, panelX + panelW - Mathf.Round(2f * scale));
            float tabY = panelY + (panelH - tabH) * 0.5f;
            Rect tabRect = new Rect(tabX, tabY, tabW, tabH);

            _tabletTabBtnStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(13f * scale));
            string tabLabel = _isStatusTabletOpen
                ? "◂\n<size=10>CLOSE</size>\n<size=10><color=#9ca3af>[Z]</color></size>"
                : "▸\n<size=10>STATUS</size>\n<size=10><color=#fde047>[Z]</color></size>";

            if (GUI.Button(tabRect, tabLabel, _tabletTabBtnStyle))
            {
                ToggleStatusTablet();
            }

            // Crisp metallic rim accent on the pull-tab outer edge so it reads clearly even in dark rooms
            GUI.color = _isStatusTabletOpen
                ? new Color(0.65f, 0.68f, 0.72f, 0.55f)
                : new Color(0.95f, 0.85f, 0.42f, 0.72f);
            GUI.DrawTexture(new Rect(tabRect.xMax - 2f, tabRect.y + 4f, 2f, tabRect.height - 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawPanelWeaponIcons(Rect rowRect)
        {
            float slotW = rowRect.width / 4f;
            for (int i = 0; i < 4; i++)
            {
                string wId = WeaponTable[i, 0];
                bool owned = RunManager.HasInstance && RunManager.Instance.State.weaponsOwned.Contains(wId);
                bool used = RunManager.HasInstance && RunManager.Instance.State.HasUsedWeaponThisRun(wId);

                // Reference annotation: bright glowing green = "not used" (ready); darkened low-alpha = "used"
                Color tint;
                if (owned && !used)
                    tint = new Color(0.55f, 1.0f, 0.62f, 1.0f);
                else if (used)
                    tint = new Color(0.32f, 0.44f, 0.34f, 0.36f);
                else
                    tint = new Color(0.24f, 0.30f, 0.26f, 0.20f);

                Rect slotRect = new Rect(rowRect.x + i * slotW, rowRect.y, slotW, rowRect.height);
                Sprite iconSpr = (_artConfig != null && _artConfig.officeWeaponIcons != null && i < _artConfig.officeWeaponIcons.Length)
                    ? _artConfig.officeWeaponIcons[i]
                    : null;

                if (iconSpr != null && iconSpr.texture != null)
                {
                    Rect tr = iconSpr.textureRect;
                    Texture tex = iconSpr.texture;
                    Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);

                    float aspect = tr.width / Mathf.Max(1f, tr.height);
                    float maxW = slotW * 0.80f;
                    float maxH = rowRect.height * 0.72f;
                    float drawW = maxW;
                    float drawH = drawW / aspect;
                    if (drawH > maxH)
                    {
                        drawH = maxH;
                        drawW = drawH * aspect;
                    }

                    Rect drawRect = new Rect(
                        slotRect.x + (slotRect.width - drawW) * 0.5f,
                        slotRect.y + (slotRect.height - drawH) * 0.5f,
                        drawW,
                        drawH);

                    GUI.color = tint;
                    GUI.DrawTextureWithTexCoords(drawRect, tex, uv, true);
                    GUI.color = Color.white;
                }
                else
                {
                    GUI.color = tint;
                    GUI.Label(slotRect, wId, _panelHeaderStyle);
                    GUI.color = Color.white;
                }
            }
        }

        private void DrawMaskVisorOverlay(int screenW, int screenH)
        {
            if (!PlayerViewController.HasInstance || !PlayerViewController.Instance.IsMaskEquipped) return;

            // Dark mascot-head visor frame with subtle breathing bob & center eyehole cutout
            float bobY = Mathf.Sin(Time.time * 2.4f) * 6f;
            float borderTop = screenH * 0.24f + bobY;
            float borderBot = screenH * 0.28f - bobY;
            float borderSide = screenW * 0.14f;
            float bridgeW = screenW * 0.06f;

            GUI.color = new Color(0.03f, 0.025f, 0.03f, 0.96f);
            // Top & Bottom mask brow/jaw
            GUI.DrawTexture(new Rect(0, 0, screenW, borderTop), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, screenH - borderBot, screenW, borderBot), Texture2D.whiteTexture);
            // Left & Right cheeks
            GUI.DrawTexture(new Rect(0, borderTop, borderSide, screenH - borderTop - borderBot), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(screenW - borderSide, borderTop, borderSide, screenH - borderTop - borderBot), Texture2D.whiteTexture);
            // Center nose bridge between eyeholes
            GUI.DrawTexture(new Rect((screenW - bridgeW) * 0.5f, borderTop, bridgeW, screenH - borderTop - borderBot), Texture2D.whiteTexture);

            // Slight dimmed mesh tint across eyeholes
            GUI.color = new Color(0.02f, 0.03f, 0.02f, 0.28f);
            GUI.DrawTexture(new Rect(borderSide, borderTop, screenW - borderSide * 2f, screenH - borderTop - borderBot), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Subtle mask indicator (no text banner on defense success per GDD p. 8 — listen for audio cue!)
            Rect tagRect = new Rect((screenW - 420f) * 0.5f, 22f, 420f, 34f);
            GUI.Label(tagRect, "<b><color=#facc15>🎭 MASK EQUIPPED</color></b>  <color=#cbd5e1>(Listen for Retreat Cue — Press [X] to Remove)</color>", _warnStyle);
        }

        private void DrawFlashlightBatteryWidget(int screenH)
        {
            if (!PlayerViewController.HasInstance) return;
            var view = PlayerViewController.Instance;
            float battPct = view.FlashlightBatteryPercent;
            float battNorm = view.FlashlightBatteryNormalized;

            int w = 445;
            int h = 46;
            int y = screenH - 210 - 20 - h - 8;
            Rect rect = new Rect(20, y, w, h);

            GUI.color = view.IsFlashlightDepleted
                ? new Color(0.32f, 0.05f, 0.05f, 0.94f)
                : new Color(0.07f, 0.09f, 0.14f, 0.92f);
            GUI.Box(rect, "");
            GUI.color = Color.white;

            string stateTag = view.IsFlashlightDepleted
                ? "<color=#ff4444><b>DEPLETED (NO REGEN)</b></color>"
                : (view.IsFlashlightOn ? "<color=#fde047><b>[ON — DRAINING]</b></color>" : "<color=#94a3b8>[OFF]</color>");

            GUI.Label(new Rect(rect.x + 10, rect.y + 3, rect.width - 20, 20),
                $"<b>🔦 FLASHLIGHT BATTERY: {battPct:F0}%</b>  {stateTag}", _nightStyle);

            Rect barBg = new Rect(rect.x + 12, rect.y + 27, rect.width - 24, 11);
            GUI.color = new Color(0.12f, 0.14f, 0.18f, 1f);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);
            GUI.color = battNorm > 0.5f ? new Color(0.98f, 0.85f, 0.25f) : (battNorm > 0.2f ? new Color(0.98f, 0.55f, 0.15f) : new Color(0.95f, 0.22f, 0.22f));
            GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * battNorm, barBg.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawSpokenCueAndDefenseProgressBanner(int screenW, int screenH)
        {
            if (!AttackResolver.HasInstance) return;

            // 1. Nightmare Tyler Obedience Command / Nightmare Erle Good-Bad Cop spoken cue
            string spoken = AttackResolver.Instance.GetActiveSpokenCue(out float spokenProg, out string spokenHint);
            if (!string.IsNullOrEmpty(spoken))
            {
                float bw = 660f;
                float bh = 64f;
                Rect r = new Rect((screenW - bw) * 0.5f, 198f, bw, bh);
                GUI.color = new Color(0.24f, 0.04f, 0.14f, 0.95f);
                GUI.Box(r, "");
                GUI.color = Color.white;

                GUI.Label(new Rect(r.x + 10, r.y + 4, r.width - 20, 40),
                    $"<size=17><color=#ffd700><b>🔊 {spoken}</b></color></size>\n<size=12><color=#e2e8f0>{spokenHint}</color></size>",
                    _warnStyle);

                Rect pb = new Rect(r.x + 18, r.y + r.height - 12, r.width - 36, 7);
                GUI.color = new Color(0.14f, 0.14f, 0.18f, 1f);
                GUI.DrawTexture(pb, Texture2D.whiteTexture);
                GUI.color = new Color(0.28f, 0.92f, 0.45f, 1f);
                GUI.DrawTexture(new Rect(pb.x, pb.y, pb.width * spokenProg, pb.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // 2. Active station flashlight counter progress (when standing at a Directional Station)
            if (PlayerViewController.HasInstance && PlayerViewController.Instance.IsAtDirectionalStation && !PlayerViewController.Instance.IsMonitorOpen)
            {
                int stationDoor = PlayerViewController.Instance.CurrentStationDoorIndex;
                if (AttackResolver.Instance.TryGetStationFlashlightProgress(stationDoor, out string label, out float prog))
                {
                    float pw = 460f;
                    float ph = 42f;
                    Rect r = new Rect((screenW - pw) * 0.5f, screenH - 190f, pw, ph);
                    GUI.color = new Color(0.06f, 0.18f, 0.24f, 0.94f);
                    GUI.Box(r, "");
                    GUI.color = Color.white;

                    GUI.Label(new Rect(r.x + 8, r.y + 2, r.width - 16, 22), $"<b><color=#fde047>{label}</color></b>", _warnStyle);
                    Rect pb = new Rect(r.x + 14, r.y + 27, r.width - 28, 8);
                    GUI.color = new Color(0.12f, 0.14f, 0.18f, 1f);
                    GUI.DrawTexture(pb, Texture2D.whiteTexture);
                    GUI.color = new Color(0.35f, 0.95f, 0.55f, 1f);
                    GUI.DrawTexture(new Rect(pb.x, pb.y, pb.width * prog, pb.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }
        }

        private void DrawDoorStatusWidget(int screenH)
        {
            int w = 445;
            int h = 210;
            Rect rect = new Rect(20, screenH - h - 20, w, h);
            GUI.Box(rect, "<b>DOOR DURABILITY DEFENSES (Face Door + 'E' / Red Button)</b>");

            GUILayout.BeginArea(new Rect(30, screenH - h + 5, w - 20, h - 15));
            GUILayout.Space(15);

            for (int i = 0; i < 4; i++)
            {
                var door = DoorSystemManager.HasInstance ? DoorSystemManager.Instance.GetDoor(i) : null;
                var unit = AnimatronicManager.HasInstance ? AnimatronicManager.Instance.GetAnimatronic(AnimIds[i]) : null;

                string locPointer = "";
                if (unit != null && _showStageHintsOnHud)
                {
                    if (unit.IsAtDoorBlindspot)
                    {
                        float rem = AttackResolver.HasInstance ? AttackResolver.Instance.GetRemainingWindowForDoor(i) : 0f;
                        locPointer = $" <color=#ff3333><b>[🚨 AT DOOR! {rem:F1}s]</b></color>";
                    }
                    else if (unit.IsPassiveObserverOnly)
                    {
                        locPointer = $" <color=#888888>[CAM {i + 1:00}: Watching]</color>";
                    }
                    else if (unit.EffectiveAILevel <= 0)
                    {
                        locPointer = $" <color=#666666>[CAM {i + 1:00}: Inactive]</color>";
                    }
                    else
                    {
                        locPointer = $" <color=#77cc88>[CAM {i + 1:00}: Stg {unit.CurrentStage + 1}/{unit.MaxStage}]</color>";
                    }
                }

                if (door != null)
                {
                    float duraPct = door.DurabilityNormalized * 100f;
                    string state = door.IsClosed ? "<color=cyan>[CLOSED]</color>" : "<color=gray>[OPEN]</color>";
                    if (door.IsBroken) state = "<color=red>[BROKEN]</color>";

                    string colorHex = duraPct > 50f ? "4ADE80" : (duraPct > 20f ? "FACC15" : "F87171");
                    string lightStr = door.IsLightOn ? " <color=yellow>[💡]</color>" : "";

                    GUILayout.Label($"<b>{DoorLabels[i]}</b> {state}{lightStr} <color=#{colorHex}>Durability: {duraPct:F0}% ({door.RemainingDurabilityBars}/{door.MaxDurabilityBars} bars)</color>{locPointer}");
                }
                else
                {
                    GUILayout.Label($"<b>{DoorLabels[i]}</b> - Ready{locPointer}");
                }
            }

            // Show active defensive Normal Market tools (Electric Baton & Late Repair Kit)
            string tools = "";
            if (RunManager.HasInstance && RunManager.Instance.HasElectricBaton)
            {
                tools += "<color=#38bdf8>[⚡ Electric Baton Ready]</color>  ";
            }
            if (RunManager.HasInstance && RunManager.Instance.HasAvailableLateRepairKit)
            {
                bool after3Am = NightClock.HasInstance && NightClock.Instance.CurrentHourProgress >= 3.0f;
                tools += after3Am
                    ? "<color=#4ade80>[🔧 Late Repair Kit READY — Press R]</color>"
                    : "<color=#94a3b8>[🔧 Late Repair Kit (Available 3 AM)]</color>";
            }
            if (!string.IsNullOrEmpty(tools))
            {
                GUILayout.Space(4);
                GUILayout.Label(tools);
            }

            GUILayout.EndArea();
        }

        private void DrawWeaponsWidget(int screenW, int screenH)
        {
            // Dedicated Night 7 Final Boss Weapon panel ('Soul Breaker')
            if (BossController.HasInstance && BossController.Instance.IsNight7TrueVesselActive)
            {
                var boss = BossController.Instance;
                int bw = 360;
                int bh = 112;
                int bx = screenW - bw - 20;
                int by = 96;
                GUI.Box(new Rect(bx, by, bw, bh), "<b>★ FINAL WEAPON ('Q' Fire at Any Door)</b>");

                GUILayout.BeginArea(new Rect(bx + 12, by + 26, bw - 24, bh - 30));
                string readyTag = boss.IsSoulBreakerReady
                    ? "<color=#44ff66><b>[READY]</b></color>"
                    : $"<color=#facc15>[RECHARGING {boss.SoulBreakerCooldownRemaining:F1}s]</color>";
                GUILayout.Label($"<color=#ffd700><b>⚡ SOUL BREAKER</b></color>  {readyTag}");
                GUILayout.Label($"Critical Strikes vs True Vessel: <color=#c084fc><b>{boss.TrueVesselCriticalHits} / 4</b></color>");
                GUILayout.Label("<size=11><color=#cbd5e1>Press [Q] when True Vessel appears at ANY door!</color></size>");
                GUILayout.EndArea();
                return;
            }

            int w = 360;
            int h = 152;
            int x = screenW - w - 20;
            int y = 96;
            Rect rect = new Rect(x, y, w, h);
            GUI.Box(rect, "<b>WEAPONS (1 USE / RUN | 'Q' Fire)</b>");

            GUILayout.BeginArea(new Rect(x + 10, y + 22, w - 20, h - 26));
            GUILayout.Space(14);

            for (int i = 0; i < 4; i++)
            {
                string wId = WeaponTable[i, 0];
                string target = WeaponTable[i, 1];
                string animId = WeaponTable[i, 2];

                bool owned = RunManager.HasInstance && RunManager.Instance.State.weaponsOwned.Contains(wId);
                bool used = RunManager.HasInstance && RunManager.Instance.State.HasUsedWeaponThisRun(wId);
                bool isNightmare = RunManager.HasInstance && RunManager.Instance.State.IsNightmareState(animId);
                bool isShattered = RunManager.HasInstance && RunManager.Instance.State.IsShatteredState(animId);

                string status = owned
                    ? "<color=#44ff66>[1/1 RUN]</color>"
                    : (used ? "<color=#ff5555>[SPENT]</color>" : "<color=#888888>[LOCKED]</color>");

                string formBadge = "";
                if (isNightmare || isShattered)
                {
                    int shotN = RunManager.HasInstance ? RunManager.Instance.State.GetShotNight(animId) : 0;
                    var unit = AnimatronicManager.HasInstance ? AnimatronicManager.Instance.GetAnimatronic(animId) : null;
                    int aiLvl = unit != null ? unit.EffectiveAILevel : 0;
                    formBadge = isNightmare
                        ? (shotN > 0 ? $" <color=#ff3366>[NIGHTMARE N{shotN} AI:{aiLvl}]</color>" : $" <color=#ff3366>[NIGHTMARE AI:{aiLvl}]</color>")
                        : $" <color=#ffaa33>[SHATTERED AI:{aiLvl}]</color>";
                }

                GUILayout.Label($"• <b>{wId}</b> ({target}): {status}{formBadge}");
            }

            GUILayout.EndArea();
        }

        /// <summary>
        /// Draws unmistakable Directional Pointers and Reaction Time Countdown Bars whenever any animatronic
        /// has left its camera room and is standing at an Office Doorway!
        /// </summary>
        private void DrawDirectionalThreatPointers(int screenW, int screenH)
        {
            // 1. Show Weapon or Door Block confirmation banner if recent
            string statusBanner = "";
            if (SpecialWeaponSystem.HasInstance && !string.IsNullOrEmpty(SpecialWeaponSystem.Instance.LastStatusMessage))
            {
                statusBanner = SpecialWeaponSystem.Instance.LastStatusMessage;
            }
            else if (AttackResolver.HasInstance && !string.IsNullOrEmpty(AttackResolver.Instance.LastBlockStatusMessage))
            {
                statusBanner = AttackResolver.Instance.LastBlockStatusMessage;
            }

            if (!string.IsNullOrEmpty(statusBanner))
            {
                Rect msgRect = new Rect((screenW - 640) / 2f, 150, 640, 42);
                GUI.color = new Color(0.08f, 0.28f, 0.12f, 0.94f);
                GUI.Box(msgRect, "");
                GUI.color = Color.white;
                GUI.Label(msgRect, statusBanner, _msgStyle);
            }

            if (!AnimatronicManager.HasInstance) return;

            int currentFacing = PlayerViewController.HasInstance ? (int)PlayerViewController.Instance.CurrentDirection : 1;
            bool isMonitorOpen = PlayerViewController.HasInstance && PlayerViewController.Instance.IsMonitorOpen;
            bool pulse = (Time.time % 0.5f) < 0.3f;

            for (int doorIdx = 0; doorIdx < 4; doorIdx++)
            {
                var attacker = AnimatronicManager.Instance.GetAnimatronicAtDoorBlindspot(doorIdx);
                if (attacker == null || attacker.Config == null) continue;

                var threat = AttackResolver.HasInstance ? AttackResolver.Instance.GetActiveThreatAtDoor(doorIdx) : null;
                float remTime = threat != null ? Mathf.Max(0f, threat.remainingWindow) : 0f;
                float maxTime = (threat != null && threat.attackWindowDuration > 0.01f) ? threat.attackWindowDuration : 6f;
                float pct = Mathf.Clamp01(remTime / maxTime);

                bool doorClosed = DoorSystemManager.HasInstance && DoorSystemManager.Instance.IsDoorClosed(doorIdx);
                string weaponName = SpecialWeaponSystem.GetDefaultWeaponForDoor(doorIdx);
                string formPrefix = attacker.IsNightmare ? "NIGHTMARE " : (attacker.IsShattered ? "SHATTERED " : "");

                if (!isMonitorOpen && currentFacing == doorIdx)
                {
                    Rect warnRect = new Rect((screenW - 680) / 2f, 82, 680, 62);
                    GUI.color = doorClosed
                        ? new Color(0.10f, 0.35f, 0.45f, 0.94f)
                        : (pulse ? new Color(0.65f, 0.06f, 0.06f, 0.95f) : new Color(0.40f, 0.04f, 0.04f, 0.95f));
                    GUI.Box(warnRect, "");
                    GUI.color = Color.white;

                    Rect barBg = new Rect(warnRect.x + 12, warnRect.y + warnRect.height - 12, warnRect.width - 24, 6);
                    GUI.color = new Color(0.15f, 0.15f, 0.15f, 1f);
                    GUI.DrawTexture(barBg, Texture2D.whiteTexture);
                    GUI.color = doorClosed ? Color.cyan : Color.Lerp(Color.red, Color.yellow, pct);
                    GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * pct, barBg.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;

                    bool isBossThreat = threat != null && threat.defenseKind == BreachDefenseKind.BossDoorBlockOnly;
                    string actionHint;
                    if (isBossThreat)
                    {
                        actionHint = doorClosed
                            ? "<color=cyan>DOOR IS CLOSED — BLOCKING BOSS...</color>"
                            : $"Reaction Time: <color=yellow>{remTime:F1}s</color> — At Station: <b>[E] Close Door</b> or <b>[Q] Fire Weapon</b>!";
                    }
                    else
                    {
                        actionHint = $"DARK ROOM BREACH ({remTime:F1}s) — Use <b>[F] Flashlight</b>, <b>Desk Mask [X]</b>, or <b>[Q] {weaponName}</b>!";
                    }

                    GUI.Label(
                        new Rect(warnRect.x, warnRect.y + 4, warnRect.width, 44),
                        $"▼ ⚠ {formPrefix}{attacker.Config.displayName.ToUpper()} BREACHED INTO DARK ROOM! ▼\n{actionHint}",
                        _warnStyle
                    );
                }
                else
                {
                    Rect edgeRect;
                    string arrowText;

                    if (doorIdx == 0)
                    {
                        edgeRect = new Rect(20, screenH * 0.42f, 290, 58);
                        arrowText = $"◄◄ LEFT DOOR: {attacker.Config.displayName.ToUpper()}!\n[Turn A/D & Press 'W' to Enter] ({remTime:F1}s)";
                    }
                    else if (doorIdx == 1)
                    {
                        edgeRect = new Rect((screenW - 360) * 0.5f, 20, 360, 56);
                        arrowText = $"▲▲ CENTER DOOR: {attacker.Config.displayName.ToUpper()}!\n[Turn A/D & Press 'W' to Enter] ({remTime:F1}s)";
                    }
                    else if (doorIdx == 2)
                    {
                        edgeRect = new Rect(screenW - 310, screenH * 0.42f, 290, 58);
                        arrowText = $"►► RIGHT DOOR: {attacker.Config.displayName.ToUpper()}!\n[Turn A/D & Press 'W' to Enter] ({remTime:F1}s)";
                    }
                    else
                    {
                        edgeRect = new Rect((screenW - 380) * 0.5f, screenH - 140, 380, 56);
                        arrowText = $"▼▼ REAR DOOR (BEHIND YOU): {attacker.Config.displayName.ToUpper()}!\n[Turn A/D & Press 'W' to Enter] ({remTime:F1}s)";
                    }

                    GUI.color = pulse ? new Color(0.80f, 0.08f, 0.08f, 0.95f) : new Color(0.45f, 0.05f, 0.05f, 0.92f);
                    GUI.Box(edgeRect, "");
                    GUI.color = Color.white;

                    if (GUI.Button(edgeRect, arrowText, _edgeStyle))
                    {
                        if (PlayerViewController.HasInstance)
                        {
                            PlayerViewController.Instance.SetMonitorState(false);
                            PlayerViewController.Instance.LookInDirection((OfficeViewDirection)doorIdx);
                        }
                    }
                }
            }
        }

        private void DrawViewCompassWidget(int screenW, int screenH)
        {
            int w = 560;
            int h = 58;
            Rect rect = new Rect((screenW - w) / 2, screenH - h - 14, w, h);
            GUI.Box(rect, "", _transparentGrayBoxStyle);

            GUILayout.BeginArea(new Rect((screenW - w) / 2 + 10, screenH - h - 10, w - 20, h));

            string facing = "CENTER (Tyler)";
            string locTag = "<color=#fde047><b>[CENTRAL DESK]</b></color>";
            if (PlayerViewController.HasInstance)
            {
                var pvc = PlayerViewController.Instance;
                switch (pvc.CurrentDirection)
                {
                    case OfficeViewDirection.Left:   facing = "LEFT (Erle)"; break;
                    case OfficeViewDirection.Center: facing = "CENTER (Tyler)"; break;
                    case OfficeViewDirection.Right:  facing = "RIGHT (Orville)"; break;
                    case OfficeViewDirection.Back:   facing = "REAR (Sandy)"; break;
                }

                if (pvc.IsMovingStation)
                {
                    locTag = "<color=#38bdf8><b>[MOVING...]</b></color>";
                }
                else if (pvc.IsAtDirectionalStation)
                {
                    locTag = $"<color=#4ade80><b>[STATION: {facing}]</b></color>";
                }
            }

            GUILayout.Label($"<b>Position:</b> {locTag}  |  <b>Facing:</b> <color=cyan>{facing}</color>", _centerStyle);
            GUILayout.Label("<color=#aaaaaa>A/D: Turn | W: Enter Room | S: Exit Room | X: Mask | SPACE: Cam | E: Door | F: Light | Z: Status Tab</color>", _centerStyle);
            GUILayout.EndArea();
        }

        private void DrawSubtitlesWidget(int screenW)
        {
            if (!AudioSettingsManager.SubtitlesEnabled) return;
            if (!PhoneSystem.HasInstance || !PhoneSystem.Instance.IsCallActive) return;

            string sub = PhoneSystem.Instance.CurrentSubtitle;
            if (string.IsNullOrEmpty(sub)) return;

            int w = 600;
            int h = 60;
            Rect rect = new Rect((screenW - w) / 2, 80, w, h);
            GUI.Box(rect, "");

            GUILayout.BeginArea(new Rect((screenW - w) / 2 + 10, 85, w - 20, h - 10));
            GUILayout.Label($"📞 \"{sub}\"", _subStyle);
            GUILayout.EndArea();
        }

        /// <summary>
        /// 30 Nov 2026 GDD Hub-and-Station Interactive Controls (lower-right contextual panel):
        /// - At Central Office Desk: Move to Faced Directional Station [SHIFT/TAB] + Equip/Remove Mask [X] (disabled Night 6).
        /// - At Directional Station: Open Local Wall Monitor [SPACE], Return to Central Desk [SHIFT/TAB], Door [E], Flashlight [F].
        /// </summary>
        private void DrawDoorAndComputerMouseControls(int screenW, int screenH)
        {
            if (!PlayerViewController.HasInstance) return;
            var view = PlayerViewController.Instance;

            bool isMonitorOpen = view.IsMonitorOpen
                || (CameraMonitorSystem.HasInstance && (CameraMonitorSystem.Instance.IsMonitorRaised || CameraMonitorSystem.Instance.AnimProgress > 0.05f));

            if (isMonitorOpen) return;

            float lastLower = CameraMonitorSystem.HasInstance ? CameraMonitorSystem.Instance.LastMonitorLowerTime : -10f;
            if (Time.unscaledTime - lastLower < 0.35f) return;

            int facingIdx = (int)view.CurrentDirection;
            string[] stationShort = { "LEFT (ERLE)", "CENTER (TYLER)", "RIGHT (ORVILLE)", "REAR (SANDY)" };
            string facedName = stationShort[Mathf.Clamp(facingIdx, 0, 3)];

            int panelW = 360;
            int panelX = screenW - panelW - 22;

            if (view.IsAtCentralOffice)
            {
                // Sleek transparent gray action buttons with text (matching reference annotation!)
                int btnH = 44;
                int gap = 8;
                int baseY = screenH - (btnH * 2 + gap) - 24;

                bool maskAllowed = view.CanUseMaskTonight;
                string maskBtnText = !maskAllowed
                    ? "MASK DISABLED (NIGHT 6 VESSEL)"
                    : (view.IsMaskEquipped ? "REMOVE MASK [X]" : "EQUIP DESK MASK [X]");

                GUI.color = maskAllowed ? Color.white : new Color(0.75f, 0.75f, 0.78f, 0.65f);
                if (GUI.Button(new Rect(panelX, baseY, panelW, btnH), maskBtnText, _transparentGrayBtnStyle))
                {
                    if (maskAllowed) view.ToggleMask();
                }

                string moveText = view.IsMaskEquipped
                    ? "REMOVE MASK [X] TO LEAVE DESK"
                    : $"ENTER {facedName} DARK ROOM [W]";

                GUI.color = view.IsMaskEquipped ? new Color(0.75f, 0.75f, 0.78f, 0.65f) : Color.white;
                if (GUI.Button(new Rect(panelX, baseY + btnH + gap, panelW, btnH), moveText, _transparentGrayBtnStyle))
                {
                    if (!view.IsMaskEquipped) view.MoveToFacedStation();
                }
                GUI.color = Color.white;
            }
            else
            {
                // At a Directional Station: transparent gray buttons with crisp text (no gradients!)
                int btnH = 38;
                int gap = 8;
                int baseY = screenH - (btnH * 3 + gap * 2) - 24;

                // Row 1: Open Local Station Monitor [SPACE]
                if (GUI.Button(new Rect(panelX, baseY, panelW, btnH), $"LOCAL CAM {facingIdx + 1:00} MONITOR [SPACE]", _transparentGrayBtnStyle))
                {
                    view.SetMonitorState(true);
                }

                // Row 2: Iron Door [E] & Portable Flashlight [F]
                int halfW = (panelW - gap) / 2;
                if (GUI.Button(new Rect(panelX, baseY + btnH + gap, halfW, btnH), "IRON DOOR [E]", _transparentGrayBtnStyle))
                {
                    if (DoorSystemManager.HasInstance) DoorSystemManager.Instance.ToggleDoor(facingIdx);
                }

                if (GUI.Button(new Rect(panelX + halfW + gap, baseY + btnH + gap, halfW, btnH), view.IsFlashlightOn ? "LIGHT ON [F]" : "FLASHLIGHT [F]", _transparentGrayBtnStyle))
                {
                    view.ToggleFlashlight();
                }

                // Row 3: Return to Central Office Desk [S]
                if (GUI.Button(new Rect(panelX, baseY + (btnH + gap) * 2, panelW, btnH), "← RETURN TO CENTRAL OFFICE [S]", _transparentGrayBtnStyle))
                {
                    view.ReturnToCentralOffice();
                }
            }
        }

        private bool _autoPlayDemoActive = false;
        private float _autoPlayDecisionTimer = 0f;

        private void Update()
        {
            UpdateFpsCounter();

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var state = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;

            // Reset the slide-out status tablet closed cleanly at the start of every shift
            if (state == GameState.NightActive && _lastObservedHudState != GameState.NightActive)
            {
                _isStatusTabletOpen = false;
                _panelSlideT = 0f;
            }
            _lastObservedHudState = state;

            if (state == GameState.NightActive)
            {
                bool blocked = (GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused)
                    || (JumpscareManager.HasInstance && JumpscareManager.Instance.IsJumpscarePlaying)
                    || (PlayerViewController.HasInstance && PlayerViewController.Instance.IsMonitorOpen)
                    || (CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.IsMonitorRaised);

                if (!blocked && keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame))
                {
                    ToggleStatusTablet();
                }

                float targetSlide = (!blocked && _isStatusTabletOpen) ? 1f : 0f;
                _panelSlideT = Mathf.MoveTowards(_panelSlideT, targetSlide, Time.unscaledDeltaTime * 6.8f);
            }

            if (state == GameState.NightEnd || state == GameState.Salary || state == GameState.Choice || state == GameState.Shop || state == GameState.Minigame || state == GameState.Dead || state == GameState.Victory)
            {
                // Handled interactively by UGUI BetweenNightsUI
                return;
            }

            if (keyboard != null && keyboard.vKey.wasPressedThisFrame)
            {
                if (state == GameState.Menu)
                {
                    StartAutoPlayNight4Demo();
                    return;
                }
                else
                {
                    _autoPlayDemoActive = !_autoPlayDemoActive;
                    Debug.Log($"[OfficeHUD] Auto-Play Demo Bot: {(_autoPlayDemoActive ? "ENABLED" : "DISABLED")}");
                }
            }

            if (state == GameState.Menu)
            {
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    StartNightGame();
                }
            }
            else if (state == GameState.NightActive && _autoPlayDemoActive)
            {
                RunAutoPlayDemoBot();
            }
        }

        private void RunAutoPlayDemoBot()
        {
            _autoPlayDecisionTimer -= Time.deltaTime;
            if (_autoPlayDecisionTimer > 0f) return;
            _autoPlayDecisionTimer = 0.65f;

            if (!AnimatronicManager.HasInstance) return;

            // 1. Check if any animatronic is at a door blindspot
            int urgentDoor = -1;
            for (int i = 0; i < 4; i++)
            {
                var attacker = AnimatronicManager.Instance.GetAnimatronicAtDoorBlindspot(i);
                if (attacker != null)
                {
                    urgentDoor = i;
                    break;
                }
            }

            if (urgentDoor >= 0)
            {
                // Lower tablet, face the threatened door, turn on light, and either fire weapon or close door!
                if (PlayerViewController.HasInstance)
                {
                    if (PlayerViewController.Instance.IsMonitorOpen)
                        PlayerViewController.Instance.SetMonitorState(false);
                    if ((int)PlayerViewController.Instance.CurrentDirection != urgentDoor)
                        PlayerViewController.Instance.LookInDirection((OfficeViewDirection)urgentDoor);
                }

                if (DoorSystemManager.HasInstance)
                {
                    var door = DoorSystemManager.Instance.GetDoor(urgentDoor);
                    if (door != null)
                    {
                        if (!door.IsLightOn) door.SetLight(true);

                        string wId = SpecialWeaponSystem.GetDefaultWeaponForDoor(urgentDoor);
                        bool hasWeapon = RunManager.HasInstance && RunManager.Instance.State.weaponsOwned.Contains(wId);
                        if (hasWeapon && SpecialWeaponSystem.HasInstance)
                        {
                            SpecialWeaponSystem.Instance.TryUseWeaponAtDoor(urgentDoor);
                        }
                        else if (!door.IsClosed)
                        {
                            door.CloseDoor();
                        }
                    }
                }
                return;
            }

            // 2. If no animatronic is at a door, reopen any closed doors to save energy and turn off lights
            if (DoorSystemManager.HasInstance)
            {
                for (int i = 0; i < 4; i++)
                {
                    var d = DoorSystemManager.Instance.GetDoor(i);
                    if (d != null)
                    {
                        if (d.IsClosed) d.OpenDoor();
                        if (d.IsLightOn) d.SetLight(false);
                    }
                }
            }

            // 3. Periodically check the 4-room camera tablet
            if (PlayerViewController.HasInstance && CameraMonitorSystem.HasInstance)
            {
                if (!PlayerViewController.Instance.IsMonitorOpen && Random.value < 0.45f)
                {
                    PlayerViewController.Instance.SetMonitorState(true);
                    CameraMonitorSystem.Instance.SwitchCameraFeed(Random.Range(0, 4));
                }
                else if (PlayerViewController.Instance.IsMonitorOpen)
                {
                    if (Random.value < 0.55f)
                        CameraMonitorSystem.Instance.SwitchCameraFeed((CameraMonitorSystem.Instance.CurrentCameraIndex + 1) % 4);
                    else
                        PlayerViewController.Instance.SetMonitorState(false);
                }
            }
        }

        private void StartAutoPlayNight4Demo()
        {
            _autoPlayDemoActive = true;
            StartSpecificNight(4);
            if (SpecialWeaponSystem.HasInstance)
            {
                SpecialWeaponSystem.Instance.GrantAllWeapons();
            }
        }

        private void DrawMainMenuScreen(int screenW, int screenH)
        {
            float w = 500;
            float h = 460;
            Rect menuRect = new Rect((screenW - w) / 2f, (screenH - h) / 2f, w, h);

            GUI.color = new Color(0.08f, 0.08f, 0.14f, 0.95f);
            GUI.Box(menuRect, "");
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(menuRect.x + 25, menuRect.y + 25, w - 50, h - 50));

            // Title
            GUILayout.Label("TYLERLAND", _menuTitleStyle);
            GUILayout.Label("ANIMAL KINGDOM — 2D SPRITE SURVIVAL HORROR", _menuSubStyle);

            GUILayout.Space(20);

            // Persistent Stats
            int bestNight = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.BestNight : 1;
            int soulCoins = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;
            int currentNight = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;

            GUILayout.Label($"✦ Soul Coins: <b>{soulCoins}</b>   |   ★ Best Night: <b>Night {bestNight}</b>", _menuStatStyle);

            GUILayout.Space(16);

            // Big Start Button
            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f);
            string startLabel = currentNight > 1 ? $"▶ CONTINUE NIGHT {currentNight}" : "▶ START NIGHT 1";
            if (GUILayout.Button(startLabel, GUILayout.Height(48)))
            {
                _autoPlayDemoActive = false;
                StartNightGame();
            }

            GUILayout.Space(8);
            GUI.backgroundColor = new Color(0.95f, 0.35f, 0.25f);
            if (GUILayout.Button("🎬 AUTO-PLAY NIGHT 4 DEMO (Press 'V')", GUILayout.Height(38)))
            {
                StartAutoPlayNight4Demo();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(12);
            GUILayout.Label("Jump to Night (Testing):", _menuHintStyle);

            // Quick Night Jumps (1-7)
            GUILayout.BeginHorizontal();
            for (int i = 1; i <= 7; i++)
            {
                if (GUILayout.Button($"N{i}", GUILayout.Height(30)))
                {
                    _autoPlayDemoActive = false;
                    StartSpecificNight(i);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Press [ENTER] to start shift | Press [V] anytime to toggle Auto-Play Bot", _menuHintStyle);

            GUILayout.EndArea();
        }

        private void StartNightGame()
        {
            if (GameFlowManager.HasInstance)
            {
                GameFlowManager.Instance.StartNightRun();
            }
        }

        private void StartSpecificNight(int night)
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.State.currentNight = night;
            }
            if (TylerlandBootstrap.HasInstance && NightClock.HasInstance)
            {
                var cfg = TylerlandBootstrap.Instance.GetConfigForNight(night);
                if (cfg != null) NightClock.Instance.Initialize(cfg);
            }
            if (GameFlowManager.HasInstance)
            {
                GameFlowManager.Instance.StartNightRun();
            }
        }
    }
}
