using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Animatronics;
using Tylerland.Config;

namespace Tylerland.Office
{
    /// <summary>
    /// Holds the 2D SpriteRenderers and custom Sprite overrides for one of the 4 viewing directions
    /// (0 = Left/Erle, 1 = Center/Tyler, 2 = Right/Orville, 3 = Rear/Sandy).
    /// Everything in the project is rendered as 100% 2D Sprites (zero 3D cube primitives).
    /// </summary>
    [Serializable]
    public class DirectionalWallArtSlot
    {
        public string directionName = "Center";

        [Header("1. Office Wall 2D Sprite (Foreground Frame with Doorway Cutout)")]
        [Tooltip("Drop your artist's 2D Wall Sprite here (with a transparent cutout in the middle for the doorway). Leave empty to use the generated 2D Wall Sprite.")]
        public Sprite wallSprite;

        [Tooltip("The 2D SpriteRenderer placed on this wall")]
        public SpriteRenderer wallSpriteRenderer;

        [Tooltip("World width and height (in meters) to auto-fit the 2D wall sprite")]
        public Vector2 wallTargetSize = new Vector2(10.0f, 3.5f);

        [Tooltip("Legacy 3D wall objects (always hidden so the scene is 100% 2D sprites)")]
        public GameObject[] placeholder3DWallObjects;

        [Header("2. Corridor Backdrop 2D Sprite (Behind the Doorway)")]
        [Tooltip("Drop your artist's 2D Corridor Sprite here (dark/default). Leave empty to use the generated 2D Corridor Sprite.")]
        public Sprite corridorBackdropSprite;

        [Tooltip("Optional: Drop a separate 'Lit' 2D Corridor Sprite here if your artist drew a hand-lit version for when 'F' is pressed")]
        public Sprite corridorLitSprite;

        [Tooltip("The 2D SpriteRenderer placed behind the doorway opening")]
        public SpriteRenderer corridorSpriteRenderer;

        [Tooltip("World width and height (in meters) to auto-fit the 2D corridor backdrop")]
        public Vector2 corridorTargetSize = new Vector2(2.54f, 3.30f);

        [Tooltip("Legacy 3D corridor tunnel object (always hidden so the scene is 100% 2D sprites)")]
        public GameObject placeholder3DCorridorObject;

        [Header("3. Doorway Blindspot Animatronic 2D Sprite")]
        [Tooltip("Drop a 2D Animatronic Sprite here to preview or display an animatronic standing in the doorway blindspot")]
        public Sprite blindspotAnimatronicSprite;

        [Tooltip("The 2D SpriteRenderer positioned inside the corridor right behind the door shutter")]
        public SpriteRenderer blindspotAnimatronicRenderer;

        [Tooltip("World width and height (in meters) to auto-fit the animatronic sprite")]
        public Vector2 animatronicTargetSize = new Vector2(1.85f, 2.55f);
    }

    /// <summary>
    /// Section 4.1 / 7.2: 100% 2D Hand-Drawn Sprite Office Art Manager.
    /// Ensures EVERY visual surface in the Office (4 Walls with doorway cutouts, 4 Corridors,
    /// 4 Door Shutters, 4 Doorway Animatronics, Desk, Floor, Ceiling) is rendered strictly
    /// as a 2D SpriteRenderer with zero 3D cube primitives.
    /// </summary>
    [ExecuteAlways]
    public class OfficeArtManager : MonoBehaviour
    {
        [Header("Directional 2D Wall & Corridor Slots (0=Left, 1=Center, 2=Right, 3=Rear)")]
        [SerializeField] private DirectionalWallArtSlot[] _wallSlots = new DirectionalWallArtSlot[4];

        [Header("Desk, Floor & Ceiling 2D Sprites")]
        [Tooltip("Optional 2D Sprite for the security desk")]
        [SerializeField] private Sprite _deskSprite;
        [SerializeField] private SpriteRenderer _deskSpriteRenderer;
        [SerializeField] private Vector2 _deskTargetSize = new Vector2(2.30f, 0.44f);
        [SerializeField] private GameObject _placeholder3DDesk;

        [Header("Tabletop Props (office.table.1)")]
        [SerializeField] private Sprite _deskLampSprite;
        [SerializeField] private SpriteRenderer _deskLampRenderer;
        [SerializeField] private Sprite _deskClockSprite;
        [SerializeField] private SpriteRenderer _deskClockRenderer;
        [SerializeField] private Sprite _deskPlushieSprite;
        [SerializeField] private SpriteRenderer _deskPlushieRenderer;
        [SerializeField] private Sprite _deskMonitorSprite;
        [SerializeField] private SpriteRenderer _deskMonitorRenderer;

        [Tooltip("Optional 2D Sprite for the office floor")]
        [SerializeField] private Sprite _floorSprite;
        [SerializeField] private SpriteRenderer _floorSpriteRenderer;
        [SerializeField] private Vector2 _floorTargetSize = new Vector2(10.0f, 10.0f);
        [SerializeField] private GameObject _placeholder3DFloor;

        [Tooltip("Optional 2D Sprite for the office ceiling")]
        [SerializeField] private Sprite _ceilingSprite;
        [SerializeField] private SpriteRenderer _ceilingSpriteRenderer;
        [SerializeField] private Vector2 _ceilingTargetSize = new Vector2(10.0f, 10.0f);
        [SerializeField] private GameObject _placeholder3DCeiling;

        [Header("Dark Room 2D Sprites (Assets/Sprites/darkroom/)")]
        [SerializeField] private Sprite _darkRoomSideWallSprite;
        [SerializeField] private Sprite _darkRoomFrontWallSprite;
        [SerializeField] private Sprite _darkRoomFloorSprite;
        [SerializeField] private Sprite _darkRoomCeilingSprite;

        [Header("2D Lighting & Hallway Flashlight ('F' Key) Tint")]
        [Tooltip("Color tint of the corridor when the 'F' Hallway Light is OFF")]
        [SerializeField] private Color _corridorDarkTint = new Color(0.18f, 0.20f, 0.26f, 1.0f);

        [Tooltip("Color tint of the doorway animatronic when the 'F' Hallway Light is OFF (completely hidden — alpha 0)")]
        [SerializeField] private Color _animatronicSilhouetteTint = new Color(0f, 0f, 0f, 0f);

        [Tooltip("Color tint of the corridor & blindspot animatronic when the 'F' Hallway Light is ON")]
        [SerializeField] private Color _corridorLitTint = Color.white;

        [Tooltip("Subtle FNAF-style fluorescent flicker when the hallway light is held on")]
        [SerializeField] private bool _enableFluorescentFlicker = true;

        [Tooltip("Ambient brightness of the 4 inner office walls")]
        [SerializeField] private Color _officeInteriorTint = new Color(0.88f, 0.88f, 0.94f, 1.0f);

        public static OfficeArtManager Instance { get; private set; }
        public DirectionalWallArtSlot[] WallSlots => _wallSlots;

        // =========================================================================
        // CENTRAL OFFICE (ORIGINAL 10x10 4-DIRECTION ROOM — UNCHANGED)
        // + 4 DARK INTERMEDIATE ROOMS (3-DIRECTION DEPTH ROOMS BEHIND EACH ARCHWAY)
        // =========================================================================
        public static readonly Vector3[] OfficeWallPositions =
        {
            new Vector3(-4.82f, 1.75f,  0.00f), // 0: Left (Erle)
            new Vector3( 0.00f, 1.75f,  4.82f), // 1: Center (Tyler)
            new Vector3( 4.82f, 1.75f,  0.00f), // 2: Right (Orville)
            new Vector3( 0.00f, 1.75f, -4.82f)  // 3: Rear (Sandy)
        };

        public static readonly Quaternion[] OfficeWallRotations =
        {
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f,   0f, 0f),
            Quaternion.Euler(0f,  90f, 0f),
            Quaternion.Euler(0f, 180f, 0f)
        };

        public static readonly Vector3[] CardinalDirections =
        {
            Vector3.left,    // 0: Left (Erle)
            Vector3.forward, // 1: Center (Tyler)
            Vector3.right,   // 2: Right (Orville)
            Vector3.back     // 3: Rear (Sandy)
        };

