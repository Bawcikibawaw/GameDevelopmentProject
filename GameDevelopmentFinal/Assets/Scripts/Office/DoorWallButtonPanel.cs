using UnityEngine;

namespace Tylerland.Office
{
    /// <summary>
    /// Section 4.3: Physical Industrial Door Control Panel.
    /// Mounted to the wall directly to the right of each of the 4 security doorways:
    /// - Door 0: Left Wall (Erle the Eagle)
    /// - Door 1: Center Wall (Tyler the Lion)
    /// - Door 2: Right Wall (Orville the Orca)
    /// - Door 3: Rear Wall (Sandy the Snake)
    /// Contains:
    /// 1. Industrial Backplate (spr_door_button_backplate)
    /// 2. Top Button: WHITE for Hallway Blindspot LIGHT
    /// 3. Bottom Button: RED for Security DOOR Shutter
    /// </summary>
    [ExecuteAlways]
    public class DoorWallButtonPanel : MonoBehaviour
    {
        private static readonly Vector2 BackplateTargetSize = new Vector2(0.42f, 0.78f);
        private static readonly Vector2 ButtonTargetSize = new Vector2(0.33f, 0.242f);

        [Header("Door Target")]
        [Tooltip("Door index: 0 = Left (Erle), 1 = Center (Tyler), 2 = Right (Orville), 3 = Rear (Sandy)")]
        [Range(0, 3)]
        [SerializeField] private int _doorIndex = 1;

        [Header("Child References")]
        [SerializeField] private SpriteRenderer _backplateRenderer;
        [SerializeField] private DoorPhysicalButton _lightButton;
        [SerializeField] private DoorPhysicalButton _doorButton;

        [Header("Artist 2D Sprites")]
        [SerializeField] private Sprite _backplateSprite;
        [SerializeField] private Sprite _lightButtonSprite;
        [SerializeField] private Sprite _doorButtonSprite;

        public int DoorIndex => _doorIndex;
        public DoorPhysicalButton LightButton => _lightButton;
        public DoorPhysicalButton DoorButton => _doorButton;

        private bool _lastVisibleState = true;
        private bool _visibilityInitialized = false;

        private void OnEnable()
        {
            ApplyArt();
            _visibilityInitialized = false;
            SyncDarkRoomVisibility();
        }

        private void OnValidate()
        {
            ApplyArt();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            SyncDarkRoomVisibility();
        }

        /// <summary>
        /// Keeps the physical Door & Flashlight buttons completely hidden unless the player
        /// is actively looking through / standing inside this station's Dark Room.
        /// </summary>
        private void SyncDarkRoomVisibility()
        {
            bool shouldShow = !Application.isPlaying
                || (PlayerViewController.HasInstance
                    && PlayerViewController.Instance.IsAtDirectionalStation
                    && (int)PlayerViewController.Instance.CurrentDirection == _doorIndex);

            if (_visibilityInitialized && shouldShow == _lastVisibleState) return;
            _visibilityInitialized = true;
            _lastVisibleState = shouldShow;

            if (_backplateRenderer != null) _backplateRenderer.enabled = shouldShow;
            if (_lightButton != null) _lightButton.SetButtonVisible(shouldShow);
            if (_doorButton != null) _doorButton.SetButtonVisible(shouldShow);
        }

        [ContextMenu("Apply Button Panel Sprites")]
        public void ApplyArt()
        {
            LoadButtonSpritesIfMissing();

            if (_backplateRenderer != null)
            {
                Sprite plate = _backplateSprite != null
                    ? _backplateSprite
                    : Procedural2DSpriteFactory.GetOrCreateButtonPlateSprite();
                _backplateRenderer.sprite = plate;
                _backplateRenderer.sortingOrder = 12;
                if (_backplateSprite != null)
                {
                    OfficeArtManager.FitSpriteRendererToSize(_backplateRenderer, BackplateTargetSize);
                }
                else
                {
                    _backplateRenderer.transform.localScale = Vector3.one;
                }
            }

            if (_lightButton != null)
            {
                _lightButton.transform.localPosition = new Vector3(0f, 0.163f, -0.02f);
                _lightButton.SetCustomSprite(_lightButtonSprite, null, ButtonTargetSize);
            }

            if (_doorButton != null)
            {
                _doorButton.transform.localPosition = new Vector3(0f, -0.163f, -0.02f);
                _doorButton.SetCustomSprite(_doorButtonSprite, null, ButtonTargetSize);
            }
        }

