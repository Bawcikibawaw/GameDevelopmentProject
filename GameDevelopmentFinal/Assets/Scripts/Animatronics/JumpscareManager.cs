using System.Collections;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Office;

namespace Tylerland.Animatronics
{
    /// <summary>
    /// Section 5.4 & GDD Section 4: Attack & Jumpscare Presentation System.
    /// Forces down the security tablet, snaps the 3D camera toward the attacker's door,
    /// shakes the camera, renders full-screen 2D hand-drawn Normal or Nightmare jumpscare frames,
    /// and transitions into the Game Over / Run Reset flow.
    /// </summary>
    public class JumpscareManager : Singleton<JumpscareManager>
    {
        protected override bool PersistAcrossScenes => false;
        [Header("Jumpscare Timings & Intensity (Roadmap 5.4)")]
        [Tooltip("Duration of the active jumpscare scream and animation in seconds")]
        [SerializeField] private float _jumpscareDuration = 1.6f;

        [Tooltip("Intensity of the 3D camera shake during a jumpscare")]
        [SerializeField] private float _cameraShakeMagnitude = 6.5f;

        [Tooltip("Frame rate when cycling through multiple 2D hand-drawn jumpscare sprites")]
        [SerializeField] private float _spriteAnimationFps = 14f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private bool _isJumpscarePlaying = false;
        [SerializeField] private string _killerId = "";
        [SerializeField] private string _killerDisplayName = "";
        [SerializeField] private bool _wasKillerNightmare = false;
        [SerializeField] private string _killFlavorDescription = "";

        private float _jumpscareElapsed = 0f;
        private float _shakeOffsetX = 0f;
        private float _shakeOffsetY = 0f;
        private Color _killerThemeColor = Color.red;
        private Sprite[] _activeJumpscareSprites;
        private Sprite _fallbackDoorwaySprite;
        private AudioSource _audioSource;
        private GUIStyle _screamStyle;