        // Dark Room spatial constants (extending from d=4.85m to d=10.10m beyond each Central Office archway)
        public const float DarkRoomStartDist = 4.85f;
        public const float DarkRoomFrontWallDist = 10.10f;
        public const float DarkRoomHalfWidth = 2.55f;
        public const float DarkRoomCameraStandDist = 5.45f; // Standing inside entrance looking down 4.65m of depth
        public const float DarkRoomDoorShutterDist = 10.22f;
        public const float DarkRoomAnimatronicDist = 7.35f; // Looming close (~1.90m from camera inside Dark Room)
        public const float DarkRoomCorridorDist = 10.34f;
        public const float DarkRoomCorridorY = 1.52f;
        public static readonly Vector2 DarkRoomCorridorSize = new Vector2(3.15f, 3.55f);

        public static Vector3 GetDarkRoomCameraPosition(int doorIndex)
        {
            int idx = Mathf.Clamp(doorIndex, 0, 3);
            Vector3 dir = CardinalDirections[idx];
            return new Vector3(dir.x * DarkRoomCameraStandDist, 1.60f, dir.z * DarkRoomCameraStandDist);
        }

        private class DarkRoomVisualSet
        {
            public SpriteRenderer leftWall;
            public SpriteRenderer rightWall;
            public SpriteRenderer frontWall;
            public SpriteRenderer floor;
            public SpriteRenderer ceiling;
        }

        private readonly DarkRoomVisualSet[] _darkRooms = new DarkRoomVisualSet[4];
        private readonly bool[] _lastLightStates = new bool[4];
        private readonly bool[] _doorwayShatteredFlags = new bool[4];
        private readonly SpriteRenderer[] _doorwayShatteredOverlays = new SpriteRenderer[4];
        private bool _lightingInitialized = false;

        // Real movable conical flashlight beam shader state (DarkRoomFlashlightSprite.shader)
        private static readonly int FlashOriginProp = Shader.PropertyToID("_DarkRoomFlashOrigin");
        private static readonly int FlashDirProp    = Shader.PropertyToID("_DarkRoomFlashDir");
        private static readonly int FlashParamsProp = Shader.PropertyToID("_DarkRoomFlashParams");
        private static readonly int FlashColorProp  = Shader.PropertyToID("_DarkRoomFlashColor");
        private static Material _cachedFlashlightMaterial;

        private Vector3 _smoothedFlashDir = Vector3.forward;
        private bool _wasFlashlightActiveLastFrame = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFlashlightMaterialCache()
        {
            _cachedFlashlightMaterial = null;
        }

        private static Material GetOrLoadFlashlightMaterial()
        {
            if (_cachedFlashlightMaterial != null) return _cachedFlashlightMaterial;
            _cachedFlashlightMaterial = Resources.Load<Material>("DarkRoomFlashlightSprite");
            if (_cachedFlashlightMaterial == null)
            {
                var sh = Shader.Find("Tylerland/DarkRoomFlashlightSprite");
                if (sh != null) _cachedFlashlightMaterial = new Material(sh);
            }
            return _cachedFlashlightMaterial;
        }

        public static void ApplyFlashlightMaterial(SpriteRenderer sr)
        {
            if (sr == null) return;
            var mat = GetOrLoadFlashlightMaterial();
            if (mat != null && sr.sharedMaterial != mat)
            {
                sr.sharedMaterial = mat;
            }
        }

        private void OnEnable()
        {
            Instance = this;
            EnsureFourSlotsInitialized();
            if (!Application.isPlaying)
            {
                ApplyAllArt();
            }
            else
            {
                Tylerland.Core.GameEvents.OnAnimatronicStageChanged += HandleAnimatronicStageChanged;
                Tylerland.Core.GameEvents.OnNightStarted += HandleNightStarted;
            }
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
            {
                Tylerland.Core.GameEvents.OnAnimatronicStageChanged -= HandleAnimatronicStageChanged;
                Tylerland.Core.GameEvents.OnNightStarted -= HandleNightStarted;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            EnsureFourSlotsInitialized();
            if (Application.isPlaying)
            {
                EnsureRuntime2DSpriteRenderersExist();
                ApplyAllArt();
            }
        }

        private void Start()
        {
            if (Application.isPlaying)
            {
                SyncDoorwayAnimatronicSprites();
                _lightingInitialized = false;
                UpdateCorridorLighting();
                UpdateDarkRoomFlashlightBeam();
            }
        }

        private void OnValidate()
        {
            EnsureFourSlotsInitialized();
            ApplyAllArt();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            UpdateCorridorLighting();
            UpdateDarkRoomFlashlightBeam();
        }

        private void HandleAnimatronicStageChanged(string animatronicId, int oldStage, int newStage)
        {
            SyncDoorwayAnimatronicSprites();
        }

        private void HandleNightStarted(int night)
        {
            SyncDoorwayAnimatronicSprites();
        }

        private void EnsureFourSlotsInitialized()
        {
            if (_wallSlots == null || _wallSlots.Length != 4)
            {
                var old = _wallSlots;
                _wallSlots = new DirectionalWallArtSlot[4];
                if (old != null)
                {
                    for (int i = 0; i < Mathf.Min(4, old.Length); i++)
                    {
                        _wallSlots[i] = old[i];
                    }
                }
            }

            string[] names =
            {
                "0. Left Wall & Corridor (Erle the Eagle)",
                "1. Center Wall & Corridor (Tyler the Lion)",
                "2. Right Wall & Corridor (Orville the Orca)",
                "3. Rear Wall & Corridor (Sandy the Snake)"
            };

            for (int i = 0; i < 4; i++)
            {
                if (_wallSlots[i] == null) _wallSlots[i] = new DirectionalWallArtSlot();
                _wallSlots[i].directionName = names[i];
            }
        }

        /// <summary>
        /// Ensures that even if the user runs an older scene without re-running the Setup Menu,
        /// all 4 directional 2D SpriteRenderers (Wall, Corridor, and Doorway Blindspot Animatronic)
        /// exist and are properly positioned so animatronics are ALWAYS visible at the doors.
        /// </summary>
        private void EnsureRuntime2DSpriteRenderersExist()
        {
            Transform root = transform.parent != null ? transform.parent : transform;
            Transform layerRoot = root.Find("Office_2DSprite_Layers");
            if (layerRoot == null)
            {
                var go = new GameObject("Office_2DSprite_Layers");
                go.transform.SetParent(root, false);
                layerRoot = go.transform;
            }

            Quaternion[] viewRotations =
            {
                Quaternion.Euler(0, -90f, 0),
                Quaternion.Euler(0, 0f, 0),
                Quaternion.Euler(0, 90f, 0),
                Quaternion.Euler(0, 180f, 0)
            };

            Vector3[] wall2DPositions =
            {
                new Vector3(-4.82f, 1.75f, 0f),
                new Vector3(0f, 1.75f, 4.82f),
                new Vector3(4.82f, 1.75f, 0f),
                new Vector3(0f, 1.75f, -4.82f)
            };

            Vector3[] animatronic2DPositions =
            {
                new Vector3(-5.15f, 1.42f, 0f),
                new Vector3(0f, 1.42f, 5.15f),
                new Vector3(5.15f, 1.42f, 0f),
                new Vector3(0f, 1.42f, -5.15f)
            };

            Vector3[] corridor2DPositions =
            {
                new Vector3(-5.65f, 1.29f, 0f),
                new Vector3(0f, 1.29f, 5.65f),
                new Vector3(5.65f, 1.29f, 0f),
                new Vector3(0f, 1.29f, -5.65f)
            };

            string[] dirLabels = { "Left_Erle", "Center_Tyler", "Right_Orville", "Rear_Sandy" };

            for (int i = 0; i < 4; i++)
            {
                var slot = _wallSlots[i];
                Vector3 dir = CardinalDirections[i];

                if (slot.wallSpriteRenderer == null)
                {
                    var wallObj = new GameObject($"Wall_2DSprite_{dirLabels[i]}");
                    wallObj.transform.SetParent(layerRoot, false);
                    slot.wallSpriteRenderer = wallObj.AddComponent<SpriteRenderer>();
                }
                // Keep Central Office walls strictly at their ORIGINAL 10x10 coordinates
                slot.wallSpriteRenderer.transform.localPosition = OfficeWallPositions[i];
                slot.wallSpriteRenderer.transform.localRotation = OfficeWallRotations[i];
                slot.wallSpriteRenderer.sortingOrder = 10;

                if (slot.blindspotAnimatronicRenderer == null)
                {
                    var animObj = new GameObject($"Blindspot_Animatronic_2DSprite_{dirLabels[i]}");
                    animObj.transform.SetParent(layerRoot, false);
                    slot.blindspotAnimatronicRenderer = animObj.AddComponent<SpriteRenderer>();
                }
                // Place breached animatronic inside the depth of the Dark Room!
                slot.blindspotAnimatronicRenderer.transform.localPosition = new Vector3(dir.x * DarkRoomAnimatronicDist, 1.42f, dir.z * DarkRoomAnimatronicDist);
                slot.blindspotAnimatronicRenderer.transform.localRotation = OfficeWallRotations[i];
                slot.blindspotAnimatronicRenderer.sortingOrder = 6;

                if (slot.corridorSpriteRenderer == null)
                {
                    var corrObj = new GameObject($"Corridor_Backdrop_2DSprite_{dirLabels[i]}");
                    corrObj.transform.SetParent(layerRoot, false);
                    slot.corridorSpriteRenderer = corrObj.AddComponent<SpriteRenderer>();
                }
                // Place corridor backdrop directly behind the Dark Room's far iron doorway so it fills the entire opening
                slot.corridorSpriteRenderer.transform.localPosition = new Vector3(dir.x * DarkRoomCorridorDist, DarkRoomCorridorY, dir.z * DarkRoomCorridorDist);
                slot.corridorSpriteRenderer.transform.localRotation = OfficeWallRotations[i];
                slot.corridorSpriteRenderer.sortingOrder = 0;

                // Ensure the 3-direction depth Dark Room chamber exists behind this archway
                EnsureDarkRoomDepthChamber(layerRoot, i, dirLabels[i]);
            }

            // Ensure the 4 physical in-world door and light button panels exist inside each Dark Room beside the iron door
            DoorWallButtonPanel.EnsureAllFourButtonPanelsExist(layerRoot);
            AlignDarkRoomDoorsAndPanels();

            // Ensure the tabletop prop child renderers exist under SecurityDesk_2DSprite
            EnsureDeskTabletopRenderersExist();

            // Hide any stray legacy 3D MeshRenderers in the office environment
            if (root != null)
            {
                var allMeshes = root.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var mr in allMeshes)
                {
                    mr.enabled = false;
                }
            }
        }

