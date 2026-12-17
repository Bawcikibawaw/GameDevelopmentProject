using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Tylerland.Core;

namespace Tylerland.Office
{
    /// <summary>
    /// Section 4.3: Physical In-World Door & Light Buttons.
    /// Replaces screen-space OnGUI buttons with physical 2D/3D interactive objects mounted
    /// on the wall directly to the right of each doorway:
    /// - WHITE button for Hallway Blindspot LIGHT (toggles 'F' light on/off)
    /// - RED button for DOOR Shutter (toggles 'E' door open/closed)
    /// Features tactile click depression animation, hover highlight, and live state visualization.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class DoorPhysicalButton : MonoBehaviour
    {
        [Header("Button Identity")]
        [Tooltip("Door index: 0 = Left (Erle), 1 = Center (Tyler), 2 = Right (Orville), 3 = Rear (Sandy)")]
        [Range(0, 3)]
        [SerializeField] private int _doorIndex = 1;

        [Tooltip("True = WHITE Button for LIGHT, False = RED Button for DOOR")]
        [SerializeField] private bool _isLightButton = true;

        [Header("Visual Components")]
        [SerializeField] private SpriteRenderer _buttonRenderer;
        [SerializeField] private Sprite _customDefaultSprite;
        [SerializeField] private Sprite _customActiveSprite;
        [SerializeField] private Vector2 _targetWorldSize = new Vector2(0.33f, 0.242f);

        [Header("Tactile Click Feedback")]
        [SerializeField] private float _pressDepressionDepth = 0.018f;
        [SerializeField] private float _pressDuration = 0.09f;

        private BoxCollider _boxCollider;
        private Vector3 _originalLocalPos;
        private bool _isPressedAnimRunning = false;
        private Camera _mainCam;
        private DoorController _cachedDoor;
        private int _lastPressFrame = -1;
        private int _lastVisualStateKey = int.MinValue;
        private Color _ambientLightingTint = Color.white;

        public int DoorIndex => _doorIndex;
        public bool IsLightButton => _isLightButton;

        public void SetButtonVisible(bool visible)
        {
            if (_buttonRenderer != null && _buttonRenderer.enabled != visible)
            {
                _buttonRenderer.enabled = visible;
            }
            if (_boxCollider != null && _boxCollider.enabled != visible)
            {
                _boxCollider.enabled = visible;
            }
        }

        public void SetAmbientLightingTint(Color tint)
        {
            if (_ambientLightingTint == tint) return;
            _ambientLightingTint = tint;
            UpdateVisuals(true);
        }

        public void Setup(int doorIndex, bool isLightButton, SpriteRenderer renderer = null)
        {
            _doorIndex = doorIndex;
            _isLightButton = isLightButton;
            if (renderer != null) _buttonRenderer = renderer;
        }

        public void SetCustomSprite(Sprite defaultSprite, Sprite activeSprite, Vector2 targetWorldSize)
        {
            if (defaultSprite != null) _customDefaultSprite = defaultSprite;
            if (activeSprite != null) _customActiveSprite = activeSprite;
            if (targetWorldSize.x > 0f && targetWorldSize.y > 0f) _targetWorldSize = targetWorldSize;
            if (!_isPressedAnimRunning) _originalLocalPos = transform.localPosition;
            UpdateVisuals(true);
        }

        private void Awake()
        {
            _boxCollider = GetComponent<BoxCollider>();
            if (_boxCollider == null)
            {
                _boxCollider = gameObject.AddComponent<BoxCollider>();
            }
            _boxCollider.size = new Vector3(0.40f, 0.32f, 0.12f);
            _boxCollider.isTrigger = false;

            if (_buttonRenderer == null)
            {
                _buttonRenderer = GetComponent<SpriteRenderer>();
                if (_buttonRenderer == null)
                {
                    _buttonRenderer = gameObject.AddComponent<SpriteRenderer>();
                }
            }

            _buttonRenderer.sortingOrder = 15; // in front of wall and backplate
            OfficeArtManager.ApplyFlashlightMaterial(_buttonRenderer);
            _originalLocalPos = transform.localPosition;
            _mainCam = Camera.main;
        }

        private void Start()
        {
            UpdateVisuals(true);
        }

        private void Update()
        {
            UpdateVisuals(false);
            HandleDirectRaycastInput();
        }

        private void HandleDirectRaycastInput()
        {
            // Only block physical button clicks if camera monitor tablet is visibly raised over the office view
            bool isMonitorBlocking = CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.AnimProgress > 0.40f;
            if (isMonitorBlocking) return;

            Vector2 mouseScreenPos = Vector2.zero;
            bool wasClicked = false;

            var mouse = Mouse.current;
            if (mouse != null)
            {
                mouseScreenPos = mouse.position.ReadValue();
                wasClicked = mouse.leftButton.wasPressedThisFrame;
            }
#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            else if (Input.GetMouseButtonDown(0))
            {
                mouseScreenPos = Input.mousePosition;
                wasClicked = true;
            }
#endif

            if (wasClicked)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                {
                    Ray ray = _mainCam.ScreenPointToRay(mouseScreenPos);
                    if (Physics.Raycast(ray, out RaycastHit hit, 12f))
                    {
                        if (hit.collider == _boxCollider || hit.transform == transform)
                        {
                            TriggerPress();
                        }
                    }
                }
            }
        }

