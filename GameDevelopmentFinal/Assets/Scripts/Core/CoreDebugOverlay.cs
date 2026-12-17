using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Animatronics;

namespace Tylerland.Core
{
    /// <summary>
    /// Section 8.2: Debug & Balance Tools.
    /// Toggleable runtime overlay and hotkey cheats for rapid playtesting.
    /// Uses Unity's New Input System (Keyboard.current) and standard letter keys.
    /// </summary>
    public class CoreDebugOverlay : MonoBehaviour
    {
        [Header("Debug Settings")]
        [Tooltip("Whether the debug HUD box is displayed on screen")]
        [SerializeField] private bool _showOverlay = true;

        private string _cheatToastMessage = "";
        private float _cheatToastTimer = 0f;
        private GUIStyle _toastStyle;

        public void ShowCheatToast(string msg)
        {
            _cheatToastMessage = msg;
            _cheatToastTimer = 2.5f;
        }

        private void Awake()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            _showOverlay = false;
            enabled = false;
#endif
        }

        private void Update()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            return;
#else
            if (_cheatToastTimer > 0f)
            {
                _cheatToastTimer = Mathf.Max(0f, _cheatToastTimer - Time.unscaledDeltaTime);
            }

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // 'H' or 'O': Toggle debug overlay HUD
            if (keyboard.hKey.wasPressedThisFrame || keyboard.oKey.wasPressedThisFrame)
            {
                _showOverlay = !_showOverlay;
            }

