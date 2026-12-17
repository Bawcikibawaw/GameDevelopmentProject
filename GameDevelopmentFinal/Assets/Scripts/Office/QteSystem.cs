using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;
using Tylerland.Config;

namespace Tylerland.Office
{
    public enum QteKind
    {
        ElectricBaton,      // GDD §2.7 & N04: Last-chance save on missed lethal attack
        TrueVesselAttack,   // GDD §8 Night 7: Critical hit QTE when True Vessel is Staggered
        TrueVesselDefense   // GDD §8 Night 7: Survival QTE when hour changes without Stagger
    }

    /// <summary>
    /// Universal QTE System for:
    /// 1. Normal Market Electric Baton (N04) last-chance emergency defense
    /// 2. Night 7 True Vessel Attack QTE (deals 1 of 4 critical hits)
    /// 3. Night 7 True Vessel Defensive QTE (survives forced office breach)
    /// Automatically applies N04 tier window bonuses and S05 Steel Reflexes permanent bonuses.
    /// </summary>
    public class QteSystem : Singleton<QteSystem>
    {
        protected override bool PersistAcrossScenes => false;

        private bool _isActive = false;
        private QteKind _kind;
        private string _promptTitle = "";
        private string _promptSub = "";
        private float _duration = 1.6f;
        private float _elapsed = 0f;
        private float _zoneStart = 0.35f;
        private float _zoneEnd = 0.65f;
        private Action<bool> _onComplete;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;

        public bool IsQteActive => _isActive;
        public QteKind ActiveKind => _kind;

        private void Start()
        {
            GameEvents.OnRunReset += CancelActiveQte;
            GameEvents.OnNightStarted += HandleNightStarted;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnRunReset -= CancelActiveQte;
            GameEvents.OnNightStarted -= HandleNightStarted;
        }

        private void HandleNightStarted(int night) => CancelActiveQte();

        public void CancelActiveQte()
        {
            _isActive = false;
            _onComplete = null;
        }

        /// <summary>
        /// Computes the player's total QTE response window multiplier from S05 Steel Reflexes
        /// plus optional N04 Electric Baton tier bonus.
        /// </summary>
        public static float GetQteWindowMultiplier(bool includeElectricBatonBonus)
        {
            float mult = 1.0f;

            if (MetaProgressionManager.HasInstance)
            {
                if (ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S05_SteelReflexes, out float s05, out _))
                {
                    mult += s05;
                }
            }

            if (includeElectricBatonBonus && RunManager.HasInstance)
            {
                if (ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N04_ElectricBaton, out float n04, out _))
                {
                    mult += n04;
                }
            }

            return mult;
        }

        /// <summary>
        /// Starts a timed skill-check QTE. Press [SPACE] or click while the moving cursor is inside the green target zone.
        /// </summary>
        public bool BeginQte(QteKind kind, string title, string subtitle, float baseDuration, Action<bool> onComplete)
        {
            if (_isActive) return false;

            _isActive = true;
            _kind = kind;
            _promptTitle = title;
            _promptSub = subtitle;
            _onComplete = onComplete;

            float mult = GetQteWindowMultiplier(kind == QteKind.ElectricBaton);
            _duration = Mathf.Clamp(baseDuration * mult, 0.9f, 3.6f);
            _elapsed = 0f;

            // Target sweet-spot scales cleanly with QTE window bonuses
            float zoneWidth = Mathf.Clamp(0.26f * mult, 0.22f, 0.58f);
            float center = UnityEngine.Random.Range(0.45f, 0.72f);
            _zoneStart = Mathf.Clamp(center - zoneWidth * 0.5f, 0.15f, 0.85f - zoneWidth);
            _zoneEnd = Mathf.Clamp(_zoneStart + zoneWidth, _zoneStart + 0.18f, 0.92f);

            // Force monitor down so QTE is unobstructed
            if (CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.IsMonitorRaised)
            {
                CameraMonitorSystem.Instance.SetMonitorRaised(false, immediate: true);
            }

            Debug.LogWarning($"[QteSystem] Started {kind} QTE ({_duration:F2}s, zone {_zoneStart:P0}-{_zoneEnd:P0})");
            return true;
        }

        private void Update()
        {
            if (!_isActive) return;
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused) return;

            _elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(_elapsed / _duration);

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool triggerPressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                || (mouse != null && mouse.leftButton.wasPressedThisFrame);

            if (triggerPressed)
            {
                bool success = progress >= _zoneStart && progress <= _zoneEnd;
                FinishQte(success);
                return;
            }

            if (_elapsed >= _duration)
            {
                FinishQte(false);
            }
        }

        private void FinishQte(bool success)
        {
            _isActive = false;
            var callback = _onComplete;
            _onComplete = null;
            Debug.LogWarning($"[QteSystem] {_kind} QTE finished -> {(success ? "SUCCESS!" : "FAILED!")}");
            callback?.Invoke(success);
        }

        private void OnGUI()
        {
            if (!_isActive) return;
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.IsPaused) return;

            Tylerland.UI.TylerlandUIKit.ApplyGlobalGuiFont();

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
                _titleStyle.normal.textColor = Color.white;
                _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, richText = true };
                _subStyle.normal.textColor = new Color(0.9f, 0.9f, 0.95f);
            }

            int sw = Screen.width;
            int sh = Screen.height;
            float boxW = 560f;
            float boxH = 175f;
            Rect box = new Rect((sw - boxW) * 0.5f, (sh - boxH) * 0.5f, boxW, boxH);

            Color accent = _kind == QteKind.TrueVesselAttack
                ? new Color(0.95f, 0.72f, 0.15f)
                : (_kind == QteKind.ElectricBaton ? new Color(0.25f, 0.78f, 1f) : new Color(0.95f, 0.22f, 0.25f));

            GUI.color = new Color(0.03f, 0.04f, 0.07f, 0.96f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.Box(box, "");
            GUI.color = Color.white;

            GUI.Label(new Rect(box.x + 16, box.y + 12, boxW - 32, 36), _promptTitle, _titleStyle);
            GUI.Label(new Rect(box.x + 16, box.y + 46, boxW - 32, 26), _promptSub, _subStyle);

            // QTE Timing Track
            Rect track = new Rect(box.x + 30, box.y + 88, boxW - 60, 34);
            GUI.color = new Color(0.14f, 0.15f, 0.20f, 1f);
            GUI.DrawTexture(track, Texture2D.whiteTexture);

            // Success Zone
            Rect zone = new Rect(track.x + track.width * _zoneStart, track.y, track.width * (_zoneEnd - _zoneStart), track.height);
            GUI.color = new Color(0.18f, 0.85f, 0.36f, 0.95f);
            GUI.DrawTexture(zone, Texture2D.whiteTexture);

            // Moving Marker
            float progress = Mathf.Clamp01(_elapsed / _duration);
            Rect marker = new Rect(track.x + track.width * progress - 4f, track.y - 6f, 8f, track.height + 12f);
            GUI.color = Color.white;
            GUI.DrawTexture(marker, Texture2D.whiteTexture);

            GUI.Label(new Rect(box.x + 16, box.y + 134, boxW - 32, 26), "<b><color=#ffe066>PRESS [SPACE] OR CLICK INSIDE THE GREEN ZONE!</color></b>", _subStyle);
        }
    }
}