        private void OnMouseDown()
        {
            // Unity standard click callback as fallback (deduplicated against HandleDirectRaycastInput)
            bool isMonitorBlocking = CameraMonitorSystem.HasInstance && CameraMonitorSystem.Instance.AnimProgress > 0.40f;
            if (isMonitorBlocking) return;

            TriggerPress();
        }

        public void TriggerPress()
        {
            // Prevent double-firing when both InputSystem raycast and OnMouseDown trigger on the same click
            if (_lastPressFrame == Time.frameCount) return;
            _lastPressFrame = Time.frameCount;

            if (!GameStateRules.IsGameplayActive(GameFlowManager.HasInstance ? GameFlowManager.Instance.CurrentState : GameState.NightActive))
                return;
            if (Time.timeScale <= 0f) return;

            // Only press physical door/light buttons when actually standing inside that Dark Room station;
            // clicking from the Central Office walks the guard into the faced Dark Room instead.
            if (PlayerViewController.HasInstance)
            {
                var pvc = PlayerViewController.Instance;
                if (pvc.IsMaskEquipped || pvc.IsMovingStation || pvc.IsRotating) return;
                if (!pvc.IsAtStation(_doorIndex))
                {
                    if (pvc.IsAtCentralOffice && (int)pvc.CurrentDirection == _doorIndex)
                    {
                        pvc.MoveToFacedStation();
                    }
                    return;
                }
            }

            if (_isLightButton)
            {
                if (DoorSystemManager.HasInstance)
                {
                    DoorSystemManager.Instance.ToggleDoorLight(_doorIndex);
                }
                else
                {
                    GetDoorCached()?.ToggleLight();
                }
            }
            else
            {
                if (DoorSystemManager.HasInstance)
                {
                    DoorSystemManager.Instance.ToggleDoor(_doorIndex);
                }
                else
                {
                    GetDoorCached()?.ToggleDoor();
                }
            }

            UpdateVisuals(false);

            if (!_isPressedAnimRunning && gameObject.activeInHierarchy)
            {
                StartCoroutine(TactileDepressionRoutine());
            }
        }

        private IEnumerator TactileDepressionRoutine()
        {
            _isPressedAnimRunning = true;
            // Press button inwards into wall (along local +Z)
            Vector3 pressedPos = _originalLocalPos + new Vector3(0, 0, _pressDepressionDepth);
            transform.localPosition = pressedPos;

            yield return new WaitForSeconds(_pressDuration);

            transform.localPosition = _originalLocalPos;
            _isPressedAnimRunning = false;
        }