        /// <summary>
        /// Continuously syncs the 2D Animatronic Sprite standing in each doorway (0..3)
        /// with AnimatronicManager so that whenever an animatronic leaves its camera room,
        /// it is immediately visible standing in that doorway!
        /// </summary>
        private static readonly string[] DoorOwnerIds = { "erle", "tyler", "orville", "sandy" };

        private bool IsHallwayLightOn(int doorIndex)
        {
            if (DoorSystemManager.HasInstance)
            {
                var door = DoorSystemManager.Instance.GetDoor(doorIndex);
                if (door != null) return door.IsLightOn;
            }
            return false;
        }

        private void SyncDoorwayAnimatronicSprites()
        {
            if (!AnimatronicManager.HasInstance || _wallSlots == null) return;

            for (int i = 0; i < 4 && i < _wallSlots.Length; i++)
            {
                var slot = _wallSlots[i];
                if (slot == null || slot.blindspotAnimatronicRenderer == null) continue;

                var attacker = AnimatronicManager.Instance.GetAnimatronicAtDoorBlindspot(i);
                if (attacker != null && attacker.Config != null)
                {
                    bool isShatteredOnly = attacker.IsShattered && !attacker.IsNightmare;
                    _doorwayShatteredFlags[i] = isShatteredOnly;
                    Sprite targetSprite = attacker.Config.GetBlindspotSpriteForDamage(attacker.IsNightmare ? 1 : 0);

                    // If Vessel / True Vessel Boss is mimicking this door, use the mimicked character's Nightmare doorway sprite
                    if (targetSprite == null && attacker.AnimatronicId.Equals("boss", StringComparison.OrdinalIgnoreCase))
                    {
                        var mimicked = AnimatronicManager.Instance.GetAnimatronic(DoorOwnerIds[i]);
                        if (mimicked != null && mimicked.Config != null)
                        {
                            targetSprite = mimicked.Config.GetBlindspotSpriteForDamage(1);
                        }
                    }

                    if (targetSprite == null)
                    {
                        targetSprite = Procedural2DSpriteFactory.GetOrCreateAnimatronic2DSprite(
                            attacker.AnimatronicId,
                            attacker.Config.themeColor,
                            attacker.IsNightmare ? 1 : 0,
                            1.0f
                        );
                    }

                    if (slot.blindspotAnimatronicRenderer.sprite != targetSprite)
                    {
                        slot.blindspotAnimatronicSprite = targetSprite;
                        slot.blindspotAnimatronicRenderer.sprite = targetSprite;
                        if (targetSprite != null)
                        {
                            FitSpriteRendererToSize(slot.blindspotAnimatronicRenderer, slot.animatronicTargetSize);
                        }
                    }

                    // Completely hidden (not even a shadow) unless the hallway flashlight is ON!
                    bool lit = IsHallwayLightOn(i);
                    slot.blindspotAnimatronicRenderer.enabled = lit && targetSprite != null;
                    UpdateDoorwayShatteredVisuals(i, slot.blindspotAnimatronicRenderer, lit && targetSprite != null);
                }
                else
                {
                    _doorwayShatteredFlags[i] = false;
                    slot.blindspotAnimatronicSprite = null;
                    slot.blindspotAnimatronicRenderer.sprite = null;
                    slot.blindspotAnimatronicRenderer.enabled = false;
                    UpdateDoorwayShatteredVisuals(i, slot.blindspotAnimatronicRenderer, false);
                }
            }
        }

