using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Animatronics;
using Tylerland.Config;

namespace Tylerland.Office
{
    /// <summary>
    /// Configuration and 2D hand-drawn art for one of the 4 Animatronic Camera Rooms.
    /// Holds the empty room 2D sprite, the stage 2D sprites when the animatronic is inside the room,
    /// and coordinates on the 4-room tablet map.
    /// </summary>
    [Serializable]
    public class HandDrawnCameraFeed
    {
        public string roomId = "CAM_01";
        public string cameraName = "CAM 01 - Erle the Eagle (Left)";

        [Tooltip("Position (X: 0-1, Y: 0-1) on the security tablet 4-room map")]
        public Vector2 mapNormalizedPosition = new Vector2(0.08f, 0.50f);

        [Tooltip("Hand-drawn 2D sprite of this room when EMPTY (fixed background layer drawn underneath character overlays)")]
        public Sprite emptyRoomSprite;

        [Tooltip("Optional mid-layer mask sprite drawn over the room and behind the character (e.g. Tyler's opened curtain blackout mask)")]
        public Sprite stageBackdropMaskSprite;

        [Tooltip("Optional full-screen broken camera lens sprite (e.g. Nightmare Tyler destroys CAM 02)")]
        public Sprite brokenCameraSprite;

        [Tooltip("Hand-drawn 2D Normal-form stage overlays (1920x1080 RGBA layered over emptyRoomSprite)")]
        public Sprite[] animatronicPresentSprites = new Sprite[3];

        [Tooltip("Hand-drawn 2D Nightmare-form stage overlays (1920x1080 RGBA layered over emptyRoomSprite)")]
        public Sprite[] nightmarePresentSprites = new Sprite[3];

        [Tooltip("Whether this room is audio-only (e.g. after Nightmare Tyler destroys CAM 02)")]
        public bool isAudioOnly = false;

        [Tooltip("Audio clip playing while viewing this camera")]
        public AudioClip roomAudioClip;
    }

    /// <summary>
    /// Section 4.2 & GDD Section 4: 4-Room 2D Sprite Surveillance Monitor System.
    /// Monitors the 4 dedicated Animatronic Rooms surrounding the Security Office:
    /// - Room 0 (CAM 01 - Left):   Erle the Eagle (Sheriff / Security Mascot)
    /// - Room 1 (CAM 02 - Center): Tyler the Lion (Lead Singer / Central Mascot — destroys camera in Nightmare form!)
    /// - Room 2 (CAM 03 - Right):  Orville the Orca (Medical Attendant — 80% retreat / 20% +2 advance in Normal; +1 advance when watched in Nightmare!)
    /// - Room 3 (CAM 04 - Rear):   Sandy the Snake (Maintenance Mascot — 4 stages Normal; 5 stages + shed decoy shells in Nightmare!)
    /// </summary>
    public class CameraMonitorSystem : Singleton<CameraMonitorSystem>
    {
        protected override bool PersistAcrossScenes => false;

        [Header("Monitor Tablet Timings (Roadmap 4.2)")]
        [Tooltip("Time in seconds to raise the security tablet")]
        [SerializeField] private float _monitorOpenTime = 0.35f;

        [Tooltip("Time in seconds to lower the security tablet")]
        [SerializeField] private float _monitorCloseTime = 0.25f;

        [Tooltip("Static noise burst duration when switching between the 4 camera rooms")]
        [SerializeField] private float _switchStaticDuration = 0.20f;

        [Header("The 4 Animatronic Camera Rooms (0=Erle, 1=Tyler, 2=Orville, 3=Sandy)")]
        [SerializeField] private HandDrawnCameraFeed[] _rooms = new HandDrawnCameraFeed[4];

        [Header("Active Channel State")]
        [Tooltip("Current active camera room index (0=Erle, 1=Tyler, 2=Orville, 3=Sandy)")]
        [SerializeField] private int _currentCameraIndex = 1;

        [Tooltip("Local station camera lock (30 Nov GDD: each station monitor only shows its own dedicated camera)")]
        [SerializeField] private int _lockedStationCameraIndex = -1;

        private string _localLockNotice = "";
        private float _localLockNoticeUntil = -10f;

        [Header("Feed Atmosphere & Static")]
        [Range(0f, 1f)]
        [SerializeField] private float _baseFeedNoiseLevel = 0.12f;

        [Tooltip("Static noise level boost applied by Nightmare Sandy interference")]
        [Range(0f, 1f)]
        [SerializeField] private float _snakeNoiseBoost = 0f;

        [Header("Audio")]
        [SerializeField] private AudioSource _cameraAudioSource;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private bool _isMonitorRaised = false;
        [SerializeField] private bool _isStaticBursting = false;

        private Coroutine _monitorTransitionRoutine;
        private Coroutine _staticRoutine;
        private float _animProgress = 0f; // 0 = down, 1 = up

        // Cached static/reusable objects to guarantee zero per-frame OnGUI allocations
        private static readonly string[] OwnerIds = { "erle", "tyler", "orville", "sandy" };
        private static readonly string[] ShortNames = { "CAM 01 Erle", "CAM 02 Tyler", "CAM 03 Orville", "CAM 04 Sandy" };
        private static readonly string[] DoorHintNames =
        {
            "LEFT DOOR (Face Left -> 'W' Enter -> 'E' Door)",
            "CENTER DOOR (Face Center -> 'W' Enter -> 'E' Door)",
            "RIGHT DOOR (Face Right -> 'W' Enter -> 'E' Door)",
            "REAR DOOR (Face Rear -> 'W' Enter -> 'E' Door)"
        };
        private static readonly string[] DoorDirLabels =
        {
            "LEFT OFFICE DOOR",
            "CENTER OFFICE DOOR",
            "RIGHT OFFICE DOOR",
            "REAR OFFICE DOOR"
        };
        private static readonly Color[] RoomAccents =
        {
            new Color(0.95f, 0.75f, 0.20f, 1f), // CAM 01 Erle the Eagle (Left)
            new Color(0.85f, 0.35f, 0.25f, 1f), // CAM 02 Tyler the Lion (Center)
            new Color(0.20f, 0.65f, 0.90f, 1f), // CAM 03 Orville the Orca (Right)
            new Color(0.35f, 0.85f, 0.40f, 1f)  // CAM 04 Sandy the Snake (Rear)
        };

        private readonly List<AnimatronicUnit> _occupantsBuffer = new List<AnimatronicUnit>(4);
        private readonly Rect[] _mapBtnRects = new Rect[4];
        private readonly Rect[] _doorMarkerRects = new Rect[4];