        private void UpdateVisuals(bool force)
        {
            if (_buttonRenderer == null) _buttonRenderer = GetComponent<SpriteRenderer>();
            if (_buttonRenderer == null) return;
            if (_boxCollider == null) _boxCollider = GetComponent<BoxCollider>();

            var door = GetDoorCached();
            bool hasCustomSprite = _customDefaultSprite != null;

            bool isLightOn = _isLightButton && door != null && door.IsLightOn;
            bool isClosed = !_isLightButton && door != null && door.IsClosed;
            bool isBrokenOrLocked = !_isLightButton && door != null && door.IsBroken;

            // Fast-path skip when state has not changed and no pulsing animation is needed
            int stateKey = (hasCustomSprite ? 8 : 0) | (isLightOn ? 4 : 0) | (isClosed ? 2 : 0) | (isBrokenOrLocked ? 1 : 0);
            if (!force && !isBrokenOrLocked && stateKey == _lastVisualStateKey)
            {
                return;
            }
            _lastVisualStateKey = stateKey;

            Sprite prevSprite = _buttonRenderer.sprite;

            if (_isLightButton)
            {
                if (hasCustomSprite)
                {
                    _buttonRenderer.sprite = (isLightOn && _customActiveSprite != null) ? _customActiveSprite : _customDefaultSprite;
                    _buttonRenderer.color = isLightOn
                        ? Color.white
                        : new Color(0.75f, 0.77f, 0.82f, 1.0f);
                }
                else
                {
                    _buttonRenderer.sprite = Procedural2DSpriteFactory.GetOrCreateLightButtonSprite(isLightOn);
                    _buttonRenderer.color = isLightOn
                        ? new Color(1.0f, 1.0f, 0.94f, 1.0f)
                        : new Color(0.88f, 0.90f, 0.94f, 1.0f);
                }
            }
            else
            {
                if (hasCustomSprite)
                {
                    _buttonRenderer.sprite = (isClosed && _customActiveSprite != null) ? _customActiveSprite : _customDefaultSprite;
                    if (isBrokenOrLocked)
                    {
                        float pulse = (Mathf.Sin(Time.time * 8f) + 1f) * 0.5f;
                        _buttonRenderer.color = Color.Lerp(new Color(1f, 0.65f, 0.25f, 1f), new Color(1f, 0.95f, 0.55f, 1f), pulse);
                    }
                    else if (isClosed)
                    {
                        _buttonRenderer.color = Color.white;
                    }
                    else
                    {
                        _buttonRenderer.color = new Color(0.74f, 0.74f, 0.74f, 1f);
                    }
                }
                else
                {
                    _buttonRenderer.sprite = Procedural2DSpriteFactory.GetOrCreateDoorButtonSprite(isClosed, isBrokenOrLocked);
                    if (isBrokenOrLocked)
                    {
                        float pulse = (Mathf.Sin(Time.time * 8f) + 1f) * 0.5f;
                        _buttonRenderer.color = Color.Lerp(new Color(1f, 0.45f, 0f, 1f), new Color(1f, 0.8f, 0.2f, 1f), pulse);
                    }
                    else if (isClosed)
                    {
                        _buttonRenderer.color = new Color(1.0f, 0.18f, 0.18f, 1.0f);
                    }
                    else
                    {
                        _buttonRenderer.color = new Color(0.68f, 0.12f, 0.12f, 1.0f);
                    }
                }
            }

            // Ensure physical button always uses the real Dark Room flashlight cone shader (affected by beam light/dark)
            OfficeArtManager.ApplyFlashlightMaterial(_buttonRenderer);
            _buttonRenderer.color *= _ambientLightingTint;

            if ((force || _buttonRenderer.sprite != prevSprite) && _buttonRenderer.sprite != null)
            {
                if (hasCustomSprite && _targetWorldSize.x > 0f && _targetWorldSize.y > 0f)
                {
                    OfficeArtManager.FitSpriteRendererToSize(_buttonRenderer, _targetWorldSize);
                }
                else
                {
                    transform.localScale = Vector3.one;
                }

                if (_boxCollider != null)
                {
                    Vector2 boundsSize = _buttonRenderer.sprite.bounds.size;
                    _boxCollider.size = new Vector3(boundsSize.x, boundsSize.y, 0.12f);
                }
            }
        }

        private DoorController GetDoorCached()
        {
            if (Application.isPlaying && DoorSystemManager.HasInstance)
            {
                return DoorSystemManager.Instance.GetDoor(_doorIndex);
            }
            if (_cachedDoor == null || _cachedDoor.DoorIndex != _doorIndex)
            {
                var doors = FindObjectsByType<DoorController>(FindObjectsSortMode.None);
                for (int i = 0; i < doors.Length; i++)
                {
                    if (doors[i].DoorIndex == _doorIndex)
                    {
                        _cachedDoor = doors[i];
                        break;
                    }
                }
            }
            return _cachedDoor;
        }
    }
}