        /// <summary>
        /// Applies 2D Sprites to all 4 walls, 4 corridors, 4 doorway blindspots, desk, floor, and ceiling.
        /// Uses artist's custom 2D sprites if assigned, or generated 2D sprites otherwise.
        /// </summary>
        [ContextMenu("Apply All 2D Sprites Now")]
        public void ApplyAllArt()
        {
            LoadDuvarlarSprites();

            Color[] wallTints =
            {
                new Color(0.36f, 0.33f, 0.24f, 1f), // 0: Left (Erle - Sheriff Gold-Gray)
                new Color(0.38f, 0.30f, 0.28f, 1f), // 1: Center (Tyler - Stage Crimson-Gray)
                new Color(0.24f, 0.34f, 0.42f, 1f), // 2: Right (Orville - Medical Blue-Gray)
                new Color(0.26f, 0.36f, 0.28f, 1f)  // 3: Rear (Sandy - Maintenance Green-Gray)
            };

            if (_wallSlots != null)
            {
                for (int i = 0; i < _wallSlots.Length; i++)
                {
                    var slot = _wallSlots[i];
                    if (slot == null) continue;

                    Color dirTint = wallTints[Mathf.Clamp(i, 0, 3)];

                    // 1. Office Wall 2D Sprite (with transparent doorway cutout)
                    if (slot.wallSpriteRenderer != null)
                    {
                        Sprite activeWall = slot.wallSprite != null
                            ? slot.wallSprite
                            : Procedural2DSpriteFactory.GetOrCreateWallSprite(i, dirTint);

                        slot.wallSpriteRenderer.sprite = activeWall;
                        slot.wallSpriteRenderer.color = _officeInteriorTint;
                        if (activeWall != null)
                        {
                            FitSpriteRendererToSize(slot.wallSpriteRenderer, slot.wallTargetSize);
                        }
                    }

                    // Always hide 3D wall cubes — everything is 100% 2D Sprites
                    if (slot.placeholder3DWallObjects != null)
                    {
                        foreach (var obj in slot.placeholder3DWallObjects)
                        {
                            if (obj != null)
                            {
                                var mr = obj.GetComponent<MeshRenderer>();
                                if (mr != null) mr.enabled = false;
                            }
                        }
                    }

                    // 2. Corridor Backdrop 2D Sprite (oversized slightly behind doorway so it fills the entire frame edge-to-edge)
                    if (slot.corridorSpriteRenderer != null)
                    {
                        Vector3 corrPos = slot.corridorSpriteRenderer.transform.localPosition;
                        corrPos.y = DarkRoomCorridorY;
                        slot.corridorSpriteRenderer.transform.localPosition = corrPos;
                        slot.corridorTargetSize = DarkRoomCorridorSize;

                        Sprite activeCorridor = slot.corridorBackdropSprite != null
                            ? slot.corridorBackdropSprite
                            : Procedural2DSpriteFactory.GetOrCreateCorridorSprite(i, dirTint);

                        slot.corridorSpriteRenderer.sprite = activeCorridor;
                        if (activeCorridor != null)
                        {
                            FitSpriteRendererToSize(slot.corridorSpriteRenderer, slot.corridorTargetSize);
                        }
                    }

                    // Always hide 3D corridor tunnel meshes — everything is 100% 2D Sprites
                    if (slot.placeholder3DCorridorObject != null)
                    {
                        var renderers = slot.placeholder3DCorridorObject.GetComponentsInChildren<MeshRenderer>(true);
                        foreach (var mr in renderers)
                        {
                            mr.enabled = false;
                        }
                    }

                    // 3. Blindspot Animatronic 2D Sprite
                    if (slot.blindspotAnimatronicRenderer != null)
                    {
                        slot.blindspotAnimatronicRenderer.sprite = slot.blindspotAnimatronicSprite;
                        if (slot.blindspotAnimatronicSprite != null)
                        {
                            FitSpriteRendererToSize(slot.blindspotAnimatronicRenderer, slot.animatronicTargetSize);
                        }
                    }
                }
            }

            // 4. Desk 2D Sprite + Tabletop Props (Lamp, Clock, Plushie, CRT Monitor) — ORIGINAL CENTRAL OFFICE POSITION
            if (_deskSpriteRenderer != null)
            {
                if (Mathf.Abs(_deskSpriteRenderer.transform.localPosition.x) < 0.5f || _deskSpriteRenderer.transform.localPosition.z < 0f)
                {
                    _deskSpriteRenderer.transform.localPosition = new Vector3(1.35f, 0.50f, 2.30f);
                }
                _deskSpriteRenderer.transform.localRotation = Quaternion.identity;

                Sprite activeDesk = _deskSprite != null
                    ? _deskSprite
                    : Procedural2DSpriteFactory.GetOrCreateDeskSprite();

                _deskSpriteRenderer.sprite = activeDesk;
                _deskSpriteRenderer.color = _officeInteriorTint;
                _deskSpriteRenderer.sortingOrder = 20;

                if (_deskSprite != null)
                {
                    Vector2 deskBounds = _deskSprite.bounds.size;
                    float targetWidth = _deskTargetSize.x > 0.5f ? _deskTargetSize.x : 2.30f;
                    float uniformScale = deskBounds.x > 0.001f ? (targetWidth / deskBounds.x) : 0.3898f;
                    _deskSpriteRenderer.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
                }
                else if (activeDesk != null)
                {
                    FitSpriteRendererToSize(_deskSpriteRenderer, _deskTargetSize);
                }

                ApplyDeskTabletopProps();
            }
            if (_placeholder3DDesk != null)
            {
                var renderers = _placeholder3DDesk.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var mr in renderers) mr.enabled = false;
            }

            // 5. Floor 2D Sprite
            if (_floorSpriteRenderer != null)
            {
                Sprite activeFloor = _floorSprite != null
                    ? _floorSprite
                    : Procedural2DSpriteFactory.GetOrCreateCheckerFloorSprite(new Color(0.18f, 0.18f, 0.22f), new Color(0.11f, 0.11f, 0.14f));

                _floorSpriteRenderer.sprite = activeFloor;
                _floorSpriteRenderer.color = _officeInteriorTint;
                if (activeFloor != null)
                {
                    FitSpriteRendererToSize(_floorSpriteRenderer, _floorTargetSize);
                }
            }
            if (_placeholder3DFloor != null)
            {
                var mr = _placeholder3DFloor.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }

            // 6. Ceiling 2D Sprite
            if (_ceilingSpriteRenderer != null)
            {
                Sprite activeCeiling = _ceilingSprite != null
                    ? _ceilingSprite
                    : Procedural2DSpriteFactory.GetOrCreateCheckerFloorSprite(new Color(0.14f, 0.14f, 0.17f), new Color(0.10f, 0.10f, 0.12f));

                _ceilingSpriteRenderer.sprite = activeCeiling;
                _ceilingSpriteRenderer.color = _officeInteriorTint;
                _ceilingSpriteRenderer.sortingOrder = 11;
                if (activeCeiling != null)
                {
                    FitSpriteRendererToSize(_ceilingSpriteRenderer, _ceilingTargetSize);
                }
            }
            if (_placeholder3DCeiling != null)
            {
                var mr = _placeholder3DCeiling.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }

            // Restore Central Office floor/ceiling to exact original center if shifted, and sync the 4 Dark Room depth chambers
            if (_floorSpriteRenderer != null) _floorSpriteRenderer.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            if (_ceilingSpriteRenderer != null) _ceilingSpriteRenderer.transform.localPosition = new Vector3(0f, 3.39f, 0f);
            AlignDarkRoomDoorsAndPanels();
        }

        /// <summary>
        /// Builds a real 3D-depth Dark Intermediate Room extending behind each of the 4 Central Office archways.
        /// Inside each Dark Room, the player sees 3 visible directions simultaneously (Left Wall, Center Far Iron Door Wall,
        /// Right Wall) plus Floor and Ceiling with real perspective depth — and CANNOT turn their head in place.
        /// </summary>
        private void EnsureDarkRoomDepthChamber(Transform layerRoot, int doorIndex, string dirLabel)
        {
            string roomName = $"DarkRoom_DepthChamber_{doorIndex}_{dirLabel}";
            Transform chamber = layerRoot.Find(roomName);
            if (chamber == null)
            {
                var go = new GameObject(roomName);
                go.transform.SetParent(layerRoot, false);
                chamber = go.transform;
            }

            Vector3 dir = CardinalDirections[doorIndex];
            Quaternion rot = OfficeWallRotations[doorIndex];
            float roomLen = DarkRoomFrontWallDist - DarkRoomStartDist; // 5.25m deep
            float midDist = (DarkRoomStartDist + DarkRoomFrontWallDist) * 0.5f; // 7.475m
            float roomWidth = DarkRoomHalfWidth * 2f; // 5.10m wide

            // Root the chamber at the mid-depth floor point, oriented facing outward along direction i
            chamber.localPosition = new Vector3(dir.x * midDist, 0f, dir.z * midDist);
            chamber.localRotation = rot;

            var set = _darkRooms[doorIndex] ?? new DarkRoomVisualSet();
            _darkRooms[doorIndex] = set;

            // Resolve artist darkroom sprites (darkroom.wall1, darkroom.wall2, darkroom.floor, darkroom.celling)
            // with Resources ShopUIArtConfig fallback for Standalone Builds and procedural fallback if unassigned.
            var artCfg = ShopUIArtConfig.LoadOrResolve();
            Sprite frontWallSpr = _darkRoomFrontWallSprite != null ? _darkRoomFrontWallSprite : (artCfg != null ? artCfg.darkRoomFrontWall : null);
            Sprite sideWallSpr  = _darkRoomSideWallSprite  != null ? _darkRoomSideWallSprite  : (artCfg != null ? artCfg.darkRoomSideWall  : null);
            Sprite floorSpr     = _darkRoomFloorSprite     != null ? _darkRoomFloorSprite     : (artCfg != null ? artCfg.darkRoomFloor     : null);
            Sprite ceilSpr      = _darkRoomCeilingSprite   != null ? _darkRoomCeilingSprite   : (artCfg != null ? artCfg.darkRoomCeiling   : null);

            if (frontWallSpr == null) frontWallSpr = Procedural2DSpriteFactory.GetOrCreateDarkRoomFrontWallPlaceholder(doorIndex);
            if (sideWallSpr == null)  sideWallSpr  = Procedural2DSpriteFactory.GetOrCreateDarkRoomSideWallPlaceholder(doorIndex);
            if (floorSpr == null)     floorSpr     = Procedural2DSpriteFactory.GetOrCreateDarkRoomFloorOrCeilingPlaceholder(isCeiling: false);
            if (ceilSpr == null)      ceilSpr      = Procedural2DSpriteFactory.GetOrCreateDarkRoomFloorOrCeilingPlaceholder(isCeiling: true);

            // 1. Center / Far Front Wall (darkroom.wall2 has a 20.6% doorway cutout -> 9.80m width yields exact 2.02m doorway)
            set.frontWall = EnsureDarkRoomSurface(chamber, "DarkRoom_FrontWall",
                new Vector3(0f, 1.75f, roomLen * 0.5f),
                Quaternion.identity,
                frontWallSpr,
                new Vector2(9.80f, 3.50f),
                sortingOrder: 5);

            // 2. Left Side Wall (visible direction #1 on the left in perspective depth)
            set.leftWall = EnsureDarkRoomSurface(chamber, "DarkRoom_LeftWall",
                new Vector3(-DarkRoomHalfWidth, 1.75f, 0f),
                Quaternion.Euler(0f, -90f, 0f),
                sideWallSpr,
                new Vector2(roomLen + 0.15f, 3.50f),
                sortingOrder: 7);

            // 3. Right Side Wall (visible direction #3 on the right in perspective depth)
            set.rightWall = EnsureDarkRoomSurface(chamber, "DarkRoom_RightWall",
                new Vector3(DarkRoomHalfWidth, 1.75f, 0f),
                Quaternion.Euler(0f, 90f, 0f),
                sideWallSpr,
                new Vector2(roomLen + 0.15f, 3.50f),
                sortingOrder: 7);

            // 4. Dark Room Floor (real perspective depth lines)
            set.floor = EnsureDarkRoomSurface(chamber, "DarkRoom_Floor",
                new Vector3(0f, 0.01f, 0f),
                Quaternion.Euler(90f, 0f, 0f),
                floorSpr,
                new Vector2(roomWidth + 0.25f, roomLen + 0.25f),
                sortingOrder: 1);

            // 5. Dark Room Ceiling (sortingOrder 8 keeps the rising iron door shutter cleanly hidden behind ceiling & front wall)
            set.ceiling = EnsureDarkRoomSurface(chamber, "DarkRoom_Ceiling",
                new Vector3(0f, 3.39f, 0f),
                Quaternion.Euler(-90f, 0f, 0f),
                ceilSpr,
                new Vector2(roomWidth + 0.25f, roomLen + 0.25f),
                sortingOrder: 8);

            ApplyDarkRoomTint(doorIndex, isLightOn: false);
        }

        private static SpriteRenderer EnsureDarkRoomSurface(
            Transform parent,
            string childName,
            Vector3 localPos,
            Quaternion localRot,
            Sprite sprite,
            Vector2 targetSize,
            int sortingOrder)
        {
            Transform t = parent.Find(childName);
            if (t == null)
            {
                var go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                t = go.transform;
            }
            t.localPosition = localPos;
            t.localRotation = localRot;

            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            ApplyFlashlightMaterial(sr);
            if (sprite != null)
            {
                FitSpriteRendererToSize(sr, targetSize);
            }
            return sr;
        }

        private void ApplyDarkRoomTint(int doorIndex, bool isLightOn, float flicker = 1f)
        {
            if (doorIndex < 0 || doorIndex >= _darkRooms.Length) return;
            var set = _darkRooms[doorIndex];
            if (set == null) return;

            if (GetOrLoadFlashlightMaterial() != null)
            {
                // World-space spotlight shader handles dim ambient + movable circular flashlight cone directly
                Color neutral = Color.white;
                if (set.frontWall != null) { ApplyFlashlightMaterial(set.frontWall); set.frontWall.color = neutral; }
                if (set.leftWall != null)  { ApplyFlashlightMaterial(set.leftWall);  set.leftWall.color = neutral; }
                if (set.rightWall != null) { ApplyFlashlightMaterial(set.rightWall); set.rightWall.color = neutral; }
                if (set.floor != null)     { ApplyFlashlightMaterial(set.floor);     set.floor.color = neutral; }
                if (set.ceiling != null)   { ApplyFlashlightMaterial(set.ceiling);   set.ceiling.color = neutral; }
                return;
            }

            // darkroom.* sprites are already painted dark/grungy: keep deeply dim when OFF, full crisp brightness when Flashlight ON
            Color darkWall = new Color(0.24f, 0.24f, 0.27f, 1f);
            Color darkFloor = new Color(0.20f, 0.20f, 0.23f, 1f);
            Color litWall = Color.Lerp(new Color(0.68f, 0.68f, 0.72f, 1f), Color.white, flicker);
            Color litFloor = Color.Lerp(new Color(0.60f, 0.60f, 0.64f, 1f), Color.white, flicker);

            Color wCol = isLightOn ? litWall : darkWall;
            Color fCol = isLightOn ? litFloor : darkFloor;

            if (set.frontWall != null) set.frontWall.color = wCol;
            if (set.leftWall != null) set.leftWall.color = wCol;
            if (set.rightWall != null) set.rightWall.color = wCol;
            if (set.floor != null) set.floor.color = fCol;
            if (set.ceiling != null) set.ceiling.color = fCol;
        }

        /// <summary>
        /// Drives a real world-space movable circular flashlight cone inside the Dark Room following the mouse cursor.
        /// </summary>
        private void UpdateDarkRoomFlashlightBeam()
        {
            // 0.055 Linear (~0.25 sRGB) preserves the exact original Dark Room dim look when OFF and outside the cone
            const float baseDarkAmbient = 0.055f;
            Color beamColor = new Color(1.00f, 0.96f, 0.88f, baseDarkAmbient);

            // Focused realistic handheld spotlight cone:
            // 10 deg bright hotspot, 18 deg smooth rim, 28 deg soft penumbra spill, 12m range
            Vector4 coneParams = new Vector4(
                Mathf.Cos(10.0f * Mathf.Deg2Rad),
                Mathf.Cos(18.0f * Mathf.Deg2Rad),
                Mathf.Cos(28.0f * Mathf.Deg2Rad),
                12.0f);

            int activeDoor = -1;
            if (PlayerViewController.HasInstance && PlayerViewController.Instance.IsFlashlightOn && PlayerViewController.Instance.IsAtDirectionalStation)
            {
                activeDoor = PlayerViewController.Instance.ActiveStationDoorIndex;
            }
            else if (DoorSystemManager.HasInstance)
            {
                for (int i = 0; i < 4; i++)
                {
                    var d = DoorSystemManager.Instance.GetDoor(i);
                    if (d != null && d.IsLightOn)
                    {
                        activeDoor = i;
                        break;
                    }
                }
            }

            if (activeDoor < 0)
            {
                _wasFlashlightActiveLastFrame = false;
                Shader.SetGlobalVector(FlashOriginProp, Vector4.zero);
                Shader.SetGlobalVector(FlashDirProp, new Vector4(0f, 0f, 1f, 0f));
                Shader.SetGlobalVector(FlashParamsProp, coneParams);
                Shader.SetGlobalVector(FlashColorProp, beamColor);
                return;
            }

            Camera cam = Camera.main;
            Vector3 origin;
            Vector3 forward;
            Vector3 right;
            Vector3 up;

            if (cam != null)
            {
                Transform ct = cam.transform;
                forward = ct.forward;
                right = ct.right;
                up = ct.up;
                origin = ct.position + right * 0.20f - up * 0.14f + forward * 0.10f;
            }
            else
            {
                Vector3 dir = CardinalDirections[Mathf.Clamp(activeDoor, 0, 3)];
                origin = GetDarkRoomCameraPosition(activeDoor);
                forward = dir;
                right = Vector3.Cross(Vector3.up, forward).normalized;
                up = Vector3.up;
            }

            // Smooth mouse cursor aiming across the Dark Room (converged onto the 4.65m front wall plane)
            Vector3 targetDir = forward;
            if (cam != null)
            {
                Vector2 mousePos = Mouse.current != null
                    ? Mouse.current.position.ReadValue()
                    : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

                Ray ray = cam.ScreenPointToRay(mousePos);
                Vector3 localDir = cam.transform.InverseTransformDirection(ray.direction);
                if (localDir.z > 0.05f)
                {
                    float lx = Mathf.Clamp(localDir.x / localDir.z, -1.15f, 1.15f);
                    float ly = Mathf.Clamp(localDir.y / localDir.z, -0.68f, 0.68f);
                    Vector3 clampedRayDir = cam.transform.TransformDirection(new Vector3(lx, ly, 1f).normalized);
                    Vector3 aimPoint = cam.transform.position + clampedRayDir * 4.65f;
                    targetDir = (aimPoint - origin).normalized;
                }
            }

            // Subtle organic handheld breathing sway
            float t = Time.time;
            targetDir = (targetDir + right * (Mathf.Sin(t * 1.9f) * 0.005f) + up * (Mathf.Cos(t * 2.4f) * 0.004f)).normalized;

            if (!_wasFlashlightActiveLastFrame)
            {
                _smoothedFlashDir = targetDir;
                _wasFlashlightActiveLastFrame = true;
            }
            else
            {
                _smoothedFlashDir = Vector3.Slerp(_smoothedFlashDir, targetDir, 1f - Mathf.Exp(-18f * Time.deltaTime)).normalized;
            }

            // Realistic bulb intensity + low-battery sputter below 20%
            float intensity = 1.0f;
            float batteryPct = PlayerViewController.HasInstance ? PlayerViewController.Instance.FlashlightBatteryPercent : 100f;
            if (!Tylerland.Core.AudioSettingsManager.ReduceFlashing)
            {
                float micro = Mathf.Lerp(0.96f, 1.02f, Mathf.PerlinNoise(t * 16f, activeDoor * 7.3f));
                intensity *= micro;
                if (batteryPct < 20f)
                {
                    float lowFactor = Mathf.Clamp01(batteryPct / 20f);
                    float sputter = Mathf.PerlinNoise(t * 30f, 3.1f) > (0.28f * (1f - lowFactor)) ? 1f : 0.35f;
                    intensity *= Mathf.Lerp(0.60f, 1.0f, lowFactor) * sputter;
                }
            }

            const float indirectBounce = 0.02f;

            Shader.SetGlobalVector(FlashOriginProp, new Vector4(origin.x, origin.y, origin.z, intensity));
            Shader.SetGlobalVector(FlashDirProp, new Vector4(_smoothedFlashDir.x, _smoothedFlashDir.y, _smoothedFlashDir.z, indirectBounce));
            Shader.SetGlobalVector(FlashParamsProp, coneParams);
            Shader.SetGlobalVector(FlashColorProp, beamColor);
        }

        /// <summary>
        /// Aligns each station's Iron Door Shutter, Blindspot Animatronic, Corridor Backdrop, and Wall Button Panel
        /// to the Dark Room's far iron doorway so the player physically walks INTO the Dark Room without clipping the door.
        /// Keeps all 4 Central Office walls strictly at their original 10x10 coordinates!
        /// </summary>
        public void AlignDarkRoomDoorsAndPanels()
        {
            if (_wallSlots != null)
            {
                for (int i = 0; i < 4 && i < _wallSlots.Length; i++)
                {
                    var slot = _wallSlots[i];
                    if (slot == null) continue;
                    Vector3 dir = CardinalDirections[i];

                    if (slot.wallSpriteRenderer != null)
                    {
                        slot.wallSpriteRenderer.transform.localPosition = OfficeWallPositions[i];
                        slot.wallSpriteRenderer.transform.localRotation = OfficeWallRotations[i];
                    }
                    if (slot.blindspotAnimatronicRenderer != null)
                    {
                        slot.blindspotAnimatronicRenderer.transform.localPosition = new Vector3(dir.x * DarkRoomAnimatronicDist, 1.42f, dir.z * DarkRoomAnimatronicDist);
                        slot.blindspotAnimatronicRenderer.transform.localRotation = OfficeWallRotations[i];
                        ApplyFlashlightMaterial(slot.blindspotAnimatronicRenderer);
                    }
                    if (slot.corridorSpriteRenderer != null)
                    {
                        slot.corridorSpriteRenderer.transform.localPosition = new Vector3(dir.x * DarkRoomCorridorDist, DarkRoomCorridorY, dir.z * DarkRoomCorridorDist);
                        slot.corridorSpriteRenderer.transform.localRotation = OfficeWallRotations[i];
                        slot.corridorTargetSize = DarkRoomCorridorSize;
                        ApplyFlashlightMaterial(slot.corridorSpriteRenderer);
                        if (slot.corridorSpriteRenderer.sprite != null)
                        {
                            FitSpriteRendererToSize(slot.corridorSpriteRenderer, DarkRoomCorridorSize);
                        }
                    }
                }
            }

            // Place the 4 moving Iron Door Shutters strictly BEHIND each Dark Room's far doorway (10.22m, sortingOrder 3)
            var doors = FindObjectsByType<DoorController>(FindObjectsSortMode.None);
            for (int i = 0; i < doors.Length; i++)
            {
                int idx = doors[i].DoorIndex;
                if (idx >= 0 && idx < 4)
                {
                    Vector3 dir = CardinalDirections[idx];
                    doors[i].transform.position = new Vector3(dir.x * DarkRoomDoorShutterDist, 0f, dir.z * DarkRoomDoorShutterDist);
                    var srs = doors[i].GetComponentsInChildren<SpriteRenderer>(true);
                    for (int s = 0; s < srs.Length; s++)
                    {
                        srs[s].sortingOrder = 3;
                        ApplyFlashlightMaterial(srs[s]);
                    }
                }
            }

            // Place the 4 physical Red/White button panels inside each Dark Room beside its far iron door
            Vector3 panelOffset = new Vector3(1.52f, -0.25f, -0.08f);
            var panels = FindObjectsByType<DoorWallButtonPanel>(FindObjectsSortMode.None);
            for (int i = 0; i < panels.Length; i++)
            {
                int idx = panels[i].DoorIndex;
                if (idx >= 0 && idx < 4)
                {
                    Vector3 dir = CardinalDirections[idx];
                    Vector3 farWallCenter = new Vector3(dir.x * DarkRoomFrontWallDist, 1.75f, dir.z * DarkRoomFrontWallDist);
                    panels[i].transform.position = farWallCenter + OfficeWallRotations[idx] * panelOffset;
                    panels[i].transform.rotation = OfficeWallRotations[idx];
                }
            }
        }

        private const string DuvarlarFolder = "Assets/Sprites/Duvarlar/";
        private const string RestOfOfficeFolder = "Assets/Sprites/the rest of the office/";
        private const string NewCorridorFolder = "Assets/Sprites/office.corridor.dark/";
        private const string DarkRoomFolder = "Assets/Sprites/darkroom/";
        private const string DeskSheetPath = "Assets/Sprites/office.table.1.png";

        /// <summary>
        /// Auto-assigns the artist sprites from Assets/Sprites (walls, floor, ceiling,
        /// corridors, and tabletop props) whenever serialized slots are empty (editor-side loader).
        /// </summary>
        private void LoadDuvarlarSprites()
        {
#if UNITY_EDITOR
            string[] wallFiles = { "spr_wall_left", "spr_wall_center", "spr_wall_right", "spr_wall_rear" };
            Sprite darkCorridor = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(NewCorridorFolder + "office.corridor.dark.png")
                ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(RestOfOfficeFolder + "spr_corridor_dark.png");
            Sprite litCorridor = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(NewCorridorFolder + "office.corridor.lit.png")
                ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(RestOfOfficeFolder + "spr_corridor_lit.png");

            if (_wallSlots != null)
            {
                for (int i = 0; i < _wallSlots.Length && i < wallFiles.Length; i++)
                {
                    if (_wallSlots[i] == null) continue;
                    if (_wallSlots[i].wallSprite == null)
                        _wallSlots[i].wallSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DuvarlarFolder + wallFiles[i] + ".png");
                    if (darkCorridor != null && (_wallSlots[i].corridorBackdropSprite == null || _wallSlots[i].corridorBackdropSprite.name == "spr_corridor_dark"))
                        _wallSlots[i].corridorBackdropSprite = darkCorridor;
                    if (litCorridor != null && (_wallSlots[i].corridorLitSprite == null || _wallSlots[i].corridorLitSprite.name == "spr_corridor_lit"))
                        _wallSlots[i].corridorLitSprite = litCorridor;
                }
            }
            if (_floorSprite == null)
                _floorSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DuvarlarFolder + "spr_floor.png");
            if (_ceilingSprite == null)
                _ceilingSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DuvarlarFolder + "spr_ceiling.png");

            if (_deskLampSprite == null) _deskLampSprite = LoadSubSprite(DeskSheetPath, "office.table.1_0");
            if (_deskClockSprite == null) _deskClockSprite = LoadSubSprite(DeskSheetPath, "office.table.1_1");
            if (_deskMonitorSprite == null) _deskMonitorSprite = LoadSubSprite(DeskSheetPath, "office.table.1_2");
            if (_deskPlushieSprite == null) _deskPlushieSprite = LoadSubSprite(DeskSheetPath, "office.table.1_3");
            if (_deskSprite == null) _deskSprite = LoadSubSprite(DeskSheetPath, "office.table.1_4");

            if (_darkRoomSideWallSprite == null)
                _darkRoomSideWallSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DarkRoomFolder + "darkroom.wall1.png");
            if (_darkRoomFrontWallSprite == null)
                _darkRoomFrontWallSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DarkRoomFolder + "darkroom.wall2.png");
            if (_darkRoomFloorSprite == null)
                _darkRoomFloorSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DarkRoomFolder + "darkroom.floor.png");
            if (_darkRoomCeilingSprite == null)
                _darkRoomCeilingSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(DarkRoomFolder + "darkroom.celling.png");
