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
        private bool _lastLitState = true;
        private bool _visibilityInitialized = false;
        private SpriteRenderer _redGlowRenderer;
        private static Sprite _cachedRedGlowSprite;

        private static readonly Color DarkRedBackplateTint = new Color(0.42f, 0.05f, 0.05f, 1f);
        private static readonly Color DarkRedLightBtnTint  = new Color(0.56f, 0.06f, 0.06f, 1f);
        private static readonly Color DarkRedDoorBtnTint   = new Color(0.68f, 0.07f, 0.07f, 1f);

        private void OnEnable()
        {
            ApplyArt();
            EnsureRedGlowOverlay();
            _visibilityInitialized = false;
            SyncDarkRoomVisibility();
        }

        private void OnValidate()
        {
            ApplyArt();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            SyncDarkRoomVisibility();
        }

        private void EnsureRedGlowOverlay()
        {
            if (_redGlowRenderer != null) return;
            Transform existing = transform.Find("DarkRoom_RedButtonGlow");
            GameObject go;
            if (existing == null)
            {
                go = new GameObject("DarkRoom_RedButtonGlow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, 0.015f);
                go.transform.localRotation = Quaternion.identity;
            }
            else
            {
                go = existing.gameObject;
            }

            _redGlowRenderer = go.GetComponent<SpriteRenderer>();
            if (_redGlowRenderer == null) _redGlowRenderer = go.AddComponent<SpriteRenderer>();
            _redGlowRenderer.sprite = GetOrCreateRedGlowSprite();
            _redGlowRenderer.sortingOrder = 11; // Behind backplate (12), casting contrasted red light onto the dark wall
            _redGlowRenderer.transform.localScale = new Vector3(1.15f, 1.55f, 1f);
            _redGlowRenderer.enabled = false;
        }

        private static Sprite GetOrCreateRedGlowSprite()
        {
            if (_cachedRedGlowSprite != null) return _cachedRedGlowSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // High-contrast red glow falloff concentrated tightly around the panel
                    float falloff = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 235f), 0, 255);
                    pixels[row + x] = new Color32(220, 18, 18, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _cachedRedGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _cachedRedGlowSprite.name = "DarkRoom_RedButtonGlowSprite";
            return _cachedRedGlowSprite;
        }

        /// <summary>
        /// Visibility & contrasted red dark-room lighting for the physical Door & Flashlight buttons:
        /// - Outside / exiting Dark Room: completely hidden immediately.
        /// - Inside Dark Room, Flashlight OFF: subtly revealed by a contrasted dim red light glow.
        /// - Inside Dark Room, Flashlight ON: normal full visibility (Color.white, red glow off).
        /// </summary>
        private void SyncDarkRoomVisibility()
        {
            bool shouldShow = !Application.isPlaying
                || (PlayerViewController.HasInstance
                    && PlayerViewController.Instance.IsAtStation(_doorIndex));

            bool isLit = !Application.isPlaying
                || (PlayerViewController.HasInstance
                    && PlayerViewController.Instance.IsFlashlightOn
                    && PlayerViewController.Instance.FlashlightDoorIndex == _doorIndex);

            // Subtle breathing pulse on the contrasted red light while inside the dark room with flashlight OFF
            if (shouldShow && !isLit && _redGlowRenderer != null)
            {
                float pulse = 0.42f + Mathf.Sin(Time.time * 2.2f) * 0.06f;
                _redGlowRenderer.color = new Color(1f, 0.14f, 0.14f, pulse);
            }

            if (_visibilityInitialized && shouldShow == _lastVisibleState && isLit == _lastLitState) return;
            _visibilityInitialized = true;
            _lastVisibleState = shouldShow;
            _lastLitState = isLit;

            if (_backplateRenderer != null)
            {
                _backplateRenderer.enabled = shouldShow;
                if (shouldShow)
                {
                    _backplateRenderer.color = isLit ? Color.white : DarkRedBackplateTint;
                }
            }

            if (_lightButton != null)
            {
                _lightButton.SetButtonVisible(shouldShow);
                if (shouldShow)
                {
                    _lightButton.SetAmbientLightingTint(isLit ? Color.white : DarkRedLightBtnTint);
                }
            }

            if (_doorButton != null)
            {
                _doorButton.SetButtonVisible(shouldShow);
                if (shouldShow)
                {
                    _doorButton.SetAmbientLightingTint(isLit ? Color.white : DarkRedDoorBtnTint);
                }
            }

            if (_redGlowRenderer != null)
            {
                _redGlowRenderer.enabled = shouldShow && !isLit;
                if (shouldShow && !isLit)
                {
                    _redGlowRenderer.color = new Color(1f, 0.14f, 0.14f, 0.42f);
                }
            }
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