            // Do not fire cheat hotkeys while paused
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused) return;

            // 'N': Cheat — set shift clock to 6:00 AM and finish the active night cleanly
            if (keyboard.nKey.wasPressedThisFrame)
            {
                if (GameFlowManager.HasInstance && GameFlowManager.Instance.CurrentState == GameState.NightActive)
                {
                    Debug.Log("[DEBUG CHEAT] 'N' pressed: Setting clock to 6:00 AM to finish the night!");
                    ShowCheatToast("[CHEAT] Skipping to 6:00 AM!");
                    if (NightClock.HasInstance)
                    {
                        NightClock.Instance.SkipTo6AM();
                    }
                    else
                    {
                        int currentNight = RunManager.HasInstance ? RunManager.Instance.CurrentNight : 1;
                        GameEvents.TriggerNightCompleted(currentNight);
                    }
                }
            }

            // 'K': Cheat — skip +1 in-game hour (great for testing 3:00 AM Late Repair Kit & Night 7 hourly QTEs)
            if (keyboard.kKey.wasPressedThisFrame)
            {
                if (GameFlowManager.HasInstance && GameFlowManager.Instance.CurrentState == GameState.NightActive && NightClock.HasInstance)
                {
                    Debug.Log("[DEBUG CHEAT] 'K' pressed: Advancing shift clock by +1 hour!");
                    NightClock.Instance.SkipOneHour();
                    ShowCheatToast($"[CHEAT] Clock -> {NightClock.Instance.GetDisplayTimeString()}");
                }
            }

            // 'M': Give $100 Run Money
            if (keyboard.mKey.wasPressedThisFrame)
            {
                if (RunManager.HasInstance)
                {
                    RunManager.Instance.AddMoney(100);
                    ShowCheatToast($"[CHEAT] +$100 Salary (Total: ${RunManager.Instance.Money})");
                    Debug.Log("[DEBUG CHEAT] 'M' pressed: Granted $100 run money!");
                }
            }

            // 'C': Give 5 Soul Coins
            if (keyboard.cKey.wasPressedThisFrame)
            {
                if (MetaProgressionManager.HasInstance)
                {
                    MetaProgressionManager.Instance.AddSoulCoins(5);
                    ShowCheatToast($"[CHEAT] +5 Soul Coins (Total: {MetaProgressionManager.Instance.SoulCoins})");
                    Debug.Log("[DEBUG CHEAT] 'C' pressed: Granted 5 Soul Coins!");
                }
            }

            // 'J': Trigger Jumpscare from the animatronic on the currently faced side (Left=Erle, Center=Tyler, Right=Orville, Rear=Sandy)
            if (keyboard.jKey.wasPressedThisFrame)
            {
                if (GameFlowManager.HasInstance && GameFlowManager.Instance.CurrentState == GameState.NightActive)
                {
                    string killerId = "tyler";
                    if (BossController.HasInstance && BossController.Instance.IsBossActive)
                    {
                        killerId = "boss";
                    }
                    else if (Tylerland.Office.PlayerViewController.HasInstance)
                    {
                        switch (Tylerland.Office.PlayerViewController.Instance.CurrentDirection)
                        {
                            case Tylerland.Office.OfficeViewDirection.Left:   killerId = "erle"; break;
                            case Tylerland.Office.OfficeViewDirection.Center: killerId = "tyler"; break;
                            case Tylerland.Office.OfficeViewDirection.Right:  killerId = "orville"; break;
                            case Tylerland.Office.OfficeViewDirection.Back:   killerId = "sandy"; break;
                        }
                    }
                    Debug.Log($"[DEBUG CHEAT] 'J' pressed: Triggering jumpscare from faced side ({killerId})!");
                    GameEvents.TriggerJumpscare(killerId);
                }
            }

            // 'F5'..'F8' & 'F10': Instant VHS Arcade Minigame preview (Sandy, Orville, Erle, Tyler, Vessel CREATE)
            int previewMinigame = 0;
            if (keyboard.f5Key.wasPressedThisFrame) previewMinigame = 1;
            else if (keyboard.f6Key.wasPressedThisFrame) previewMinigame = 2;
            else if (keyboard.f7Key.wasPressedThisFrame) previewMinigame = 3;
            else if (keyboard.f8Key.wasPressedThisFrame) previewMinigame = 4;
            else if (keyboard.f10Key.wasPressedThisFrame) previewMinigame = 5;

            if (previewMinigame > 0)
            {
                var bnUi = Object.FindFirstObjectByType<Tylerland.UI.BetweenNightsUI>(FindObjectsInactive.Include);
                if (bnUi != null)
                {
                    if (GameFlowManager.HasInstance) GameFlowManager.Instance.ForceEnterMinigameState();
                    bnUi.DebugLaunchMinigame(previewMinigame);
                    string[] labels = { "", "Sandy Repair", "Orville Med-Bay", "Erle Patrol", "Tyler Stage", "Vessel CREATE" };
                    ShowCheatToast($"[CHEAT] VHS Minigame: {labels[previewMinigame]}");
                }
            }

            // 'F9': Force Run Reset (moved off 'R' so 'R' works for GDD N02 Late Repair Kit!)
            if (keyboard.f9Key.wasPressedThisFrame)
            {
                Debug.Log("[DEBUG CHEAT] 'F9' pressed: Triggering full run reset!");
                ShowCheatToast("[CHEAT] Full Run Reset!");
                GameEvents.TriggerRunReset();
            }
#endif
        }

        private void OnGUI()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            return;
