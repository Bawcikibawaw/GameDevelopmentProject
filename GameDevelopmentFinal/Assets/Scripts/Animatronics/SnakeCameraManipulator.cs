using UnityEngine;
using Tylerland.Core;
using Tylerland.Office;

namespace Tylerland.Animatronics
{
    /// <summary>
    /// Section 4.4.2 & 4.4.4 GDD: Sandy the Snake Camera Manipulation & Shedding Decoys.
    /// Crucial GDD Rule:
    /// - In NORMAL form, Sandy does NOT falsify camera information (straightforward camera-and-door loop).
    /// - In NIGHTMARE form (after being hit by the Spiked Mace), Nightmare Sandy fabricates false camera evidence
    ///   by shedding decoy shells on CAM 04 and boosting static interference!
    /// </summary>
    public class SnakeCameraManipulator : Singleton<SnakeCameraManipulator>
    {
        protected override bool PersistAcrossScenes => false;
        [Header("Nightmare Sandy Interference Settings (GDD §4.4.4)")]
        [Tooltip("Maximum camera static noise boost when Nightmare Sandy approaches the Rear Door")]
        [Range(0f, 0.85f)]
        [SerializeField] private float _maxStaticBoost = 0.55f;

        [Tooltip("Seconds between Nightmare Sandy attempting to spoof/decoy CAM 04")]
        [SerializeField] private float _spoofAttemptInterval = 7.0f;

        [Tooltip("Duration in seconds that a decoy shell spoofs the camera feed")]
        [SerializeField] private float _spoofDuration = 5.0f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private bool _isFeedCurrentlySpoofed = false;
        [SerializeField] private int _spoofedCameraIndex = -1;
        [SerializeField] private float _spoofTimer = 0f;
        [SerializeField] private float _attemptTimer = 0f;

        private AnimatronicUnit _cachedSandy;

        public bool IsFeedCurrentlySpoofed => _isFeedCurrentlySpoofed;
        public int SpoofedCameraIndex => _spoofedCameraIndex;

        private void Start()
        {
            GameEvents.OnAnimatronicStageChanged += HandleAnimatronicStageChanged;
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnRunReset += HandleRunReset;
            GameEvents.OnPlayerDied += HandlePlayerDied;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnAnimatronicStageChanged -= HandleAnimatronicStageChanged;
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnRunReset -= HandleRunReset;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
        }

        private AnimatronicUnit GetSandy()
        {
            if (_cachedSandy == null && AnimatronicManager.HasInstance)
            {
                _cachedSandy = AnimatronicManager.Instance.GetAnimatronic("sandy");
            }
            return _cachedSandy;
        }

        private void HandleNightStarted(int night)
        {
            ResetInterference();
        }

        private void HandleRunReset()
        {
            ResetInterference();
        }

        private void HandlePlayerDied(string killer)
        {
            ResetInterference();
        }

        private void ResetInterference()
        {
            ClearSpoof();
            if (CameraMonitorSystem.HasInstance)
            {
                CameraMonitorSystem.Instance.SetSnakeInterference(0f);
            }
        }

        private void HandleAnimatronicStageChanged(string animatronicId, int oldStage, int newStage)
        {
            if (string.IsNullOrEmpty(animatronicId)) return;
            if (!animatronicId.Equals("sandy", System.StringComparison.OrdinalIgnoreCase)
                && !animatronicId.Equals("snake", System.StringComparison.OrdinalIgnoreCase))
                return;

            var sandy = GetSandy();
            if (sandy == null) return;

            // GDD §4.4.2: Normal and Shattered Sandy do NOT falsify or distort camera feeds; only Nightmare Sandy does!
            if (!sandy.IsNightmare)
            {
                if (CameraMonitorSystem.HasInstance)
                {
                    CameraMonitorSystem.Instance.SetSnakeInterference(0f);
                }
                return;
            }

            float progress = sandy.MaxStage > 0 ? Mathf.Clamp01((float)newStage / sandy.MaxStage) : 0f;
            float reduction = 0f;
            if (RunManager.HasInstance && Tylerland.Config.ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, Tylerland.Config.ShopItemFamily.N01_StaticFilter, out float n01, out _))
                reduction += n01;
            if (MetaProgressionManager.HasInstance && Tylerland.Config.ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, Tylerland.Config.ShopItemFamily.S02_CleanSignal, out float s02, out _))
                reduction += s02;
            float filterMult = Mathf.Clamp(1f - reduction, 0.25f, 1.0f);

            float boost = progress * _maxStaticBoost * filterMult;
            if (CameraMonitorSystem.HasInstance)
            {
                CameraMonitorSystem.Instance.SetSnakeInterference(boost);
            }
        }

        private void Update()
        {
            var flowState = GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive;
            if (!GameStateRules.IsGameplayActive(flowState) || Time.timeScale <= 0f) return;

            if (_isFeedCurrentlySpoofed)
            {
                _spoofTimer -= Time.deltaTime;
                if (_spoofTimer <= 0f)
                {
                    ClearSpoof();
                }
                return;
            }

            var sandy = GetSandy();

            // Only Nightmare Sandy fabricates false camera evidence (§4.4.4)
            if (sandy == null || !sandy.IsNightmare || sandy.EffectiveAILevel <= 0 || sandy.CurrentStage < 1) return;

            _attemptTimer -= Time.deltaTime;
            if (_attemptTimer <= 0f)
            {
                _attemptTimer = _spoofAttemptInterval;
                float chance = (sandy.EffectiveAILevel / 20f) * 0.50f;
                if (Random.value < chance)
                {
                    TriggerCameraSpoof();
                }
            }
        }

        public void TriggerCameraSpoof()
        {
            _isFeedCurrentlySpoofed = true;
            _spoofedCameraIndex = 3; // CAM 04 (Sandy's Room)
            _spoofTimer = _spoofDuration;
            Debug.Log($"[Sandy Decoy System] Nightmare Sandy left a shed decoy shell on CAM 04 for {_spoofDuration}s!");
        }

        public void ClearSpoof()
        {
            _isFeedCurrentlySpoofed = false;
            _spoofedCameraIndex = -1;
            _spoofTimer = 0f;
        }
    }
}