        public bool IsJumpscarePlaying => _isJumpscarePlaying;

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicateInstance) return;
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f; // Full 2D stereo scream
        }

        private void Start()
        {
            GameEvents.OnJumpscare += HandleJumpscare;
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnJumpscare -= HandleJumpscare;
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void HandleNightStarted(int night)
        {
            _isJumpscarePlaying = false;
        }

        private void HandleGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState == GameState.Menu || newState == GameState.NightIntro || newState == GameState.NightActive)
            {
                _isJumpscarePlaying = false;
            }
        }

        private void HandleJumpscare(string animatronicId)
        {
            if (_isJumpscarePlaying) return;
            if (GameFlowManager.HasInstance)
            {
                var st = GameFlowManager.Instance.CurrentState;
                if (st == GameState.Dead || st == GameState.Menu || st == GameState.Victory || st == GameState.NightEnd)
                    return;
            }

            // Immediately halt clock, QTEs, pause state, and remaining threats so nothing races with the jumpscare
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (NightClock.HasInstance) NightClock.Instance.StopClock();
            if (QteSystem.HasInstance) QteSystem.Instance.CancelActiveQte();
            if (AttackResolver.HasInstance) AttackResolver.Instance.ClearAllThreats();
            if (GameFlowManager.HasInstance) GameFlowManager.Instance.ResetScreenFadeImmediate();

            _killerId = animatronicId;
            _killerDisplayName = string.IsNullOrEmpty(animatronicId) ? "UNKNOWN" : animatronicId.ToUpper();
            _killerThemeColor = new Color(0.9f, 0.15f, 0.15f);
            _activeJumpscareSprites = null;
            _fallbackDoorwaySprite = null;
            _wasKillerNightmare = false;

            int targetDoor = 1;
            AudioClip screamClip = null;
            if (AnimatronicManager.HasInstance)
            {
                var unit = AnimatronicManager.Instance.GetAnimatronic(animatronicId);
                if (unit != null && unit.Config != null)
                {
                    _wasKillerNightmare = unit.IsNightmare;
                    if (string.Equals(animatronicId, "boss", System.StringComparison.OrdinalIgnoreCase)
                        && BossController.HasInstance && BossController.Instance.IsNight7TrueVesselActive)
                    {
                        _wasKillerNightmare = true;
                    }

                    _killerDisplayName = (_wasKillerNightmare ? "NIGHTMARE " : "") + unit.Config.displayName.ToUpper();
                    _killerThemeColor = unit.Config.themeColor;
                    _activeJumpscareSprites = (_wasKillerNightmare && unit.Config.nightmareJumpscareFrames != null && unit.Config.nightmareJumpscareFrames.Length > 0)
                        ? unit.Config.nightmareJumpscareFrames
                        : unit.Config.jumpscareFrames;
                    targetDoor = unit.TargetDoorIndex;

                    // Use the real hallway/doorway sprite matching Normal (index 0) vs Nightmare (index 1) form!
                    _fallbackDoorwaySprite = unit.Config.GetBlindspotSpriteForDamage(_wasKillerNightmare ? 1 : 0);
                    if (_fallbackDoorwaySprite == null && string.Equals(animatronicId, "boss", System.StringComparison.OrdinalIgnoreCase))
                    {
                        // For Vessel / True Vessel, display the mimicked animatronic's Nightmare hallway sprite
                        string[] doorIds = { "erle", "tyler", "orville", "sandy" };
                        int mimicDoor = BossController.HasInstance ? Mathf.Clamp(BossController.Instance.ActiveMimicDoorIndex, 0, 3) : 1;
                        var mimicUnit = AnimatronicManager.Instance.GetAnimatronic(doorIds[mimicDoor]);
                        if (mimicUnit != null && mimicUnit.Config != null)
                        {
                            _fallbackDoorwaySprite = mimicUnit.Config.GetBlindspotSpriteForDamage(1);
                        }
                    }

                    screamClip = (_wasKillerNightmare && unit.Config.nightmareJumpscareScreamSound != null)
                        ? unit.Config.nightmareJumpscareScreamSound
                        : unit.Config.jumpscareScreamSound;
                }
            }

            // Use unique synthesized Normal/Nightmare jumpscare SFX per animatronic whenever no custom AudioClip is assigned
            if (screamClip == null)
            {
                screamClip = ProceduralAudioFactory.GetJumpscareClip(_killerId, _wasKillerNightmare);
            }
            if (screamClip != null && _audioSource != null)
            {
                _audioSource.PlayOneShot(screamClip, AudioSettingsManager.SfxVolume);
            }

            _killFlavorDescription = GetGddKillDescription(_killerId, _wasKillerNightmare);

            // Force monitor down and snap player view to the attacking door
            if (CameraMonitorSystem.HasInstance)
            {
                CameraMonitorSystem.Instance.SetMonitorRaised(false, immediate: true);
            }
            if (PlayerViewController.HasInstance)
            {
                PlayerViewController.Instance.SetMonitorState(false);
                PlayerViewController.Instance.ApplyOrientationImmediate((OfficeViewDirection)Mathf.Clamp(targetDoor, 0, 3));
            }

            StartCoroutine(JumpscareSequenceRoutine());
        }

        private string GetGddKillDescription(string id, bool nightmare)
        {
            string lower = string.IsNullOrEmpty(id) ? "" : id.ToLowerInvariant();
            if (lower.Contains("tyler"))
            {
                return nightmare
                    ? "Nightmare Tyler seized your head with both claws and crushed it!"
                    : "Tyler delivered a single devastating punch straight through the doorway!";
            }
            if (lower.Contains("orville") || lower.Contains("shark"))
            {
                return nightmare
                    ? "Nightmare Orville lunged forward and impaled you with the harpoon embedded in his body!"
                    : "Orville lunged upward from below like a surfacing predator, dorsal fin first!";
            }
            if (lower.Contains("sandy") || lower.Contains("snake"))
            {
                return nightmare
                    ? "Nightmare Sandy coiled around your torso and crushed you with constrictor force!"
                    : "\"I'm gonna fix you!\" — Sandy struck you with a heavy, clumsy repair blow!";
            }
            if (lower.Contains("erle") || lower.Contains("eagle"))
            {
                return nightmare
                    ? "Nightmare Erle's unnaturally lengthened beak snapped shut around your head!"
                    : "\"Yeehaw!\" — Sheriff Erle lunged forward, knocking your chair onto the floor!";
            }
            return "The animatronics overwhelmed the security office!";
        }

        private IEnumerator JumpscareSequenceRoutine()
        {
            _isJumpscarePlaying = true;
            _jumpscareElapsed = 0f;
            _shakeOffsetX = 0f;
            _shakeOffsetY = 0f;

            Transform camTransform = Camera.main != null ? Camera.main.transform : null;
            Quaternion baseRot = camTransform != null ? camTransform.localRotation : Quaternion.identity;

            bool shakeEnabled = AudioSettingsManager.ScreenShakeEnabled;

            while (_jumpscareElapsed < _jumpscareDuration)
            {
                _jumpscareElapsed += Time.unscaledDeltaTime;

                if (shakeEnabled)
                {
                    _shakeOffsetX = Random.Range(-18f, 18f);
                    _shakeOffsetY = Random.Range(-18f, 18f);

                    if (camTransform != null)
                    {
                        float pitch = Random.Range(-_cameraShakeMagnitude, _cameraShakeMagnitude);
                        float yaw = Random.Range(-_cameraShakeMagnitude, _cameraShakeMagnitude);
                        float roll = Random.Range(-_cameraShakeMagnitude * 0.6f, _cameraShakeMagnitude * 0.6f);
                        camTransform.localRotation = baseRot * Quaternion.Euler(pitch, yaw, roll);
                    }
                }

                yield return null;
            }

            if (camTransform != null)
            {
                camTransform.localRotation = baseRot;
            }

            _isJumpscarePlaying = false;
            _shakeOffsetX = 0f;
            _shakeOffsetY = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Now that the jumpscare sequence has finished, cleanly transition into the UGUI Game Over screen (BetweenNightsUI)
            if (GameFlowManager.HasInstance && GameFlowManager.Instance.CurrentState != GameState.Dead)
            {
                GameEvents.TriggerPlayerDied(_killerId);
            }
        }

        private void OnGUI()
        {
            if (!_isJumpscarePlaying) return;
            DrawJumpscareOverlay(Screen.width, Screen.height);
        }

        private void DrawJumpscareOverlay(int sw, int sh)
        {
            bool reduceFlash = AudioSettingsManager.ReduceFlashing;
            bool flashFrame = !reduceFlash && (Mathf.FloorToInt(_jumpscareElapsed * 22f) % 2 == 0);

            // Background flash
            GUI.color = flashFrame ? new Color(_killerThemeColor.r * 0.35f, 0.02f, 0.02f, 0.96f) : new Color(0.02f, 0.02f, 0.02f, 0.96f);
            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Zoom & shake offset for 2D sprite (computed once per Update, not per OnGUI pass)
            float scaleZoom = Mathf.Lerp(0.85f, 1.25f, Mathf.Clamp01(_jumpscareElapsed / (_jumpscareDuration * 0.4f)));

            float boxW = sw * 0.75f * scaleZoom;
            float boxH = sh * 0.85f * scaleZoom;
            Rect spriteRect = new Rect((sw - boxW) * 0.5f + _shakeOffsetX, (sh - boxH) * 0.5f + _shakeOffsetY, boxW, boxH);

            // Draw custom jumpscare frames if assigned, otherwise the animatronic's Normal/Nightmare hallway sprite
            Sprite jumpscareSprite = null;
            if (_activeJumpscareSprites != null && _activeJumpscareSprites.Length > 0)
            {
                int frameIdx = Mathf.FloorToInt(_jumpscareElapsed * _spriteAnimationFps) % _activeJumpscareSprites.Length;
                jumpscareSprite = _activeJumpscareSprites[frameIdx] != null ? _activeJumpscareSprites[frameIdx] : _activeJumpscareSprites[0];
            }

            if (jumpscareSprite == null && _fallbackDoorwaySprite != null)
            {
                jumpscareSprite = _fallbackDoorwaySprite;
            }

            if (jumpscareSprite == null)
            {
                jumpscareSprite = Procedural2DSpriteFactory.GetOrCreateAnimatronic2DSprite(
                    _killerId,
                    _killerThemeColor,
                    _wasKillerNightmare ? 1 : 0,
                    1.35f
                );
            }

            if (jumpscareSprite != null && jumpscareSprite.texture != null)
            {
                Rect tr = jumpscareSprite.textureRect;
                Texture2D tex = jumpscareSprite.texture;
                float spriteAspect = tr.width / Mathf.Max(1f, tr.height);
                float boxAspect = spriteRect.width / Mathf.Max(1f, spriteRect.height);
                Rect fitRect = spriteRect;
                if (spriteAspect > boxAspect)
                {
                    float fittedH = spriteRect.width / spriteAspect;
                    fitRect = new Rect(spriteRect.x, spriteRect.y + (spriteRect.height - fittedH) * 0.5f, spriteRect.width, fittedH);
                }
                else
                {
                    float fittedW = spriteRect.height * spriteAspect;
                    fitRect = new Rect(spriteRect.x + (spriteRect.width - fittedW) * 0.5f, spriteRect.y, fittedW, spriteRect.height);
                }
                Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
                GUI.DrawTextureWithTexCoords(fitRect, tex, uv, true);
            }

            if (_screamStyle == null)
            {
                _screamStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 32,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.LowerCenter,
                    richText = true
                };
            }
            _screamStyle.normal.textColor = _killerThemeColor;

            GUI.Label(
                new Rect(0, sh - 125, sw, 100),
                $"<b>{_killerDisplayName}!</b>\n<size=18><color=#ffffff>{_killFlavorDescription}</color></size>",
                _screamStyle
            );
        }
    }
}