#else
            Tylerland.UI.TylerlandUIKit.ApplyGlobalGuiFont();

            // Always show brief cheat confirmation toast even when debug overlay is hidden in builds
            if (_cheatToastTimer > 0f && !string.IsNullOrEmpty(_cheatToastMessage))
            {
                if (_toastStyle == null)
                {
                    _toastStyle = new GUIStyle(GUI.skin.box)
                    {
                        fontSize = 16,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter
                    };
                    _toastStyle.normal.textColor = new Color(0.45f, 1f, 0.72f);
                }
                float w = 440f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, 18f, w, 34f), _cheatToastMessage, _toastStyle);
            }

            if (!_showOverlay) return;

            // Semi-transparent debug box
            GUI.color = Color.white;
            int boxWidth = 460;
            int boxHeight = 435;
            Rect rect = new Rect(20, 20, boxWidth, boxHeight);
            GUI.Box(rect, "TYLERLAND DEBUG OVERLAY [Toggle: 'H' or 'O']");

            GUILayout.BeginArea(new Rect(30, 45, boxWidth - 20, boxHeight - 30));

            // Game State
            string stateStr = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState.ToString() : "N/A";
            bool paused = GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused;
            GUILayout.Label($"<b>Game Flow State:</b> {stateStr} {(paused ? "<color=yellow>[PAUSED]</color>" : "")}");

            // Clock & Shift
            if (NightClock.HasInstance)
            {
                string timeStr = NightClock.Instance.GetDisplayTimeString();
                float blend = NightClock.Instance.HourBlendFactor;
                GUILayout.Label($"<b>Shift Clock:</b> {timeStr} | Blend: {blend:P0} | Active: {NightClock.Instance.IsClockRunning}");
            }

            // Run & Meta State
            if (RunManager.HasInstance)
            {
                var run = RunManager.Instance;
                int sc = MetaProgressionManager.HasInstance ? MetaProgressionManager.Instance.SoulCoins : 0;
                bool allNm = run.State.AllFourNightmaresActive;
                string nmTag = allNm ? "<color=#ff44aa>[ALL 4 NIGHTMARES ACTIVE!]</color>" : "";
                GUILayout.Label($"<b>Night:</b> {run.CurrentNight}/{run.TotalNights} | <b>Money:</b> ${run.Money} | <b>Coins:</b> {sc} {nmTag}");
            }

            // Live Animatronic Progression Table (GDD Section 4)
            if (AnimatronicManager.HasInstance && AnimatronicManager.Instance.Units != null)
            {
                GUILayout.Space(4);
                GUILayout.Label("<b><color=#ff9966>GDD ANIMATRONICS (Stage / Room / AI / Form):</color></b>");
                foreach (var unit in AnimatronicManager.Instance.Units)
                {
                    if (unit == null || unit.Config == null) continue;
                    string statusColor = unit.IsAtDoorBlindspot
                        ? "#ff4444"
                        : (unit.IsPassiveObserverOnly ? "#ffcc44" : (unit.EffectiveAILevel > 0 ? "#88ff88" : "#888888"));

                    string loc = unit.IsAtDoorBlindspot
                        ? $"DOOR {unit.TargetDoorIndex + 1} BLINDSPOT!"
                        : (unit.IsPassiveObserverOnly
                            ? $"CAM {unit.CurrentCameraRoomIndex + 1:00} (Passive Observer)"
                            : $"CAM {unit.CurrentCameraRoomIndex + 1:00} (Stg {unit.CurrentStage + 1}/{unit.MaxStage})");

                    string formStr = unit.IsNightmare
                        ? "<color=#ff3366>NIGHTMARE</color>"
                        : (unit.IsShattered ? "<color=#ffaa33>SHATTERED</color>" : "Normal");
                    if (unit.AnimatronicId.IndexOf("erle", System.StringComparison.OrdinalIgnoreCase) >= 0 && unit.IsNightmare)
                    {
                        formStr += unit.IsBadCopMode ? " (BadCop)" : " (GoodCop)";
                    }

                    GUILayout.Label($"<color={statusColor}>• <b>{unit.Config.displayName}:</b> {loc} | AI:{unit.EffectiveAILevel} | {formStr}</color>");
                }
            }

            GUILayout.Space(6);
            GUILayout.Label("<color=cyan><b>Cheats (Editor & Build):</b>\n[N] Jump to 6:00 AM (Finish)  | [K] Skip +1 Hour\n[T] Advance Phase +1 Stage    | [B] Summon Faced to Hallway\n[Y] Summon ALL 4 to Hallways  | [G] Unlock All 4 Weapons\n[M] +$100  [C] +5 Coins       | [J] Jumpscare  [F9] Reset\n[F5-F8] Sandy/Orville/Erle/Tyler VHS | [F10] CREATE VHS</color>");

            GUILayout.EndArea();
#endif
        }
    }
}