        private void LoadButtonSpritesIfMissing()
        {
#if UNITY_EDITOR
            if (_backplateSprite == null)
            {
                _backplateSprite = FindSubSprite("Assets/Sprites/buttons/button_back.png", "button_back_0");
            }
            if (_lightButtonSprite == null)
            {
                _lightButtonSprite = FindSubSprite("Assets/Sprites/buttons/buttons.png", "buttons_0");
            }
            if (_doorButtonSprite == null)
            {
                _doorButtonSprite = FindSubSprite("Assets/Sprites/buttons/buttons.png", "buttons_1");
            }
#endif
        }

#if UNITY_EDITOR
        private static Sprite FindSubSprite(string assetPath, string spriteName)
        {
            Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(assetPath);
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

        public static DoorWallButtonPanel Create(Transform parent, int doorIndex, Vector3 worldPos, Quaternion worldRot)
        {
            string[] names = { "Left_Erle", "Center_Tyler", "Right_Orville", "Rear_Sandy" };
            var panelObj = new GameObject($"DoorWallButtonPanel_{names[doorIndex]}");
            if (parent != null) panelObj.transform.SetParent(parent, false);
            panelObj.transform.position = worldPos;
            panelObj.transform.rotation = worldRot;

            var panel = panelObj.AddComponent<DoorWallButtonPanel>();
            panel._doorIndex = doorIndex;

            // 1. Backplate
            var plateObj = new GameObject("Backplate");
            plateObj.transform.SetParent(panelObj.transform, false);
            plateObj.transform.localPosition = Vector3.zero;
            plateObj.transform.localRotation = Quaternion.identity;
            var plateSR = plateObj.AddComponent<SpriteRenderer>();
            plateSR.sprite = Procedural2DSpriteFactory.GetOrCreateButtonPlateSprite();
            plateSR.sortingOrder = 12; // Wall is 10, backplate is 12
            panel._backplateRenderer = plateSR;

            // 2. White Light Button (Top)
            var lightObj = new GameObject("Button_Light_White");
            lightObj.transform.SetParent(panelObj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.17f, -0.02f); // in front of backplate
            lightObj.transform.localRotation = Quaternion.identity;
            var lightSR = lightObj.AddComponent<SpriteRenderer>();
            lightSR.sprite = Procedural2DSpriteFactory.GetOrCreateLightButtonSprite(false);
            lightSR.sortingOrder = 14;

            var lightBtn = lightObj.AddComponent<DoorPhysicalButton>();
            lightBtn.Setup(doorIndex, true, lightSR);
            panel._lightButton = lightBtn;

            // 3. Red Door Button (Bottom)
            var doorObj = new GameObject("Button_Door_Red");
            doorObj.transform.SetParent(panelObj.transform, false);
            doorObj.transform.localPosition = new Vector3(0f, -0.17f, -0.02f); // in front of backplate
            doorObj.transform.localRotation = Quaternion.identity;
            var doorSR = doorObj.AddComponent<SpriteRenderer>();
            doorSR.sprite = Procedural2DSpriteFactory.GetOrCreateDoorButtonSprite(false);
            doorSR.sortingOrder = 14;

            var doorBtn = doorObj.AddComponent<DoorPhysicalButton>();
            doorBtn.Setup(doorIndex, false, doorSR);
            panel._doorButton = doorBtn;

            panel.ApplyArt();
            return panel;
        }

        /// <summary>
        /// Ensures all 4 physical wall button panels exist beside the 4 doors.
        /// </summary>
        public static void EnsureAllFourButtonPanelsExist(Transform parent = null)
        {
            var existingPanels = Object.FindObjectsByType<DoorWallButtonPanel>(FindObjectsSortMode.None);
            bool[] hasPanel = new bool[4];
            for (int i = 0; i < existingPanels.Length; i++)
            {
                if (existingPanels[i].DoorIndex >= 0 && existingPanels[i].DoorIndex < 4)
                {
                    hasPanel[existingPanels[i].DoorIndex] = true;
                }
            }

            // Mounted inside each Dark Room beside its far iron door (+1.52m right of doorway, eye level)
            Vector3 panelOffset = new Vector3(1.52f, -0.25f, -0.08f);

            for (int i = 0; i < 4; i++)
            {
                if (!hasPanel[i])
                {
                    Vector3 dir = OfficeArtManager.CardinalDirections[i];
                    Quaternion worldRot = OfficeArtManager.OfficeWallRotations[i];
                    Vector3 farWallCenter = new Vector3(dir.x * OfficeArtManager.DarkRoomFrontWallDist, 1.75f, dir.z * OfficeArtManager.DarkRoomFrontWallDist);
                    Vector3 worldPos = farWallCenter + worldRot * panelOffset;
                    Create(parent, i, worldPos, worldRot);
                    Debug.Log($"[Office] Generated physical door button panel for Dark Room {i} beside its iron door.");
                }
            }
        }
    }
}