#endif
        }

#if UNITY_EDITOR
        private static Sprite LoadSubSprite(string assetPath, string spriteName)
        {
            UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (assets == null) return null;
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sp && sp.name == spriteName)
                {
                    return sp;
                }
            }
            return null;
        }
#endif

        public void EnsureDeskTabletopRenderersExist()
        {
            if (_deskSpriteRenderer == null) return;
            Transform deskTf = _deskSpriteRenderer.transform;

            if (_deskLampRenderer == null) _deskLampRenderer = FindOrCreatePropRenderer(deskTf, "DeskLamp_2DSprite", 21);
            if (_deskClockRenderer == null) _deskClockRenderer = FindOrCreatePropRenderer(deskTf, "DigitalClock_2DSprite", 22);
            if (_deskPlushieRenderer == null) _deskPlushieRenderer = FindOrCreatePropRenderer(deskTf, "TylerPlushie_2DSprite", 22);
            if (_deskMonitorRenderer == null) _deskMonitorRenderer = FindOrCreatePropRenderer(deskTf, "ComputerMonitor_2DSprite", 21);
        }

        private static SpriteRenderer FindOrCreatePropRenderer(Transform parent, string childName, int sortingOrder)
        {
            Transform existing = parent.Find(childName);
            if (existing == null)
            {
                var go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                existing = go.transform;
            }
            var sr = existing.GetComponent<SpriteRenderer>();
            if (sr == null) sr = existing.gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void ApplyDeskTabletopProps()
        {
            if (_deskSpriteRenderer == null) return;
            Transform deskTf = _deskSpriteRenderer.transform;

            if (_deskLampRenderer == null) _deskLampRenderer = FindExistingPropRenderer(deskTf, "DeskLamp_2DSprite");
            if (_deskClockRenderer == null) _deskClockRenderer = FindExistingPropRenderer(deskTf, "DigitalClock_2DSprite");
            if (_deskPlushieRenderer == null) _deskPlushieRenderer = FindExistingPropRenderer(deskTf, "TylerPlushie_2DSprite");
            if (_deskMonitorRenderer == null) _deskMonitorRenderer = FindExistingPropRenderer(deskTf, "ComputerMonitor_2DSprite");

            float deskPpu = (_deskSprite != null && _deskSprite.pixelsPerUnit > 0f)
                ? _deskSprite.pixelsPerUnit
                : 100f;

            // Exact pixel offsets from mockup relative to table center, converted via actual sprite PPU
            ApplyProp(_deskLampRenderer, _deskLampSprite, deskPpu, new Vector2(-178.5f, 129.0f), -0.01f, 21);
            ApplyProp(_deskClockRenderer, _deskClockSprite, deskPpu, new Vector2(-145.5f, 52.5f), -0.02f, 22);
            ApplyProp(_deskPlushieRenderer, _deskPlushieSprite, deskPpu, new Vector2(15.0f, 71.0f), -0.02f, 22);
            ApplyProp(_deskMonitorRenderer, _deskMonitorSprite, deskPpu, new Vector2(140.5f, 127.0f), -0.01f, 21);
        }

        private static SpriteRenderer FindExistingPropRenderer(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            return existing != null ? existing.GetComponent<SpriteRenderer>() : null;
        }

        private void ApplyProp(SpriteRenderer sr, Sprite sprite, float deskPpu, Vector2 pixelOffset, float localZ, int sortingOrder)
        {
            if (sr == null) return;
            sr.transform.localPosition = new Vector3(pixelOffset.x / deskPpu, pixelOffset.y / deskPpu, localZ);
            sr.transform.localRotation = Quaternion.identity;

            float propScale = 1f;
            if (sprite != null && sprite.pixelsPerUnit > 0f)
            {
                propScale = deskPpu / sprite.pixelsPerUnit;
            }
            sr.transform.localScale = new Vector3(propScale, propScale, 1f);
            sr.sortingOrder = sortingOrder;
            if (sprite != null)
            {
                sr.sprite = sprite;
                sr.color = _officeInteriorTint;
            }
        }

        /// <summary>
        /// Updates the brightness/tint of the 2D corridor backdrops and blindspot animatronic sprites.
        /// Even when the 'F' Hallway Light is OFF, an animatronic at the doorway is visible as a menacing
        /// silhouette so they are never "missing" when you look at the door! Pressing 'F' illuminates them brightly.
        /// </summary>
        private void UpdateCorridorLighting()
        {
            if (_wallSlots == null) return;

            for (int i = 0; i < _wallSlots.Length && i < 4; i++)
            {
                var slot = _wallSlots[i];
                if (slot == null) continue;

                bool isLightOn = false;
                if (DoorSystemManager.HasInstance)
                {
                    var door = DoorSystemManager.Instance.GetDoor(i);
                    if (door != null) isLightOn = door.IsLightOn;
                }

                // Skip redundant renderer updates when light is OFF and unchanged from previous frame
                if (_lightingInitialized && !isLightOn && !_lastLightStates[i])
                {
                    continue;
                }
                _lastLightStates[i] = isLightOn;

                bool hasSeparateCorridorArt = slot.corridorBackdropSprite != null && slot.corridorLitSprite != null;
                Color darkCorridorColor = hasSeparateCorridorArt ? new Color(0.85f, 0.86f, 0.92f, 1.0f) : _corridorDarkTint;
                Color corridorColor = darkCorridorColor;
                Color animatronicColor = _animatronicSilhouetteTint;

                float flicker = 1f;
                if (isLightOn)
                {
                    if (_enableFluorescentFlicker && !Tylerland.Core.AudioSettingsManager.ReduceFlashing)
                    {
                        flicker = (Mathf.PerlinNoise(Time.time * 24f, i * 10f) > 0.12f) ? 1f : 0.45f;
                    }
                    corridorColor = Color.Lerp(hasSeparateCorridorArt ? new Color(0.55f, 0.55f, 0.60f, 1f) : _corridorDarkTint, _corridorLitTint, flicker);
                    animatronicColor = Color.Lerp(new Color(0.32f, 0.32f, 0.36f, 1f), _corridorLitTint, flicker);
                }

                // Illuminate or darken all 3 visible depth walls, floor, and ceiling of this station's Dark Room!
                ApplyDarkRoomTint(i, isLightOn, flicker);

                if (slot.corridorSpriteRenderer != null)
                {
                    // Use the custom hallway sprite (office.corridor.lit / office.corridor.dark) with placeholder fallback
                    Sprite targetCorridor;
                    if (isLightOn)
                    {
                        targetCorridor = slot.corridorLitSprite != null
                            ? slot.corridorLitSprite
                            : (slot.corridorBackdropSprite != null
                                ? slot.corridorBackdropSprite
                                : Procedural2DSpriteFactory.GetOrCreateDarkRoomLitCorridorPlaceholder(i));
                    }
                    else
                    {
                        targetCorridor = slot.corridorBackdropSprite != null
                            ? slot.corridorBackdropSprite
                            : slot.corridorSpriteRenderer.sprite;
                    }

                    if (targetCorridor != null && slot.corridorSpriteRenderer.sprite != targetCorridor)
                    {
                        slot.corridorSpriteRenderer.sprite = targetCorridor;
                        FitSpriteRendererToSize(slot.corridorSpriteRenderer, slot.corridorTargetSize);
                    }
                    if (GetOrLoadFlashlightMaterial() != null)
                    {
                        ApplyFlashlightMaterial(slot.corridorSpriteRenderer);
                        slot.corridorSpriteRenderer.color = Color.white;
                    }
                    else
                    {
                        slot.corridorSpriteRenderer.color = isLightOn
                            ? Color.Lerp(new Color(0.55f, 0.56f, 0.62f, 1f), Color.white, flicker)
                            : new Color(0.08f, 0.08f, 0.10f, 1f);
                    }
                }

                if (slot.blindspotAnimatronicRenderer != null)
                {
                    // Animatronic in doorway is 100% invisible (not even a shadow) while hallway flashlight is OFF!
                    bool hasAnim = slot.blindspotAnimatronicRenderer.sprite != null;
                    bool showAnim = isLightOn && hasAnim;
                    slot.blindspotAnimatronicRenderer.enabled = showAnim;
                    if (showAnim)
                    {
                        if (GetOrLoadFlashlightMaterial() != null)
                        {
                            ApplyFlashlightMaterial(slot.blindspotAnimatronicRenderer);
                        }
                        UpdateDoorwayShatteredVisuals(i, slot.blindspotAnimatronicRenderer, true, animatronicColor);
                    }
                    else
                    {
                        UpdateDoorwayShatteredVisuals(i, slot.blindspotAnimatronicRenderer, false);
                    }
                }
            }

            _lightingInitialized = true;
        }

        private void UpdateDoorwayShatteredVisuals(int doorIndex, SpriteRenderer animSr, bool visible, Color? fallbackBaseColor = null)
        {
            if (doorIndex < 0 || doorIndex >= 4 || animSr == null) return;
            bool shattered = visible && _doorwayShatteredFlags[doorIndex];

            if (visible)
            {
                Color baseCol = GetOrLoadFlashlightMaterial() != null
                    ? Color.white
                    : (fallbackBaseColor ?? _corridorLitTint);

                if (shattered)
                {
                    // Heavy 6A charred/bruised shading + subtle short-circuit flicker on the Normal doorway sprite
                    float t = Time.unscaledTime;
                    bool reduceFlash = Tylerland.Core.AudioSettingsManager.ReduceFlashing;
                    bool sparkDip = !reduceFlash && Mathf.PerlinNoise(t * 10f, doorIndex * 5.7f) > 0.76f;
                    float dip = sparkDip ? 0.74f : 1.0f;
                    animSr.color = new Color(baseCol.r * 0.40f * dip, baseCol.g * 0.32f * dip, baseCol.b * 0.36f * dip, baseCol.a);
                }
                else
                {
                    animSr.color = baseCol;
                }
            }

            // Tasteful 6B procedural fracture/spark child overlay strictly while Shattered
            SpriteRenderer crackSr = _doorwayShatteredOverlays[doorIndex];
            if (shattered && crackSr == null)
            {
                Transform existing = animSr.transform.Find("Shattered_Cracks_Overlay");
                if (existing == null)
                {
                    var go = new GameObject("Shattered_Cracks_Overlay");
                    go.transform.SetParent(animSr.transform, false);
                    go.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                    existing = go.transform;
                }
                crackSr = existing.GetComponent<SpriteRenderer>();
                if (crackSr == null) crackSr = existing.gameObject.AddComponent<SpriteRenderer>();
                crackSr.sprite = Procedural2DSpriteFactory.GetOrCreateShatteredCracksOverlaySprite();
                crackSr.sortingOrder = animSr.sortingOrder + 1;
                ApplyFlashlightMaterial(crackSr);
                _doorwayShatteredOverlays[doorIndex] = crackSr;
            }

            if (crackSr != null)
            {
                crackSr.enabled = shattered;
                if (shattered)
                {
                    ApplyFlashlightMaterial(crackSr);
                    // Scale overlay to fit parent's sprite bounds cleanly regardless of parent localScale
                    if (animSr.sprite != null && crackSr.sprite != null)
                    {
                        Vector2 pSize = animSr.sprite.bounds.size;
                        Vector2 cSize = crackSr.sprite.bounds.size;
                        if (cSize.x > 0.001f && cSize.y > 0.001f)
                        {
                            crackSr.transform.localScale = new Vector3(
                                (pSize.x * 0.82f) / cSize.x,
                                (pSize.y * 0.82f) / cSize.y,
                                1f);
                        }
                    }
                    crackSr.color = new Color(0.90f, 0.84f, 0.86f, 0.56f);
                }
            }
        }

        /// <summary>
        /// Sets the 2D animatronic sprite visible in the doorway blindspot for a given door index (0-3).
        /// Pass null when the animatronic leaves the doorway. Only rendered while that door's flashlight is ON.
        /// </summary>
        public void SetBlindspotAnimatronicSprite(int doorIndex, Sprite animatronicSprite, bool isShattered = false)
        {
            if (_wallSlots == null || doorIndex < 0 || doorIndex >= _wallSlots.Length) return;
            var slot = _wallSlots[doorIndex];
            _doorwayShatteredFlags[doorIndex] = isShattered && animatronicSprite != null;
            slot.blindspotAnimatronicSprite = animatronicSprite;
            if (slot.blindspotAnimatronicRenderer != null)
            {
                slot.blindspotAnimatronicRenderer.sprite = animatronicSprite;
                bool lit = IsHallwayLightOn(doorIndex);
                bool show = lit && animatronicSprite != null;
                slot.blindspotAnimatronicRenderer.enabled = show;
                if (animatronicSprite != null)
                {
                    FitSpriteRendererToSize(slot.blindspotAnimatronicRenderer, slot.animatronicTargetSize);
                }
                UpdateDoorwayShatteredVisuals(doorIndex, slot.blindspotAnimatronicRenderer, show);
            }
        }

        /// <summary>
        /// Automatically adjusts the localScale of a SpriteRenderer so its sprite fits the target width & height in meters,
        /// regardless of the PNG's pixel dimensions or Pixels Per Unit (PPU) setting.
        /// </summary>
        public static void FitSpriteRendererToSize(SpriteRenderer sr, Vector2 targetSize)
        {
            if (sr == null || sr.sprite == null) return;
            Vector2 spriteBoundsSize = sr.sprite.bounds.size;
            if (spriteBoundsSize.x <= 0.001f || spriteBoundsSize.y <= 0.001f) return;

            sr.transform.localScale = new Vector3(
                targetSize.x / spriteBoundsSize.x,
                targetSize.y / spriteBoundsSize.y,
                1f
            );
        }
    }
}