        private GUIStyle _statusStyle;
        private GUIStyle _alertStyle;
        private GUIStyle _brokenStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _officeTagStyle;
        private GUIStyle _markerStyle;
        private GUIStyle _grayBtnStyle;
        private GUIStyle _grayBtnSmallStyle;
        private GUIStyle _camTabBtnStyle;
        private ShopUIArtConfig _artConfig;
        private static Texture2D _grayNormalTex;
        private static Texture2D _grayHoverTex;
        private static Texture2D _grayActiveTex;
        private static Texture2D _staticNoiseTex;

        // Horizontally mirrored crop of office.panel.front.png & office.panel.back.png so mounting rails hug the RIGHT edge
        private static readonly Rect RightCameraPanelCropUv = new Rect(495f / 575f, 112f / 512f, -495f / 575f, 347f / 512f);

        public bool IsMonitorRaised => _isMonitorRaised;
        public float AnimProgress => _animProgress;
        public int CurrentCameraIndex => _currentCameraIndex;
        public int LockedStationCameraIndex => _lockedStationCameraIndex;
        public float TotalNoiseLevel => Mathf.Clamp01(_baseFeedNoiseLevel + _snakeNoiseBoost);
        public bool IsStaticBursting => _isStaticBursting;
        public HandDrawnCameraFeed[] Rooms => _rooms;
        public HandDrawnCameraFeed CurrentRoom => (_rooms != null && _currentCameraIndex >= 0 && _currentCameraIndex < _rooms.Length)
            ? _rooms[_currentCameraIndex]
            : null;

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicateInstance) return;
            InitializeFourAnimatronicRooms();
            if (_cameraAudioSource == null)
            {
                _cameraAudioSource = gameObject.AddComponent<AudioSource>();
                _cameraAudioSource.playOnAwake = false;
                _cameraAudioSource.loop = true;
            }
        }

        private void Start()
        {
            GameEvents.OnNightCompleted += HandleNightCompleted;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightCompleted -= HandleNightCompleted;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void HandleNightCompleted(int night)
        {
            SetMonitorRaised(false, immediate: true);
        }

        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.NightActive)
            {
                SetMonitorRaised(false, immediate: true);
            }
        }

        private void OnValidate()
        {
            InitializeFourAnimatronicRooms();
        }

        /// <summary>
        /// Ensures there are strictly 4 Camera Rooms corresponding to the 4 GDD Animatronics' Rooms.
        /// </summary>
        public void InitializeFourAnimatronicRooms()
        {
            if (_rooms == null || _rooms.Length != 4)
            {
                var old = _rooms;
                _rooms = new HandDrawnCameraFeed[4];
                if (old != null)
                {
                    for (int i = 0; i < Mathf.Min(4, old.Length); i++)
                    {
                        _rooms[i] = old[i];
                    }
                }
            }

            string[] ids = { "CAM_01", "CAM_02", "CAM_03", "CAM_04" };
            string[] names =
            {
                "CAM 01 - Erle the Eagle (Left / Sheriff)",
                "CAM 02 - Tyler the Lion (Center / Main Stage)",
                "CAM 03 - Orville the Orca (Right / Medical Bay)",
                "CAM 04 - Sandy the Snake (Rear / Maintenance)"
            };

            // 4-Room Cross Layout surrounding the Office in the center (0.50, 0.50)
            Vector2[] mapCoords =
            {
                new Vector2(0.08f, 0.50f), // 0: Left (Erle the Eagle)
                new Vector2(0.50f, 0.86f), // 1: Center (Tyler the Lion)
                new Vector2(0.92f, 0.50f), // 2: Right (Orville the Orca)
                new Vector2(0.50f, 0.14f)  // 3: Rear (Sandy the Snake)
            };

            for (int i = 0; i < 4; i++)
            {
                if (_rooms[i] == null) _rooms[i] = new HandDrawnCameraFeed();
                _rooms[i].roomId = ids[i];
                _rooms[i].cameraName = names[i];
                _rooms[i].mapNormalizedPosition = mapCoords[i];
            }

            LoadCameras2SpritesIfMissing();
            _currentCameraIndex = Mathf.Clamp(_currentCameraIndex, 0, 3);
        }

        private const string Cameras2Folder = "Assets/Sprites/cameras2/";

        /// <summary>
        /// Auto-loads all 30 layered camera room & stage sprites from Assets/Sprites/cameras2/
        /// into the 4 camera rooms whenever any serialized slot is missing (Editor-side loader).
        /// </summary>
        public void LoadCameras2SpritesIfMissing()
        {
#if UNITY_EDITOR
            if (_rooms == null || _rooms.Length < 4) return;
            string[] charKeys = { "erle", "tyler", "orville", "sandy" };

            for (int i = 0; i < 4; i++)
            {
                var r = _rooms[i];
                if (r == null) continue;
                string key = charKeys[i];

                if (r.emptyRoomSprite == null)
                {
                    r.emptyRoomSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{Cameras2Folder}camera.{key}.room.png");
                }

                if (i == 1) // CAM 02 - Tyler special curtain blackout mask & broken camera feed
                {
                    if (r.stageBackdropMaskSprite == null)
                        r.stageBackdropMaskSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{Cameras2Folder}camera.tyler.background.png");
                    if (r.brokenCameraSprite == null)
                        r.brokenCameraSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{Cameras2Folder}camera.tyler.broken.png");
                }

                if (r.animatronicPresentSprites == null || r.animatronicPresentSprites.Length != 3)
                {
                    r.animatronicPresentSprites = new Sprite[3];
                }
                if (r.nightmarePresentSprites == null || r.nightmarePresentSprites.Length != 3)
                {
                    r.nightmarePresentSprites = new Sprite[3];
                }

                for (int s = 0; s < 3; s++)
                {
                    if (r.animatronicPresentSprites[s] == null)
                    {
                        r.animatronicPresentSprites[s] = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{Cameras2Folder}camera.{key}.normal{s + 1}.png");
                    }
                    if (r.nightmarePresentSprites[s] == null)
                    {
                        r.nightmarePresentSprites[s] = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{Cameras2Folder}camera.{key}.nightmare{s + 1}.png");
                    }
                }
            }
#endif
        }

        private float _lastMonitorLowerTime = -10f;
        public float LastMonitorLowerTime => _lastMonitorLowerTime;

        private void Update()
        {
            // Camera rear-panel is ONLY available while standing inside a Dark Room; auto-close immediately on exit
            bool inDarkRoom = PlayerViewController.HasInstance
                && PlayerViewController.Instance.IsAtDirectionalStation
                && !PlayerViewController.Instance.IsMovingStation
                && !PlayerViewController.Instance.IsMaskEquipped;

            if (!inDarkRoom && (_isMonitorRaised || _animProgress > 0.001f))
            {
                SetMonitorRaised(false, immediate: true);
            }

            // Fail-safe watchdog: ensure animProgress snaps to exact bounds when coroutine ends
            if (!_isMonitorRaised && _monitorTransitionRoutine == null && _animProgress > 0f)
            {
                _animProgress = 0f;
            }
            else if (_isMonitorRaised && _monitorTransitionRoutine == null && _animProgress < 1f)
            {
                _animProgress = 1f;
            }
        }

        #region Monitor Controls
        /// <summary>
        /// 30 Nov GDD (Hub-and-Station): Opens the local wall-mounted monitor at a specific Directional Station.
        /// Strictly locks the feed to that station's dedicated animatronic camera (no switching to other 3 feeds).
        /// </summary>
        public void OpenLocalStationMonitor(int stationDoorIndex)
        {
            if (PlayerViewController.HasInstance)
            {
                if (PlayerViewController.Instance.IsMaskEquipped) return;
                if (!PlayerViewController.Instance.IsAtStation(stationDoorIndex)) return;
            }

            _lockedStationCameraIndex = Mathf.Clamp(stationDoorIndex, 0, 3);
            _currentCameraIndex = _lockedStationCameraIndex;
            SetMonitorRaised(true);
        }

        public void ToggleMonitor()
        {
            if (!_isMonitorRaised)
            {
                if (PlayerViewController.HasInstance)
                {
                    if (!PlayerViewController.Instance.IsAtDirectionalStation || PlayerViewController.Instance.IsMaskEquipped)
                    {
                        return;
                    }
                    OpenLocalStationMonitor(PlayerViewController.Instance.CurrentStationDoorIndex);
                    return;
                }
            }
            SetMonitorRaised(!_isMonitorRaised);
        }

        public void SetMonitorRaised(bool raised, bool immediate = false)
        {
            // Cooldown debounce: prevent instant re-raising within 0.35s of lowering
            if (raised && (Time.unscaledTime - _lastMonitorLowerTime < 0.35f))
            {
                return;
            }

            if (raised && PlayerViewController.HasInstance)
            {
                if (!PlayerViewController.Instance.IsAtDirectionalStation || PlayerViewController.Instance.IsMaskEquipped)
                {
                    return;
                }
                _lockedStationCameraIndex = Mathf.Clamp(PlayerViewController.Instance.CurrentStationDoorIndex, 0, 3);
                _currentCameraIndex = _lockedStationCameraIndex;
            }

            if (!raised)
            {
                _lastMonitorLowerTime = Time.unscaledTime;
                _lockedStationCameraIndex = -1;
            }

            _isMonitorRaised = raised;

            if (immediate)
            {
                if (_monitorTransitionRoutine != null)
                {
                    StopCoroutine(_monitorTransitionRoutine);
                    _monitorTransitionRoutine = null;
                }
                _animProgress = raised ? 1f : 0f;
            }
            else
            {
                if (_monitorTransitionRoutine != null) StopCoroutine(_monitorTransitionRoutine);
                float duration = raised ? GetEffectiveMonitorOpenTime() : _monitorCloseTime;
                _monitorTransitionRoutine = StartCoroutine(AnimateMonitorRoutine(raised, duration));
            }

            if (!raised && _cameraAudioSource != null)
            {
                _cameraAudioSource.Stop();
            }
            else if (raised)
            {
                PlayRoomAudio(CurrentRoom);
                // Opening a local station monitor produces a brief static burst (reduced by N01, S02, and S04)
                float openStatic = GetEffectiveOpeningStaticDuration();
                if (openStatic > 0.02f)
                {
                    if (_staticRoutine != null) StopCoroutine(_staticRoutine);
                    _staticRoutine = StartCoroutine(TriggerStaticBurstRoutine(openStatic));
                }
            }

            // CRITICAL: Ensure PlayerViewController stays 100% in sync to prevent input locks!
            if (PlayerViewController.HasInstance && PlayerViewController.Instance.IsMonitorOpen != raised)
            {
                PlayerViewController.Instance.SetMonitorState(raised);
            }
        }

        private IEnumerator AnimateMonitorRoutine(bool raise, float duration)
        {
            float start = _animProgress;
            float target = raise ? 1f : 0f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                _animProgress = Mathf.Lerp(start, target, t);
                yield return null;
            }

            _animProgress = target;
            _monitorTransitionRoutine = null;
        }
        #endregion

        #region Feed Switching
        private float GetEffectiveMonitorOpenTime()
        {
            float reduction = 0f;
            // 30 Nov GDD S04 Fast Video Link: permanently reduces local station monitor opening delay (-10%..-40%)
            if (MetaProgressionManager.HasInstance && ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S04_FastVideoLink, out float s04, out _))
                reduction += s04;
            return _monitorOpenTime * Mathf.Clamp(1f - reduction, 0.35f, 1f);
        }

        private float GetEffectiveOpeningStaticDuration()
        {
            float baseDur = 0.35f;
            float reduction = 0f;
            if (RunManager.HasInstance && ShopCatalog.TryGetBestOwned(RunManager.Instance.State.upgrades, ShopItemFamily.N01_StaticFilter, out float n01, out _))
                reduction += n01;
            if (MetaProgressionManager.HasInstance && ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S02_CleanSignal, out float s02, out _))
                reduction += s02;
            if (MetaProgressionManager.HasInstance && ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S04_FastVideoLink, out float s04, out _))
                reduction += s04 * 0.5f;
            return baseDur * Mathf.Clamp(1f - reduction, 0.12f, 1f);
        }

        private float GetEffectiveSwitchStaticDuration()
        {
            float reduction = 0f;
            if (MetaProgressionManager.HasInstance && ShopCatalog.TryGetBestOwned(MetaProgressionManager.Instance.State.unlockedSoulItems, ShopItemFamily.S04_FastVideoLink, out float s04, out _))
                reduction += s04;
            return _switchStaticDuration * Mathf.Clamp(1f - reduction, 0.2f, 1f);
        }

        public void SwitchCameraFeed(int newIndex, bool triggerStatic = true)
        {
            if (newIndex < 0 || newIndex >= _rooms.Length) return;

            // 30 Nov GDD (p. 5): Local station monitors CANNOT switch to the other 3 cameras!
            if (_lockedStationCameraIndex >= 0 && newIndex != _lockedStationCameraIndex)
            {
                _localLockNotice = $"LOCAL MONITOR LOCKED TO {ShortNames[_lockedStationCameraIndex]} — Move to {ShortNames[newIndex]} station to inspect it!";
                _localLockNoticeUntil = Time.unscaledTime + 2.5f;
                return;
            }

            _currentCameraIndex = newIndex;

            float switchDur = GetEffectiveSwitchStaticDuration();
            if (triggerStatic && switchDur > 0.01f)
            {
                if (_staticRoutine != null) StopCoroutine(_staticRoutine);
                _staticRoutine = StartCoroutine(TriggerStaticBurstRoutine(switchDur));
            }

            var room = CurrentRoom;
            Debug.Log($"[CameraMonitor] Viewing local feed: {room.cameraName}");
            if (_isMonitorRaised)
            {
                PlayRoomAudio(room);
            }
        }

        private void PlayRoomAudio(HandDrawnCameraFeed room)
        {
            if (_cameraAudioSource == null) return;
            if (room != null && room.roomAudioClip != null)
            {
                _cameraAudioSource.volume = AudioSettingsManager.MusicVolume;
                _cameraAudioSource.clip = room.roomAudioClip;
                _cameraAudioSource.Play();
            }
            else
            {
                _cameraAudioSource.Stop();
            }
        }

        private IEnumerator TriggerStaticBurstRoutine(float duration)
        {
            _isStaticBursting = true;
            yield return new WaitForSeconds(duration);
            _isStaticBursting = false;
            _staticRoutine = null;
        }

        public void SetSnakeInterference(float noiseBoost)
        {
            _snakeNoiseBoost = Mathf.Clamp01(noiseBoost);
        }
        #endregion

        #region Adjacent-Room Sliding Rear-Panel Camera Tablet (Dark Room Only)
        private void OnGUI()
        {
            if (GameFlowManager.HasInstance && (GameFlowManager.Instance.CurrentState != GameState.NightActive || GameFlowManager.Instance.IsPaused || GameFlowManager.Instance.IsNightEndCutsceneActive)) return;
            if (JumpscareManager.HasInstance && JumpscareManager.Instance.IsVisualJumpscareActive) return;
            if (QteSystem.HasInstance && QteSystem.Instance.IsQteActive) return;

            // ONLY shown and available when standing inside a Dark Room!
            if (!PlayerViewController.HasInstance) return;
            var pvc = PlayerViewController.Instance;
            if (!pvc.IsAtDirectionalStation || pvc.IsMovingStation || pvc.IsMaskEquipped) return;

            // Strictly lock camera feed to this Dark Room's adjacent room
            int stationIdx = Mathf.Clamp(pvc.CurrentStationDoorIndex, 0, 3);
            _lockedStationCameraIndex = stationIdx;
            _currentCameraIndex = stationIdx;

            Tylerland.UI.TylerlandUIKit.ApplyGlobalGuiFont();
            EnsureGuiStyles();
            if (_artConfig == null) _artConfig = ShopUIArtConfig.LoadOrResolve();

            int sw = Screen.width;
            int sh = Screen.height;

            // Mirror the Left Office Status Tablet geometry cleanly on the RIGHT edge
            float scale = Mathf.Clamp(sh / 1080f, 0.70f, 1.25f);
            float panelW = Mathf.Clamp(Mathf.Round(sw * 0.44f), Mathf.Round(480f * scale), Mathf.Round(820f * scale));
            float panelH = Mathf.Round(panelW * (347f / 495f));
            float panelY = Mathf.Round(sh * 0.165f);

            float easedT = Mathf.SmoothStep(0f, 1f, _animProgress);
            float panelX = Mathf.Lerp(sw, sw - panelW, easedT);
            Rect panelRect = new Rect(panelX, panelY, panelW, panelH);

            // Draw sliding camera rear-panel body & adjacent room feed only while extended (> 0.1%)
            if (_animProgress > 0.001f)
            {
                // Layer 1: Mirrored dark monitor backing (office.panel.back.png)
                if (_artConfig != null && _artConfig.officePanelBack != null && _artConfig.officePanelBack.texture != null)
                {
                    GUI.DrawTextureWithTexCoords(panelRect, _artConfig.officePanelBack.texture, RightCameraPanelCropUv, true);
                }
                else
                {
                    GUI.color = new Color(0.06f, 0.06f, 0.09f, 0.98f);
                    GUI.Box(panelRect, "");
                    GUI.color = Color.white;
                }

                // Inner screen cutout strictly matching horizontally mirrored office.panel.front.png window (x=4.6%..91.3%, y=7.8%..91.4%)
                Rect screenRect = new Rect(
                    panelRect.x + panelW * 0.052f,
                    panelRect.y + panelH * 0.088f,
                    panelW * 0.854f,
                    panelH * 0.818f);

                GUI.color = Color.black;
                GUI.DrawTexture(screenRect, Texture2D.whiteTexture);
                GUI.color = Color.white;

                var room = CurrentRoom;

                // 1. Adjacent Room 2D Artwork & Animatronic Sprite (strictly adjacent room only — no 4-room mini-map!)
                if (room != null)
                {
                    DrawRoom2DArtwork(screenRect, room);
                }

                // 2. Static / Noise Burst overlay
                if (_isStaticBursting || TotalNoiseLevel > 0.05f)
                {
                    DrawStaticNoiseOverlay(screenRect);
                }

                // 3. Compact Top-Left Channel Name & Blinking REC
                DrawCameraHeader(screenRect, room);

                // Layer 3: Mirrored textured monitor bezel frame (office.panel.front.png) drawn ON TOP of the camera feed
                if (_artConfig != null && _artConfig.officePanelFront != null && _artConfig.officePanelFront.texture != null)
                {
                    GUI.DrawTextureWithTexCoords(panelRect, _artConfig.officePanelFront.texture, RightCameraPanelCropUv, true);
                }
            }

            // Attached Rear-Tablet Pull-Tab Handle (anchored to the LEFT edge of the right-side sliding camera panel)
            float tabW = Mathf.Round(62f * scale);
            float tabH = Mathf.Round(86f * scale);
            float tabX = Mathf.Min(sw - tabW, panelX - tabW + Mathf.Round(2f * scale));
            float tabY = panelY + (panelH - tabH) * 0.5f;
            Rect tabRect = new Rect(tabX, tabY, tabW, tabH);

            _camTabBtnStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(13f * scale));
            string tabLabel = _isMonitorRaised
                ? "▸\n<size=10>CLOSE</size>\n<size=10><color=#9ca3af>[SPACE]</color></size>"
                : $"◂\n<size=10>CAM 0{stationIdx + 1}</size>\n<size=10><color=#fde047>[SPACE]</color></size>";

            if (GUI.Button(tabRect, tabLabel, _camTabBtnStyle))
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetFlashlightClickClip(!_isMonitorRaised), 0.45f);
                ToggleMonitor();
            }

            // Crisp metallic rim accent on the pull-tab outer (left) edge
            GUI.color = _isMonitorRaised
                ? new Color(0.65f, 0.68f, 0.72f, 0.55f)
                : new Color(0.95f, 0.85f, 0.42f, 0.75f);
            GUI.DrawTexture(new Rect(tabRect.x, tabRect.y + 4f, 2f, tabRect.height - 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static Texture2D MakeSolidGrayTex(Color col)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, col);
            t.Apply(false, true);
            return t;
        }

        private void EnsureGuiStyles()
        {
            if (_statusStyle != null) return;

            if (_grayNormalTex == null) _grayNormalTex = MakeSolidGrayTex(new Color(0.18f, 0.19f, 0.21f, 0.62f));
            if (_grayHoverTex == null)  _grayHoverTex  = MakeSolidGrayTex(new Color(0.28f, 0.29f, 0.32f, 0.78f));
            if (_grayActiveTex == null) _grayActiveTex = MakeSolidGrayTex(new Color(0.12f, 0.13f, 0.15f, 0.84f));

            _grayBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true
            };
            _grayBtnStyle.normal.background = _grayNormalTex;
            _grayBtnStyle.hover.background = _grayHoverTex;
            _grayBtnStyle.active.background = _grayActiveTex;
            _grayBtnStyle.focused.background = _grayNormalTex;
            _grayBtnStyle.normal.textColor = new Color(0.93f, 0.93f, 0.95f, 0.96f);
            _grayBtnStyle.hover.textColor = Color.white;

            _grayBtnSmallStyle = new GUIStyle(_grayBtnStyle) { fontSize = 11, fontStyle = FontStyle.Bold };

            _camTabBtnStyle = new GUIStyle(_grayBtnStyle)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                padding = new RectOffset(2, 2, 4, 4)
            };

            _statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.LowerLeft,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = true
            };
            _statusStyle.normal.textColor = Color.white;

            _alertStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true
            };
            _alertStyle.normal.textColor = Color.white;

            _brokenStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true
            };
            _brokenStyle.normal.textColor = new Color(1f, 0.25f, 0.25f);

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                richText = true
            };
            _titleStyle.normal.textColor = Color.white;

            _officeTagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _officeTagStyle.normal.textColor = Color.green;

            _markerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true
            };
            _markerStyle.normal.textColor = Color.yellow;
        }

        private void DrawRoom2DArtwork(Rect screenRect, HandDrawnCameraFeed room)
        {
            EnsureGuiStyles();

            // 30 Nov GDD (p. 25): Nightmare Tyler no longer destroys CAM 02; he uses the Obedience Two-Command System instead.

            bool isSpoofed = SnakeCameraManipulator.HasInstance
                && SnakeCameraManipulator.Instance.IsFeedCurrentlySpoofed
                && SnakeCameraManipulator.Instance.SpoofedCameraIndex == _currentCameraIndex;

            _occupantsBuffer.Clear();
            if (!isSpoofed && AnimatronicManager.HasInstance)
            {
                AnimatronicManager.Instance.GetAnimatronicsInCameraRoomNonAlloc(_currentCameraIndex, _occupantsBuffer);
            }

            var sandyUnit = AnimatronicManager.HasInstance ? AnimatronicManager.Instance.GetAnimatronic("sandy") : null;
            bool showSandyDecoy = (_currentCameraIndex == 3 && sandyUnit != null && sandyUnit.HasActiveDecoyShell);

            var roomOwner = AnimatronicManager.HasInstance
                ? AnimatronicManager.Instance.GetAnimatronic(OwnerIds[Mathf.Clamp(_currentCameraIndex, 0, 3)])
                : null;

            // Nightmare Tyler breaks CAM 02 after his first hallway attack
            if (_currentCameraIndex == 1 && roomOwner != null && roomOwner.IsCameraDestroyed)
            {
                DrawDestroyedCameraScreen(screenRect, roomOwner, room);
                return;
            }

            Sprite fixedRoomSprite = room.emptyRoomSprite;
            if (fixedRoomSprite == null && roomOwner != null && roomOwner.Config != null)
            {
                fixedRoomSprite = roomOwner.Config.emptyRoomSprite;
            }

            // Layered 1920x1080 hand-drawn camera rendering:
            // Layer 1: Fixed Room Sprite (camera.<char>.room)
            // Layer 2: Optional Stage Backdrop Mask (camera.tyler.background for Tyler Normal 2-3 & Nightmare 1-3)
            // Layer 3: Character Angle / Form Overlay (camera.<char>.normal1..3 or camera.<char>.nightmare1..3)
            if (fixedRoomSprite != null && fixedRoomSprite.texture != null)
            {
                // Layer 1: Fixed Room
                GUI.DrawTexture(screenRect, fixedRoomSprite.texture, ScaleMode.ScaleToFit);

                // Layer 2 & 3: Active Occupant Overlays
                if (_occupantsBuffer.Count > 0)
                {
                    var primary = _occupantsBuffer[0];
                    // 6A+6B: Only true NIGHTMARE uses Nightmare sprites; SHATTERED keeps Normal sprites with heavy dark shading + glitch + subtle cracks!
                    bool useNightmareVisual = primary.IsNightmare;
                    bool isShatteredOnly = primary.IsShattered && !primary.IsNightmare;
                    Sprite[] stageSprites = useNightmareVisual
                        ? (HasAnySprite(room.nightmarePresentSprites)
                            ? room.nightmarePresentSprites
                            : (primary.Config != null ? primary.Config.nightmareCameraStageSprites : null))
                        : (HasAnySprite(room.animatronicPresentSprites)
                            ? room.animatronicPresentSprites
                            : (primary.Config != null ? primary.Config.cameraStageSprites : null));

                    int stageIdx = 0;
                    if (stageSprites != null && stageSprites.Length > 0)
                    {
                        // Proportionally map across available stage sprites so 3-sprite sheets work cleanly with 4, 5, or 6 stages
                        int maxStages = Mathf.Max(1, primary.MaxStage);
                        stageIdx = Mathf.Clamp((primary.CurrentStage * stageSprites.Length) / maxStages, 0, stageSprites.Length - 1);
                    }

                    // Tyler's curtain blackout mask applies when curtains are parted (Normal stage 2+ or any damaged/Nightmare stage)
                    bool drawTylerCurtainMask = (_currentCameraIndex == 1)
                        && room.stageBackdropMaskSprite != null
                        && room.stageBackdropMaskSprite.texture != null
                        && (useNightmareVisual || isShatteredOnly || stageIdx >= 1);

                    if (drawTylerCurtainMask)
                    {
                        GUI.DrawTexture(screenRect, room.stageBackdropMaskSprite.texture, ScaleMode.ScaleToFit);
                    }

                    if (stageSprites != null && stageSprites.Length > 0 && stageSprites[stageIdx] != null && stageSprites[stageIdx].texture != null)
                    {
                        Texture2D stageTex = stageSprites[stageIdx].texture;
                        if (isShatteredOnly)
                        {
                            // Heavy 6A Shattered shading pass: deep bruised/charred shadow tint + subtle electrical instability
                            float t = Time.unscaledTime;
                            bool reduceFlash = AudioSettingsManager.ReduceFlashing;
                            bool glitchPulse = !reduceFlash && Mathf.PerlinNoise(t * 9.5f, _currentCameraIndex * 4.1f) > 0.74f;
                            float jitterX = glitchPulse ? Mathf.Sin(t * 78f) * 4.5f : 0f;
                            float shadeDip = glitchPulse ? 0.76f : 1.0f;

                            Rect drawRect = new Rect(screenRect.x + jitterX, screenRect.y, screenRect.width, screenRect.height);

                            // Subtle offset bruised silhouette shadow behind the Shattered animatronic
                            GUI.color = new Color(0.08f, 0.04f, 0.09f, 0.42f);
                            GUI.DrawTexture(new Rect(drawRect.x + 3f, drawRect.y + 2f, drawRect.width, drawRect.height), stageTex, ScaleMode.ScaleToFit);

                            // Heavily shaded charred/damaged Normal sprite
                            GUI.color = new Color(0.36f * shadeDip, 0.29f * shadeDip, 0.34f * shadeDip, 1f);
                            GUI.DrawTexture(drawRect, stageTex, ScaleMode.ScaleToFit);

                            // Tasteful 6B procedural fracture lines & occasional faint electric spark over the Shattered silhouette
                            Texture2D crackTex = Procedural2DSpriteFactory.GetOrCreateShatteredCracksOverlayTexture();
                            if (crackTex != null)
                            {
                                float crackSize = Mathf.Min(screenRect.width, screenRect.height) * 0.68f;
                                Rect crackRect = new Rect(
                                    screenRect.x + (screenRect.width - crackSize) * 0.5f + jitterX,
                                    screenRect.y + (screenRect.height - crackSize) * 0.52f,
                                    crackSize,
                                    crackSize);
                                GUI.color = glitchPulse ? new Color(1f, 0.88f, 0.76f, 0.72f) : new Color(0.85f, 0.80f, 0.84f, 0.48f);
                                GUI.DrawTexture(crackRect, crackTex, ScaleMode.ScaleToFit);
                            }
                            GUI.color = Color.white;
                        }
                        else
                        {
                            GUI.DrawTexture(screenRect, stageTex, ScaleMode.ScaleToFit);
                        }
                    }
                }

                // Nightmare Sandy shed decoy shell overlay (semi-transparent ghostly nightmare sprite at decoy stage)
                if (showSandyDecoy)
                {
                    Sprite decoySpr = (sandyUnit.Config != null && sandyUnit.Config.decoyShellSprite != null)
                        ? sandyUnit.Config.decoyShellSprite
                        : GetStageSpriteSafe(room.nightmarePresentSprites, sandyUnit.DecoyShellStage);

                    if (decoySpr != null && decoySpr.texture != null)
                    {
                        GUI.color = new Color(0.70f, 0.88f, 0.70f, 0.48f);
                        GUI.DrawTexture(screenRect, decoySpr.texture, ScaleMode.ScaleToFit);
                        GUI.color = Color.white;
                    }
                }
            }
            else
            {
                // Fallback procedural 2D room backdrop + animatronic sprites
                Sprite roomBg = Procedural2DSpriteFactory.GetOrCreateCorridorSprite(_currentCameraIndex, RoomAccents[Mathf.Clamp(_currentCameraIndex, 0, 3)]);
                if (roomBg != null && roomBg.texture != null)
                {
                    GUI.color = new Color(0.65f, 0.68f, 0.72f, 1f);
                    GUI.DrawTexture(screenRect, roomBg.texture, ScaleMode.StretchToFill);
                    GUI.color = Color.white;
                }

                if (showSandyDecoy)
                {
                    Vector2 decoyAnchor = (sandyUnit.Config != null)
                        ? sandyUnit.Config.GetStageAnchorCoordinate(sandyUnit.DecoyShellStage, sandyUnit.MaxStage)
                        : AnimatronicConfig.GetDefaultStageAnchor("sandy", sandyUnit.DecoyShellStage, sandyUnit.MaxStage);

                    float decoyH = screenRect.height * 0.58f;
                    float decoyW = decoyH * (160f / 224f);
                    float decoyX = screenRect.x + (screenRect.width - decoyW) * decoyAnchor.x;
                    float decoyY = screenRect.y + screenRect.height - decoyH - (screenRect.height * (decoyAnchor.y - 0.35f));
                    decoyY = Mathf.Clamp(decoyY, screenRect.y + 40f, screenRect.y + screenRect.height - decoyH - 10f);
                    Rect decoyRect = new Rect(decoyX, decoyY, decoyW, decoyH);

                    Sprite decoySprite = Procedural2DSpriteFactory.GetOrCreateAnimatronic2DSprite("sandy", new Color(0.55f, 0.65f, 0.50f), 1, 1.0f);
                    if (decoySprite != null && decoySprite.texture != null)
                    {
                        GUI.color = new Color(0.70f, 0.85f, 0.70f, 0.55f);
                        GUI.DrawTexture(decoyRect, decoySprite.texture, ScaleMode.ScaleToFit);
                        GUI.color = Color.white;
                    }
                }

                if (_occupantsBuffer.Count > 0)
                {
                    for (int i = 0; i < _occupantsBuffer.Count; i++)
                    {
                        var u = _occupantsBuffer[i];
                        Vector2 anchor = (u.Config != null)
                            ? u.Config.GetStageAnchorCoordinate(u.CurrentStage, u.MaxStage)
                            : AnimatronicConfig.GetDefaultStageAnchor(u.AnimatronicId, u.CurrentStage, u.MaxStage);

                        float spriteH = screenRect.height * 0.58f;
                        float spriteW = spriteH * (160f / 224f);

                        float multiOffset = (_occupantsBuffer.Count > 1) ? (i - (_occupantsBuffer.Count - 1) * 0.5f) * 60f : 0f;
                        float posX = screenRect.x + (screenRect.width - spriteW) * anchor.x + multiOffset;
                        float posY = screenRect.y + screenRect.height - spriteH - (screenRect.height * (anchor.y - 0.35f));
                        posY = Mathf.Clamp(posY, screenRect.y + 40f, screenRect.y + screenRect.height - spriteH - 10f);
                        Rect charRect = new Rect(posX, posY, spriteW, spriteH);

                        Sprite charSprite = Procedural2DSpriteFactory.GetOrCreateAnimatronic2DSprite(
                            u.AnimatronicId,
                            u.Config != null ? u.Config.themeColor : Color.red,
                            u.DamageLevel,
                            1.0f
                        );

                        if (charSprite != null && charSprite.texture != null)
                        {
                            GUI.DrawTexture(charRect, charSprite.texture, ScaleMode.ScaleToFit);
                        }
                    }
                }
            }

            // If the room is empty because the animatronic has left for your office door, draw Central Pointer Box
            if (_occupantsBuffer.Count == 0 && roomOwner != null && roomOwner.IsAtDoorBlindspot)
            {
                DrawLeftRoomDoorPointerBanner(screenRect, roomOwner);
            }

            string statusText;
            if (isSpoofed)
            {
                statusText = "<color=#ff4444>⚠ SIGNAL ANOMALY (NIGHTMARE SANDY SPOOFING FEED)</color>";
            }
            else if (_occupantsBuffer.Count > 0)
            {
                statusText = "";
                for (int i = 0; i < _occupantsBuffer.Count; i++)
                {
                    var u = _occupantsBuffer[i];
                    string hex = ColorUtility.ToHtmlStringRGB(u.Config != null ? u.Config.themeColor : Color.red);
                    string formTag = u.IsNightmare
                        ? "<color=#ff3366>[NIGHTMARE]</color> "
                        : (u.IsShattered ? "<color=#ffaa33>[SHATTERED]</color> " : "");
                    string passiveTag = u.IsPassiveObserverOnly
                        ? " <color=#ffcc44>[PASSIVE OBSERVER — WATCHING LENS]</color>"
                        : (u.EffectiveAILevel <= 0 ? " <color=#888888>[DORMANT — NOT ACTIVE THIS NIGHT]</color>" : "");
                    string copTag = (u.AnimatronicId.IndexOf("erle", StringComparison.OrdinalIgnoreCase) >= 0 && u.IsNightmare)
                        ? (u.IsBadCopMode ? " <color=#ff3333>[BAD COP - FAST]</color>" : " <color=#55ddff>[GOOD COP - SLOW]</color>")
                        : "";
                    string voiceLine = !string.IsNullOrEmpty(u.LastVoiceLine) ? $"\n   <color=#dddddd><i>{u.LastVoiceLine}</i></color>" : "";

                    statusText += $"\n<color=#{hex}>● {formTag}{u.DisplayName.ToUpper()}{passiveTag}{copTag}</color>{voiceLine}";
                }
                if (showSandyDecoy)
                {
                    statusText += "\n<color=#88cc88>○ SHED DECOY SHELL DETECTED ON FEED (Hollow Eyes)</color>";
                }
                if (_currentCameraIndex == 3 && sandyUnit != null && sandyUnit.IsNightmareSilhouetteRevealed)
                {
                    statusText += "\n<color=#38bdf8>★ VISIBLE TRACES: Real Nightmare Sandy silhouette detected on feed!</color>";
                }
            }
            else if (showSandyDecoy)
            {
                statusText = "<color=#ff9944>⚠ SHED DECOY SHELL ON FEED — REAL NIGHTMARE SANDY IS AT YOUR REAR DOOR!</color>";
            }
            else
            {
                string dName = DoorHintNames[Mathf.Clamp(_currentCameraIndex, 0, 3)];
                statusText = $"<color=#ff4444>🚨 ROOM IS EMPTY — ANIMATRONIC IS AT YOUR {dName}!</color>";
            }

            GUI.Label(new Rect(screenRect.x + 14, screenRect.y + screenRect.height - 96, screenRect.width - 28, 86), statusText, _statusStyle);
        }

        private void DrawLeftRoomDoorPointerBanner(Rect screenRect, AnimatronicUnit roomOwner)
        {
            int doorIdx = Mathf.Clamp(roomOwner.TargetDoorIndex, 0, 3);
            float rem = AttackResolver.HasInstance ? AttackResolver.Instance.GetRemainingWindowForDoor(doorIdx) : 0f;

            float boxW = Mathf.Min(480f, screenRect.width - 24f);
            float boxH = 128f;
            Rect alertRect = new Rect(
                screenRect.x + (screenRect.width - boxW) * 0.5f,
                screenRect.y + (screenRect.height - boxH) * 0.48f,
                boxW,
                boxH
            );

            bool pulse = (Time.time % 0.5f) < 0.3f;
            GUI.color = pulse ? new Color(0.60f, 0.05f, 0.05f, 0.94f) : new Color(0.35f, 0.03f, 0.03f, 0.94f);
            GUI.Box(alertRect, "");
            GUI.color = Color.white;

            _alertStyle.fontSize = 14;
            _alertStyle.wordWrap = true;
            GUI.Label(
                new Rect(alertRect.x + 12, alertRect.y + 8, boxW - 24, 72),
                $"<color=#ff5555>🚨 {roomOwner.DisplayName.ToUpper()} BREACHED INTO DARK ROOM!</color>\n" +
                $"Countdown: <color=#44ff66>{rem:F1}s</color> (Close Panel [SPACE] — Flashlight [F] or Desk Mask [X]!)",
                _alertStyle
            );

            Rect btnRect = new Rect(alertRect.x + 36, alertRect.y + 84, boxW - 72, 34);
            if (GUI.Button(btnRect, "▸ CLOSE CAMERA PANEL [SPACE]", _grayBtnStyle))
            {
                SetMonitorRaised(false);
            }
        }

        private static bool HasAnySprite(Sprite[] sprites)
        {
            if (sprites == null) return false;
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null) return true;
            }
            return false;
        }

        private static Sprite GetStageSpriteSafe(Sprite[] sprites, int index)
        {
            if (sprites == null || sprites.Length == 0) return null;
            return sprites[Mathf.Clamp(index, 0, sprites.Length - 1)];
        }

        private void DrawDestroyedCameraScreen(Rect screenRect, AnimatronicUnit tylerUnit, HandDrawnCameraFeed room)
        {
            if (room != null && room.brokenCameraSprite != null && room.brokenCameraSprite.texture != null)
            {
                GUI.DrawTexture(screenRect, room.brokenCameraSprite.texture, ScaleMode.ScaleToFit);
            }
            else
            {
                GUI.color = new Color(0.05f, 0.01f, 0.02f, 1f);
                GUI.DrawTexture(screenRect, Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            _brokenStyle.fontSize = 17;
            _brokenStyle.wordWrap = true;
            Rect textRect = new Rect(screenRect.x + 18f, screenRect.y + 42f, screenRect.width - 36f, screenRect.height - 60f);

            string audioHint = tylerUnit.IsAtDoorBlindspot
                ? "<color=#ff4444>🔊 HEAVY FOOTSTEPS STOP RIGHT OUTSIDE THE CENTER DOOR!</color>"
                : "<color=#ffaa44>🔊 AUDIO ONLY — Listen for Nightmare Tyler's voice & commands!</color>";

            GUI.Label(
                textRect,
                "<b>✖ CAM 02 DESTROYED BY NIGHTMARE TYLER ✖</b>\n\n" +
                "<size=13><color=#cccccc>Nightmare Tyler smashed this camera lens on his first attack.\nRely on audio cues for the rest of the shift.</color></size>\n\n" +
                $"<size=14>{audioHint}</size>",
                _brokenStyle
            );
        }

        private void DrawCameraHeader(Rect screenRect, HandDrawnCameraFeed room)
        {
            EnsureGuiStyles();
            _titleStyle.fontSize = 15;
            GUILayout.BeginArea(new Rect(screenRect.x + 14, screenRect.y + 10, screenRect.width - 28, 62));
            bool blink = (Time.time % 1.0f) < 0.6f;
            string recDot = blink ? "<color=red>● REC</color>" : "<color=#440000>○ REC</color>";

            string roomTitle = room != null ? room.cameraName : "UNKNOWN CHANNEL";
            GUILayout.Label($"{recDot}  <b>{roomTitle}</b>", _titleStyle);
            if (Time.unscaledTime < _localLockNoticeUntil && !string.IsNullOrEmpty(_localLockNotice))
            {
                GUILayout.Label($"<color=#ff8844><b>⚠ {_localLockNotice}</b></color>");
            }
            GUILayout.EndArea();
        }

        private void DrawFourRoomTabletMap(Rect screenRect)
        {
            EnsureGuiStyles();
            float mapW = 355;
            float mapH = 250;
            Rect mapRect = new Rect(screenRect.x + screenRect.width - mapW - 18, screenRect.y + screenRect.height - mapH - 18, mapW, mapH);

            // Semi-transparent map backdrop
            GUI.color = new Color(0.04f, 0.08f, 0.12f, 0.92f);
            GUI.Box(mapRect, "<b>STATION MONITOR MAP (LOCAL FEED ONLY)</b>");
            GUI.color = Color.white;

            // Central Office Box ([ DESK / MASK ])
            Rect officeRect = new Rect(mapRect.x + (mapW - 88) * 0.5f, mapRect.y + (mapH - 36) * 0.5f + 6, 88, 36);
            GUI.color = new Color(0.15f, 0.35f, 0.20f, 0.95f);
            GUI.Box(officeRect, "");
            GUI.color = Color.white;
            GUI.Label(officeRect, "[ DESK/MASK ]", _officeTagStyle);

            _mapBtnRects[0] = new Rect(mapRect.x + 10, mapRect.y + (mapH - 46) * 0.5f + 6, 98, 46);               // 0: Left (Erle)
            _mapBtnRects[1] = new Rect(mapRect.x + (mapW - 106) * 0.5f, mapRect.y + 26, 106, 46);                  // 1: Center (Tyler)
            _mapBtnRects[2] = new Rect(mapRect.x + mapW - 108, mapRect.y + (mapH - 46) * 0.5f + 6, 98, 46);       // 2: Right (Orville)
            _mapBtnRects[3] = new Rect(mapRect.x + (mapW - 106) * 0.5f, mapRect.y + mapH - 54, 106, 46);           // 3: Rear (Sandy)

            _doorMarkerRects[0] = new Rect(officeRect.x - 32, officeRect.y + 8, 30, 20);
            _doorMarkerRects[1] = new Rect(officeRect.x + 14, officeRect.y - 22, 60, 20);
            _doorMarkerRects[2] = new Rect(officeRect.x + officeRect.width + 2, officeRect.y + 8, 30, 20);
            _doorMarkerRects[3] = new Rect(officeRect.x + 14, officeRect.y + officeRect.height + 2, 60, 20);

            for (int i = 0; i < 4; i++)
            {
                bool isCurrent = (i == _currentCameraIndex);
                bool isLockedOut = (_lockedStationCameraIndex >= 0 && i != _lockedStationCameraIndex);

                if (isLockedOut)
                {
                    // 30 Nov GDD (p. 5): Other stations' feeds are NOT visible or selectable from this station's monitor!
                    GUI.color = new Color(0.75f, 0.75f, 0.78f, 0.65f);
                    if (GUI.Button(_mapBtnRects[i], $"<color=#88929e>{ShortNames[i]}\n[OTHER STATION]</color>", _grayBtnSmallStyle))
                    {
                        SwitchCameraFeed(i); // Triggers lock notice
                    }
                    GUI.color = Color.white;
                    continue;
                }

                var unit = AnimatronicManager.HasInstance ? AnimatronicManager.Instance.GetAnimatronic(OwnerIds[i]) : null;
                bool isAtDoor = unit != null && unit.IsAtDoorBlindspot;

                string stageBadge = "";
                if (unit != null)
                {
                    if (isAtDoor)
                    {
                        stageBadge = "\n<color=#f87171>BREACHED!</color>";
                    }
                    else if (unit.IsPassiveObserverOnly)
                    {
                        stageBadge = "\n(Watching)";
                    }
                    else
                    {
                        stageBadge = "\n<color=#86efac>[LIVE FEED]</color>";
                    }
                }

                string btnLabel = isCurrent
                    ? $"<color=#ffffff>{ShortNames[i]}</color>{stageBadge}"
                    : $"<color=#cbd5e1>{ShortNames[i]}</color>{stageBadge}";

                if (GUI.Button(_mapBtnRects[i], btnLabel, _grayBtnSmallStyle))
                {
                    SwitchCameraFeed(i);
                }

                if (isAtDoor)
                {
                    GUI.color = new Color(0.9f, 0.1f, 0.1f, 0.95f);
                    GUI.Box(_doorMarkerRects[i], "");
                    GUI.color = Color.white;
                    GUI.Label(_doorMarkerRects[i], "⚠DARK", _markerStyle);
                }
            }

            GUI.backgroundColor = Color.white;
        }

        private static Texture2D GetOrCreateStaticNoiseTexture()
        {
            if (_staticNoiseTex != null) return _staticNoiseTex;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color32[size * size];
            var rng = new System.Random(1987);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)rng.Next(40, 235);
                pixels[i] = new Color32(v, v, v, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _staticNoiseTex = tex;
            return _staticNoiseTex;
        }

        private void DrawStaticNoiseOverlay(Rect screenRect)
        {
            bool reduceFlash = AudioSettingsManager.ReduceFlashing;
            float alpha = _isStaticBursting
                ? (reduceFlash ? 0.30f : 0.60f)
                : TotalNoiseLevel * (reduceFlash ? 0.14f : 0.24f);

            var noiseTex = GetOrCreateStaticNoiseTexture();
            float scrollU = reduceFlash ? 0f : (Time.unscaledTime * 7.3f) % 1f;
            float scrollV = reduceFlash ? 0f : (Time.unscaledTime * 11.7f) % 1f;

            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(screenRect, noiseTex, new Rect(scrollU, scrollV, 3f, 2f), true);
            GUI.color = Color.white;
        }
        #endregion
    }
}
