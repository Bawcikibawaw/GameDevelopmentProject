using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Tylerland.Config;
using Tylerland.Core;
using Tylerland.UI;

namespace Tylerland.Minigames
{
    public enum RetroMinigameType
    {
        SandyRepair = 1,    // Night 1 -> Spiked Mace
        OrvilleMedical = 2, // Night 2 -> Harpoon
        ErlePatrol = 3,     // Night 3 -> Electric Gun
        TylerStage = 4,     // Night 4 -> Shotgun
        VesselCreate = 5    // Post-Night 5 True Route -> Night 6 Vessel (no newspaper)
    }

    /// <summary>
    /// Full FNAF-style 8-bit Atari arcade minigame player wrapped inside an authentic VHS tape / CRT TV presentation.
    /// Runs inside a 320x180 pixel-snapped virtual playfield with swappable MinigameArtConfig sprites (falling back
    /// automatically to crisp procedural pixel-art placeholders), animated VHS scanlines, rolling tracking snow,
    /// chromatic horror glitches, VCR OSD, and 8-bit procedural audio. Zero failure states per GDD pp.28-29 & p.35.
    /// </summary>
    public class RetroMinigamePlayer : MonoBehaviour
    {
        private const float VirtualW = 320f;
        private const float VirtualH = 180f;

        private RetroMinigameType _type;
        private MinigameArtConfig _art;
        private Action _onComplete;
        private Action _onSkipReplay;
        private bool _allowSkip;

        // UI & VHS CRT layers
        private RectTransform _screenViewport;
        private RectTransform _playfieldRoot;
        private RectTransform _mapLayer;
        private RectTransform _entityLayer;
        private RectTransform _fxLayer;
        private RawImage _vhsNoiseImg;
        private RawImage _scanlineImg;
        private Image _redFlashImg;
        private Image _blackFadeImg;
        private Text _osdPlayText;
        private Text _osdTimeText;
        private Text _osdTapeLabel;
        private Text _subtitleText;
        private Text _centerCardText;
        private GameObject _centerCardBg;
        private Text _controlsHintText;

        // Static cached CRT textures
        private static Texture2D _scanlineTex;
        private static Texture2D _vignetteTex;

        // Common player entity & animation state
        private RectTransform _playerRt;
        private Image _playerImg;
        private Sprite _playerSprite1;
        private Sprite _playerSprite2;
        private Vector2 _playerPos;
        private float _walkAnimTimer;
        private bool _walkFrame;
        private float _stepSoundTimer;
        private bool _playerFacingLeft;

        // Objective arrow & spark FX
        private RectTransform _beaconRt;
        private Image _beaconImg;
        private RectTransform _sparkRt;
        private Image _sparkImg;
        private float _sparkTimer;

        // VHS effect state
        private float _elapsed;
        private float _noiseTimer;
        private int _noiseSeed = 1337;
        private float _glitchLevel = 0.08f;
        private float _targetGlitchLevel = 0.08f;
        private float _shakeTimer;
        private float _shakeMagnitude;
        private float _redFlashAlpha;
        private bool _finished;
        private float _endSequenceTimer;
        private bool _inEndSequence;

        // Progress bar for repair/bandage/create interaction
        private GameObject _actionBarRoot;
        private RectTransform _actionBarFill;

        // ---------- Game-Specific State ----------
        // 1. Sandy (4 repairs: Chair, Table, Door, Staff Arm)
        private int _sandyTaskIdx;
        private int _sandyTaps;
        private readonly Vector2[] _sandyTargets = new Vector2[4];
        private readonly Image[] _sandyPropImgs = new Image[4];
        private readonly RectTransform[] _sandyPropRts = new RectTransform[4];
        private bool _sandyHorrorReveal;
        private float _sandyHorrorTimer;

        // 2. Orville (3 injured children)
        private int _orvilleChildIdx;
        private readonly Vector2[] _orvilleChildPos = new Vector2[3];
        private readonly Image[] _orvilleChildImgs = new Image[3];
        private readonly RectTransform[] _orvilleChildRts = new RectTransform[3];
        private bool _orvilleBeatPause;
        private float _orvilleBeatTimer;

        // 3. Erle (3 police pursuits on scrolling road)
        private int _erleStage;
        private readonly List<RectTransform> _roadDashes = new List<RectTransform>();
        private readonly List<RectTransform> _roadProps = new List<RectTransform>();
        private RectTransform _suspectRt;
        private Image _suspectImg;
        private Vector2 _suspectPos;
        private float _suspectWeavePhase;
        private float _sirenTimer;
        private bool _erleCatchPause;
        private float _erleCatchTimer;
        private bool _erleTruthRevealed;

        // 4. Tyler (3 stage entrances)
        private int _tylerStage;
        private RectTransform _curtainLeftRt;
        private RectTransform _curtainRightRt;
        private float _curtainOpenT;
        private bool _curtainClosing;
        private bool _curtainOpening;
        private readonly List<Image> _crowdImgs = new List<Image>();
        private readonly List<RectTransform> _crowdRts = new List<RectTransform>();
        private Image _spotlightImg;
        private bool _tylerPerformedThisStage;
        private float _tylerBeatTimer;
        private bool _tylerShowGreatShowCard;

        // 5. Vessel CREATE (4 chambers -> return center -> 4 emerge -> 4 lines)
        private readonly bool[] _createDone = new bool[4];
        private readonly Vector2[] _createChamberPos = new Vector2[4];
        private readonly RectTransform[] _createShellRts = new RectTransform[4];
        private readonly Image[] _createShellImgs = new Image[4];
        private readonly Image[] _createPedestalImgs = new Image[4];
        private Image _centerSigilImg;
        private bool _createClimaxWalk;
        private float _createClimaxWalkT;
        private bool _createDialogueActive;
        private int _createDialogueIdx;
        private float _createDialogueTimer;

        private static readonly string[] CreateLines =
        {
            "WE ARE THE ONE.",
            "WE ARE TOGETHER.",
            "WE ARE PERCY.",
            "PERCIVAL SUMMERS."
        };

        public static RetroMinigamePlayer Mount(
            Transform parent,
            RetroMinigameType type,
            bool allowSkip,
            Action onComplete,
            Action onSkipReplay)
        {
            var go = new GameObject("RetroMinigamePlayer_" + type, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var player = go.AddComponent<RetroMinigamePlayer>();
            player.Initialize(type, allowSkip, onComplete, onSkipReplay);
            return player;
        }

        private void Initialize(RetroMinigameType type, bool allowSkip, Action onComplete, Action onSkipReplay)
        {
            _type = type;
            _allowSkip = allowSkip;
            _onComplete = onComplete;
            _onSkipReplay = onSkipReplay;
            _art = MinigameArtConfig.LoadOrResolve();

            BuildCrtCabinetAndVhsLayers();
            BuildMinigameScene();

            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetVhsTapeInsertClip(), 0.9f, ignoreListenerPause: true);
            TriggerGlitch(0.65f, 0.25f, 4f);
        }

        #region VHS CRT Cabinet & Overlay Construction
        private void BuildCrtCabinetAndVhsLayers()
        {
            // Pitch-black CRT monitor outer cabinet
            var bg = TylerlandUIKit.CreatePanel(transform, "CabinetBG", new Color(0.02f, 0.02f, 0.025f, 1f), true);

            // Retro TV bezel frame (classic wide VHS 16:9 / CRT proportion centered with dark casing)
            var bezel = TylerlandUIKit.CreatePanel(bg, "CrtBezel", new Color(0.07f, 0.075f, 0.085f, 1f), false);
            bezel.anchorMin = new Vector2(0.055f, 0.045f);
            bezel.anchorMax = new Vector2(0.945f, 0.955f);
            bezel.offsetMin = Vector2.zero;
            bezel.offsetMax = Vector2.zero;
            TylerlandUIKit.AddBorder(bezel.gameObject, new Color(0.20f, 0.22f, 0.26f, 0.85f), 4f);

            // Inner masked CRT screen viewport
            var screenGo = new GameObject("CrtScreenViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            screenGo.transform.SetParent(bezel, false);
            _screenViewport = screenGo.GetComponent<RectTransform>();
            _screenViewport.anchorMin = new Vector2(0.018f, 0.032f);
            _screenViewport.anchorMax = new Vector2(0.982f, 0.968f);
            _screenViewport.offsetMin = Vector2.zero;
            _screenViewport.offsetMax = Vector2.zero;
            screenGo.GetComponent<Image>().color = new Color(0.025f, 0.028f, 0.035f, 1f);

            // Playfield root (supports VHS horizontal jitter & screen shake!)
            var pfGo = new GameObject("PlayfieldRoot", typeof(RectTransform));
            pfGo.transform.SetParent(_screenViewport, false);
            _playfieldRoot = pfGo.GetComponent<RectTransform>();
            _playfieldRoot.anchorMin = Vector2.zero;
            _playfieldRoot.anchorMax = Vector2.one;
            _playfieldRoot.offsetMin = Vector2.zero;
            _playfieldRoot.offsetMax = Vector2.zero;

            _mapLayer = CreateFullLayer(_playfieldRoot, "MapLayer");
            _entityLayer = CreateFullLayer(_playfieldRoot, "EntityLayer");
            _fxLayer = CreateFullLayer(_playfieldRoot, "FxLayer");

            // Objective pulsing yellow pixel beacon
            var bGo = new GameObject("ObjectiveBeacon", typeof(RectTransform), typeof(Image));
            bGo.transform.SetParent(_fxLayer, false);
            _beaconRt = bGo.GetComponent<RectTransform>();
            _beaconImg = bGo.GetComponent<Image>();
            _beaconImg.sprite = RetroPixelSpriteBank.GetOrFallback(_art != null ? _art.arrowBeacon : null, "arrow_beacon");
            _beaconImg.preserveAspect = true;
            _beaconImg.raycastTarget = false;
            SetVirtualSize(_beaconRt, 14f, 14f);
            bGo.SetActive(false);

            // Spark burst FX
            var sGo = new GameObject("SparkFX", typeof(RectTransform), typeof(Image));
            sGo.transform.SetParent(_fxLayer, false);
            _sparkRt = sGo.GetComponent<RectTransform>();
            _sparkImg = sGo.GetComponent<Image>();
            _sparkImg.sprite = RetroPixelSpriteBank.GetOrFallback(_art != null ? _art.sparkBurst : null, "spark_burst");
            _sparkImg.preserveAspect = true;
            _sparkImg.raycastTarget = false;
            SetVirtualSize(_sparkRt, 22f, 22f);
            sGo.SetActive(false);

            // Action progress bar (tiny 8-bit bar above player during repair/bandage)
            _actionBarRoot = new GameObject("ActionBar", typeof(RectTransform), typeof(Image));
            _actionBarRoot.transform.SetParent(_fxLayer, false);
            var barRt = _actionBarRoot.GetComponent<RectTransform>();
            SetVirtualSize(barRt, 26f, 4f);
            _actionBarRoot.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.10f, 0.95f);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(_actionBarRoot.transform, false);
            _actionBarFill = fillGo.GetComponent<RectTransform>();
            _actionBarFill.anchorMin = Vector2.zero;
            _actionBarFill.anchorMax = new Vector2(0f, 1f);
            _actionBarFill.offsetMin = Vector2.zero;
            _actionBarFill.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = new Color(0.98f, 0.85f, 0.25f, 1f);
            _actionBarRoot.SetActive(false);

            // Red horror flash wash
            var rfGo = new GameObject("RedFlash", typeof(RectTransform), typeof(Image));
            rfGo.transform.SetParent(_screenViewport, false);
            var rfRt = rfGo.GetComponent<RectTransform>();
            rfRt.anchorMin = Vector2.zero;
            rfRt.anchorMax = Vector2.one;
            rfRt.offsetMin = Vector2.zero;
            rfRt.offsetMax = Vector2.zero;
            _redFlashImg = rfGo.GetComponent<Image>();
            _redFlashImg.color = new Color(0.85f, 0.04f, 0.06f, 0f);
            _redFlashImg.raycastTarget = false;

            // Dramatic Atari center card ("GREAT SHOW!", "WE ARE THE ONE.", etc.)
            var ccGo = new GameObject("CenterCard", typeof(RectTransform), typeof(Image));
            ccGo.transform.SetParent(_screenViewport, false);
            var ccRt = ccGo.GetComponent<RectTransform>();
            ccRt.anchorMin = new Vector2(0.08f, 0.28f);
            ccRt.anchorMax = new Vector2(0.92f, 0.72f);
            ccRt.offsetMin = Vector2.zero;
            ccRt.offsetMax = Vector2.zero;
            ccGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.86f);
            TylerlandUIKit.AddBorder(ccGo, new Color(0.85f, 0.15f, 0.18f, 0.9f), 2.5f);
            _centerCardText = TylerlandUIKit.CreateText(ccGo.transform, "", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            _centerCardText.rectTransform.anchorMin = Vector2.zero;
            _centerCardText.rectTransform.anchorMax = Vector2.one;
            _centerCardText.rectTransform.offsetMin = new Vector2(28f, 18f);
            _centerCardText.rectTransform.offsetMax = new Vector2(-28f, -18f);
            _centerCardBg = ccGo;
            _centerCardBg.SetActive(false);

            // VHS Scanlines overlay (crisp alternating phosphor lines)
            var scanGo = new GameObject("VhsScanlines", typeof(RectTransform), typeof(RawImage));
            scanGo.transform.SetParent(_screenViewport, false);
            var scanRt = scanGo.GetComponent<RectTransform>();
            scanRt.anchorMin = Vector2.zero;
            scanRt.anchorMax = Vector2.one;
            scanRt.offsetMin = Vector2.zero;
            scanRt.offsetMax = Vector2.zero;
            _scanlineImg = scanGo.GetComponent<RawImage>();
            _scanlineImg.texture = GetScanlineTexture();
            _scanlineImg.uvRect = new Rect(0f, 0f, 1f, 135f);
            _scanlineImg.color = new Color(1f, 1f, 1f, 0.36f);
            _scanlineImg.raycastTarget = false;

            // Animated VHS tracking snow & static noise overlay
            var noiseGo = new GameObject("VhsTrackingNoise", typeof(RectTransform), typeof(RawImage));
            noiseGo.transform.SetParent(_screenViewport, false);
            var noiseRt = noiseGo.GetComponent<RectTransform>();
            noiseRt.anchorMin = Vector2.zero;
            noiseRt.anchorMax = Vector2.one;
            noiseRt.offsetMin = Vector2.zero;
            noiseRt.offsetMax = Vector2.zero;
            _vhsNoiseImg = noiseGo.GetComponent<RawImage>();
            _vhsNoiseImg.texture = RetroPixelSpriteBank.GetAnimatedVhsNoiseTexture(_noiseSeed, _glitchLevel);
            _vhsNoiseImg.color = Color.white;
            _vhsNoiseImg.raycastTarget = false;

            // CRT Curved Vignette overlay
            var vigGo = new GameObject("CrtVignette", typeof(RectTransform), typeof(RawImage));
            vigGo.transform.SetParent(_screenViewport, false);
            var vigRt = vigGo.GetComponent<RectTransform>();
            vigRt.anchorMin = Vector2.zero;
            vigRt.anchorMax = Vector2.one;
            vigRt.offsetMin = Vector2.zero;
            vigRt.offsetMax = Vector2.zero;
            var vigRaw = vigGo.GetComponent<RawImage>();
            vigRaw.texture = GetVignetteTexture();
            vigRaw.color = new Color(1f, 1f, 1f, 0.85f);
            vigRaw.raycastTarget = false;

            // Authentic VCR OSD (On-Screen Display)
            _osdPlayText = CreateVcrText(_screenViewport, "● PLAY ►", 26, new Color(0.86f, 0.98f, 0.88f, 0.92f), TextAnchor.UpperLeft,
                new Vector2(0.025f, 0.88f), new Vector2(0.42f, 0.965f));
            _osdTapeLabel = CreateVcrText(_screenViewport, GetTapeHeaderLabel(), 20, new Color(0.82f, 0.90f, 0.95f, 0.85f), TextAnchor.UpperCenter,
                new Vector2(0.30f, 0.89f), new Vector2(0.70f, 0.965f));
            _osdTimeText = CreateVcrText(_screenViewport, "SP  CH-03\n00:00:00", 21, new Color(0.86f, 0.98f, 0.88f, 0.90f), TextAnchor.UpperRight,
                new Vector2(0.68f, 0.84f), new Vector2(0.975f, 0.965f));

            // Bottom VHS subtitle & objective bar
            var subBg = TylerlandUIKit.CreatePanel(_screenViewport, "SubtitleStrip", new Color(0f, 0f, 0f, 0.62f), false);
            subBg.anchorMin = new Vector2(0.02f, 0.025f);
            subBg.anchorMax = new Vector2(0.98f, 0.135f);
            subBg.offsetMin = Vector2.zero;
            subBg.offsetMax = Vector2.zero;
            subBg.GetComponent<Image>().raycastTarget = false;

            _subtitleText = CreateVcrText(subBg, "", 22, new Color(0.96f, 0.96f, 0.92f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0.05f), new Vector2(0.72f, 0.95f));
            _controlsHintText = CreateVcrText(subBg, "WASD / ARROWS: MOVE   •   SPACE / E: ACT", 17, new Color(0.76f, 0.86f, 0.78f, 0.88f), TextAnchor.MiddleRight,
                new Vector2(0.68f, 0.05f), new Vector2(0.98f, 0.95f));

            // Optional Skip Replay button (strictly for repeat runs where weapon is already unlocked, GDD p.29)
            if (_allowSkip && _onSkipReplay != null)
            {
                var skipBtn = TylerlandUIKit.CreateButton(_screenViewport, "⏭ SKIP TAPE → SOUL SHOP", new Color(0.18f, 0.18f, 0.24f, 0.90f), () =>
                {
                    if (_finished) return;
                    _finished = true;
                    _onSkipReplay?.Invoke();
                }, 40f, 16);
                var skipRt = skipBtn.GetComponent<RectTransform>();
                skipRt.anchorMin = new Vector2(0.74f, 0.155f);
                skipRt.anchorMax = new Vector2(0.975f, 0.215f);
                skipRt.offsetMin = Vector2.zero;
                skipRt.offsetMax = Vector2.zero;
            }

            // Final fade-to-black overlay
            var fadeGo = new GameObject("EndFade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(_screenViewport, false);
            var fadeRt = fadeGo.GetComponent<RectTransform>();
            fadeRt.anchorMin = Vector2.zero;
            fadeRt.anchorMax = Vector2.one;
            fadeRt.offsetMin = Vector2.zero;
            fadeRt.offsetMax = Vector2.zero;
            _blackFadeImg = fadeGo.GetComponent<Image>();
            _blackFadeImg.color = new Color(0f, 0f, 0f, 0f);
            _blackFadeImg.raycastTarget = false;
        }

        private string GetTapeHeaderLabel()
        {
            switch (_type)
            {
                case RetroMinigameType.SandyRepair: return "TAPE #01 — SANDY MAINTENANCE (1987)";
                case RetroMinigameType.OrvilleMedical: return "TAPE #02 — ORVILLE MED-BAY (1987)";
                case RetroMinigameType.ErlePatrol: return "TAPE #03 — SHERIFF ERLE PATROL (1987)";
                case RetroMinigameType.TylerStage: return "TAPE #04 — TYLER MAIN STAGE (1987)";
                default: return "TAPE #00 — ARCHIVE: CREATE (CORRUPTED)";
            }
        }

        private static RectTransform CreateFullLayer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Text CreateVcrText(Transform parent, string text, int size, Color col, TextAnchor anchor, Vector2 min, Vector2 max)
        {
            var t = TylerlandUIKit.CreateText(parent, text, size, col, anchor, FontStyle.Bold);
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static Texture2D GetScanlineTexture()
        {
            if (_scanlineTex != null) return _scanlineTex;
            _scanlineTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            _scanlineTex.filterMode = FilterMode.Point;
            _scanlineTex.wrapMode = TextureWrapMode.Repeat;
            _scanlineTex.SetPixels32(new[]
            {
                new Color32(0, 0, 0, 155), new Color32(0, 0, 0, 155),
                new Color32(0, 0, 0, 0),   new Color32(0, 0, 0, 0)
            });
            _scanlineTex.Apply(false, true);
            return _scanlineTex;
        }

        private static Texture2D GetVignetteTexture()
        {
            if (_vignetteTex != null) return _vignetteTex;
            const int S = 128;
            _vignetteTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            _vignetteTex.filterMode = FilterMode.Bilinear;
            _vignetteTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y / (float)(S - 1)) * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (float)(S - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 0.95f);
                    float a = Mathf.Clamp01((d - 0.62f) / 0.65f);
                    a = a * a;
                    px[y * S + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 230f));
                }
            }
            _vignetteTex.SetPixels32(px);
            _vignetteTex.Apply(false, true);
            return _vignetteTex;
        }
        #endregion

        #region Virtual 320x180 Pixel Coordinate Helpers
        private static void SetVirtualRect(RectTransform rt, float x, float y, float w, float h)
        {
            // Snap to integer virtual pixels for crisp Atari aesthetic
            float sx = Mathf.Round(x);
            float sy = Mathf.Round(y);
            float sw = Mathf.Round(w);
            float sh = Mathf.Round(h);
            rt.anchorMin = new Vector2(sx / VirtualW, sy / VirtualH);
            rt.anchorMax = new Vector2((sx + sw) / VirtualW, (sy + sh) / VirtualH);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetVirtualCenter(RectTransform rt, Vector2 center, float w, float h)
        {
            SetVirtualRect(rt, center.x - w * 0.5f, center.y - h * 0.5f, w, h);
        }

        private static void SetVirtualSize(RectTransform rt, float w, float h)
        {
            SetVirtualCenter(rt, new Vector2(VirtualW * 0.5f, VirtualH * 0.5f), w, h);
        }

        private Image CreateMapRect(string name, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_mapLayer, false);
            var img = go.GetComponent<Image>();
            img.sprite = TylerlandUIKit.WhiteSprite;
            img.color = color;
            img.raycastTarget = false;
            SetVirtualRect(go.GetComponent<RectTransform>(), x, y, w, h);
            return img;
        }

        private Image CreateEntitySprite(string name, Sprite sprite, Vector2 center, float w, float h, out RectTransform rt)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_entityLayer, false);
            rt = go.GetComponent<RectTransform>();
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            SetVirtualCenter(rt, center, w, h);
            return img;
        }

        private void SpawnPlayer(Sprite s1, Sprite s2, Vector2 startPos, float w = 22f, float h = 22f)
        {
            _playerSprite1 = s1;
            _playerSprite2 = s2 != null ? s2 : s1;
            _playerPos = startPos;
            _playerImg = CreateEntitySprite("Player", _playerSprite1, _playerPos, w, h, out _playerRt);
        }
        #endregion

        #region Scene Builders for All 5 GDD Minigames
        private void BuildMinigameScene()
        {
            switch (_type)
            {
                case RetroMinigameType.SandyRepair: BuildSandyScene(); break;
                case RetroMinigameType.OrvilleMedical: BuildOrvilleScene(); break;
                case RetroMinigameType.ErlePatrol: BuildErleScene(); break;
                case RetroMinigameType.TylerStage: BuildTylerScene(); break;
                case RetroMinigameType.VesselCreate: BuildCreateScene(); break;
            }
        }

        // ---------------- 1. NIGHT 1: SANDY'S REPAIR SHIFT ----------------
        private void BuildSandyScene()
        {
            if (_art != null && _art.sandyMapBackground != null)
            {
                var bg = CreateMapRect("SandyCustomBG", 0, 0, VirtualW, VirtualH, Color.white);
                bg.sprite = RetroPixelSpriteBank.GetOrFallback(_art.sandyMapBackground, "sandy_bg");
            }
            else
            {
                // Retro FNAF diner floor + backstage room
                CreateMapRect("OuterVoid", 0, 0, VirtualW, VirtualH, new Color(0.03f, 0.025f, 0.04f));
                CreateMapRect("WallOuter", 18, 24, 284, 134, new Color(0.24f, 0.16f, 0.28f));
                CreateMapRect("FloorBase", 24, 30, 272, 122, new Color(0.11f, 0.09f, 0.14f));

                // Atari checkered dining tiles on left two-thirds
                for (int tx = 0; tx < 11; tx++)
                {
                    for (int ty = 0; ty < 7; ty++)
                    {
                        if ((tx + ty) % 2 == 0)
                            CreateMapRect($"Tile_{tx}_{ty}", 24 + tx * 16, 30 + ty * 17, 16, 17, new Color(0.16f, 0.13f, 0.20f));
                    }
                }

                // Backstage divider wall with doorway gap
                CreateMapRect("DividerTop", 204, 108, 8, 44, new Color(0.28f, 0.18f, 0.30f));
                CreateMapRect("DividerBot", 204, 30, 8, 42, new Color(0.28f, 0.18f, 0.30f));
                // Backstage concrete floor + workbench
                CreateMapRect("BackstageFloor", 212, 30, 84, 122, new Color(0.08f, 0.09f, 0.10f));
                CreateMapRect("Workbench", 268, 44, 22, 92, new Color(0.32f, 0.20f, 0.12f));
            }

            // 4 sequential tasks matching GDD p.28: 1. Chair, 2. Table, 3. Door, 4. Person's Arm
            _sandyTargets[0] = new Vector2(72f, 118f);
            _sandyTargets[1] = new Vector2(142f, 68f);
            _sandyTargets[2] = new Vector2(208f, 90f);
            _sandyTargets[3] = new Vector2(252f, 90f);

            _sandyPropImgs[0] = CreateEntitySprite("Chair", RetroPixelSpriteBank.GetOrFallback(_art.chairBroken, "chair_broken"), _sandyTargets[0], 22f, 22f, out _sandyPropRts[0]);
            _sandyPropImgs[1] = CreateEntitySprite("Table", RetroPixelSpriteBank.GetOrFallback(_art.tableBroken, "table_broken"), _sandyTargets[1], 28f, 24f, out _sandyPropRts[1]);
            _sandyPropImgs[2] = CreateEntitySprite("Door", RetroPixelSpriteBank.GetOrFallback(_art.doorBroken, "door_broken"), _sandyTargets[2], 22f, 28f, out _sandyPropRts[2]);
            _sandyPropImgs[3] = CreateEntitySprite("StaffMember", RetroPixelSpriteBank.GetOrFallback(_art.staffIdle, "staff_idle"), _sandyTargets[3], 22f, 24f, out _sandyPropRts[3]);

            SpawnPlayer(
                RetroPixelSpriteBank.GetOrFallback(_art.sandyWalk1, "sandy_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.sandyWalk2, "sandy_2"),
                new Vector2(54f, 64f), 22f, 24f);

            _sandyTaskIdx = 0;
            _sandyTaps = 0;
            _subtitleText.text = "TASK 1/4: WALK TO THE BROKEN CHAIR & PRESS [SPACE / E] TO REPAIR.";
        }

        // ---------------- 2. NIGHT 2: ORVILLE'S MEDICAL BAY ----------------
        private void BuildOrvilleScene()
        {
            if (_art != null && _art.orvilleMapBackground != null)
            {
                var bg = CreateMapRect("OrvilleCustomBG", 0, 0, VirtualW, VirtualH, Color.white);
                bg.sprite = RetroPixelSpriteBank.GetOrFallback(_art.orvilleMapBackground, "orville_bg");
            }
            else
            {
                // Retro teal/white clinic floor + medical cots + red cross rug
                CreateMapRect("OuterVoid", 0, 0, VirtualW, VirtualH, new Color(0.02f, 0.04f, 0.05f));
                CreateMapRect("ClinicWall", 18, 24, 284, 134, new Color(0.16f, 0.34f, 0.38f));
                CreateMapRect("ClinicFloor", 24, 30, 272, 122, new Color(0.10f, 0.16f, 0.18f));

                for (int tx = 0; tx < 17; tx++)
                {
                    for (int ty = 0; ty < 7; ty++)
                    {
                        if ((tx + ty) % 2 == 0)
                            CreateMapRect($"MedTile_{tx}_{ty}", 24 + tx * 16, 30 + ty * 17, 16, 17, new Color(0.13f, 0.21f, 0.24f));
                    }
                }

                // Center white/red medical cross emblem on floor
                CreateMapRect("CrossV", 154, 72, 12, 36, new Color(0.55f, 0.12f, 0.15f, 0.55f));
                CreateMapRect("CrossH", 142, 84, 36, 12, new Color(0.55f, 0.12f, 0.15f, 0.55f));

                // 3 clinic cots
                CreateMapRect("Cot1", 40, 114, 34, 18, new Color(0.75f, 0.80f, 0.84f, 0.45f));
                CreateMapRect("Cot2", 143, 122, 34, 18, new Color(0.75f, 0.80f, 0.84f, 0.45f));
                CreateMapRect("Cot3", 242, 114, 34, 18, new Color(0.75f, 0.80f, 0.84f, 0.45f));
            }

            _orvilleChildPos[0] = new Vector2(58f, 118f);
            _orvilleChildPos[1] = new Vector2(160f, 126f);
            _orvilleChildPos[2] = new Vector2(260f, 118f);

            for (int i = 0; i < 3; i++)
            {
                _orvilleChildImgs[i] = CreateEntitySprite(
                    $"Child_{i + 1}",
                    RetroPixelSpriteBank.GetOrFallback(_art.childInjured, "child_injured"),
                    _orvilleChildPos[i], 20f, 22f, out _orvilleChildRts[i]);
            }

            SpawnPlayer(
                RetroPixelSpriteBank.GetOrFallback(_art.orvilleWalk1, "orville_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.orvilleWalk2, "orville_2"),
                new Vector2(160f, 54f), 24f, 26f);

            _orvilleChildIdx = 0;
            _subtitleText.text = "PATIENT 1/3: WALK TO THE FIRST CHILD & PRESS [SPACE / E] TO BANDAGE.";
        }

        // ---------------- 3. NIGHT 3: SHERIFF ERLE'S PATROL ----------------
        private void BuildErleScene()
        {
            if (_art != null && _art.erleRoadBackground != null)
            {
                var bg = CreateMapRect("ErleCustomBG", 0, 0, VirtualW, VirtualH, Color.white);
                bg.sprite = RetroPixelSpriteBank.GetOrFallback(_art.erleRoadBackground, "erle_bg");
            }
            else
            {
                // Desert Texas roadside + 3-lane Atari asphalt road
                CreateMapRect("DesertBG", 0, 0, VirtualW, VirtualH, new Color(0.18f, 0.11f, 0.08f));
                CreateMapRect("RoadBorderL", 78, 0, 6, VirtualH, new Color(0.75f, 0.65f, 0.45f));
                CreateMapRect("RoadBorderR", 236, 0, 6, VirtualH, new Color(0.75f, 0.65f, 0.45f));
                CreateMapRect("RoadAsphalt", 84, 0, 152, VirtualH, new Color(0.11f, 0.11f, 0.14f));
            }

            // Scrolling yellow lane dividers (2 columns x 6 dashes)
            _roadDashes.Clear();
            for (int col = 0; col < 2; col++)
            {
                float lx = col == 0 ? 132f : 186f;
                for (int r = 0; r < 6; r++)
                {
                    var d = CreateMapRect($"Dash_{col}_{r}", lx, r * 34f, 4f, 16f, new Color(0.95f, 0.80f, 0.22f));
                    _roadDashes.Add(d.rectTransform);
                }
            }

            // Scrolling roadside pixel buildings/cacti
            _roadProps.Clear();
            for (int i = 0; i < 6; i++)
            {
                bool leftSide = (i % 2 == 0);
                float px = leftSide ? 28f : 264f;
                float py = i * 34f;
                var p = CreateMapRect($"RoadProp_{i}", px, py, 22f, 16f, leftSide ? new Color(0.12f, 0.36f, 0.16f) : new Color(0.32f, 0.18f, 0.14f));
                _roadProps.Add(p.rectTransform);
            }

            _suspectPos = new Vector2(160f, 140f);
            _suspectImg = CreateEntitySprite(
                "Suspect",
                RetroPixelSpriteBank.GetOrFallback(_art.suspectRun1, "suspect_1"),
                _suspectPos, 18f, 20f, out _suspectRt);

            SpawnPlayer(
                RetroPixelSpriteBank.GetOrFallback(_art.erleCar1, "erle_car_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.erleCar2, "erle_car_2"),
                new Vector2(160f, 52f), 26f, 30f);

            _erleStage = 0;
            _erleTruthRevealed = false;
            _subtitleText.text = "PURSUIT 1/3: STEER [WASD / ARROWS] TO INTERCEPT THE FLEEING SUSPECT!";
        }

        // ---------------- 4. NIGHT 4: TYLER'S STAGE SHOW ----------------
        private void BuildTylerScene()
        {
            if (_art != null && _art.tylerStageBackground != null)
            {
                var bg = CreateMapRect("TylerCustomBG", 0, 0, VirtualW, VirtualH, Color.white);
                bg.sprite = RetroPixelSpriteBank.GetOrFallback(_art.tylerStageBackground, "tyler_bg");
            }
            else
            {
                // Side-view FNAF theater: dark backstage wall, starry backdrop, wooden stage floor, audience pit
                CreateMapRect("TheaterWall", 0, 0, VirtualW, VirtualH, new Color(0.05f, 0.03f, 0.08f));
                // Starry stage sky
                for (int i = 0; i < 16; i++)
                {
                    float sx = 24f + ((i * 53) % 270);
                    float sy = 102f + ((i * 29) % 56);
                    CreateMapRect($"Star_{i}", sx, sy, 3f, 3f, new Color(0.95f, 0.85f, 0.35f, 0.7f));
                }
                // Wooden elevated stage platform
                CreateMapRect("StageDeck", 16, 62, 288, 22, new Color(0.36f, 0.20f, 0.12f));
                CreateMapRect("StageApron", 16, 54, 288, 8, new Color(0.22f, 0.11f, 0.07f));
                // Audience pit floor
                CreateMapRect("AudiencePit", 16, 20, 288, 34, new Color(0.07f, 0.05f, 0.09f));
            }

            // Center spotlight cone
            _spotlightImg = CreateMapRect("Spotlight", 142, 62, 68, 100, new Color(1f, 0.94f, 0.62f, 0.16f));

            // Audience sprites across the pit
            _crowdImgs.Clear();
            _crowdRts.Clear();
            Sprite cheerSpr = RetroPixelSpriteBank.GetOrFallback(_art.crowdCheer, "crowd_cheer");
            for (int i = 0; i < 8; i++)
            {
                float cx = 56f + i * 30f;
                var img = CreateEntitySprite($"Crowd_{i}", cheerSpr, new Vector2(cx, 38f), 22f, 24f, out var crt);
                _crowdImgs.Add(img);
                _crowdRts.Add(crt);
            }

            SpawnPlayer(
                RetroPixelSpriteBank.GetOrFallback(_art.tylerNormal1, "tyler_norm_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.tylerNormal2, "tyler_norm_2"),
                new Vector2(46f, 84f), 26f, 28f);

            // Tall crimson theater curtains (rendered in FX layer so they part and close dramatically!)
            var clGo = new GameObject("CurtainLeft", typeof(RectTransform), typeof(Image));
            clGo.transform.SetParent(_fxLayer, false);
            clGo.GetComponent<Image>().color = new Color(0.58f, 0.06f, 0.09f, 1f);
            clGo.GetComponent<Image>().raycastTarget = false;
            _curtainLeftRt = clGo.GetComponent<RectTransform>();

            var crGo = new GameObject("CurtainRight", typeof(RectTransform), typeof(Image));
            crGo.transform.SetParent(_fxLayer, false);
            crGo.GetComponent<Image>().color = new Color(0.58f, 0.06f, 0.09f, 1f);
            crGo.GetComponent<Image>().raycastTarget = false;
            _curtainRightRt = crGo.GetComponent<RectTransform>();

            _tylerStage = 0;
            _tylerPerformedThisStage = false;
            _curtainOpenT = 0f;
            _curtainOpening = true;
            _curtainClosing = false;
            ApplyCurtainVisual();
            _subtitleText.text = "ENTRANCE 1/3: WALK TYLER INTO THE CENTER SPOTLIGHT & PRESS [SPACE / E]!";
        }

        // ---------------- 5. POST-NIGHT 5: VESSEL CREATE ----------------
        private void BuildCreateScene()
        {
            if (_art != null && _art.createHubBackground != null)
            {
                var bg = CreateMapRect("CreateCustomBG", 0, 0, VirtualW, VirtualH, Color.white);
                bg.sprite = RetroPixelSpriteBank.GetOrFallback(_art.createHubBackground, "create_bg");
            }
            else
            {
                // Underground 4-direction cross layout matching Tylerland's office (Rear=Bottom, Right, Left, Center=Top)
                CreateMapRect("Void", 0, 0, VirtualW, VirtualH, new Color(0.015f, 0.01f, 0.025f));
                // Horizontal corridor + Left & Right chambers
                CreateMapRect("HorizWall", 24, 68, 272, 44, new Color(0.20f, 0.12f, 0.26f));
                CreateMapRect("HorizFloor", 28, 72, 264, 36, new Color(0.06f, 0.04f, 0.08f));
                // Vertical corridor + Top & Bottom chambers
                CreateMapRect("VertWall", 136, 22, 48, 136, new Color(0.20f, 0.12f, 0.26f));
                CreateMapRect("VertFloor", 140, 26, 40, 128, new Color(0.06f, 0.04f, 0.08f));
                // Center Hub chamber
                CreateMapRect("CenterWall", 122, 60, 76, 60, new Color(0.24f, 0.14f, 0.30f));
                CreateMapRect("CenterFloor", 126, 64, 68, 52, new Color(0.09f, 0.06f, 0.12f));
            }

            // Center sigil (lights up crimson once all 4 CREATE rituals finish)
            _centerSigilImg = CreateMapRect("CenterSigil", 150, 80, 20, 20, new Color(0.32f, 0.14f, 0.42f, 0.65f));

            // 4 chambers: 0=Rear (Sandy), 1=Right (Orville), 2=Left (Erle), 3=Center/Top (Tyler)
            _createChamberPos[0] = new Vector2(160f, 38f);
            _createChamberPos[1] = new Vector2(276f, 90f);
            _createChamberPos[2] = new Vector2(44f, 90f);
            _createChamberPos[3] = new Vector2(160f, 142f);

            Sprite[] shells =
            {
                RetroPixelSpriteBank.GetOrFallback(_art.createShellSandy, "sandy_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.createShellOrville, "orville_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.createShellErle, "erle_shell"),
                RetroPixelSpriteBank.GetOrFallback(_art.createShellTyler, "tyler_norm_1")
            };

            for (int i = 0; i < 4; i++)
            {
                _createDone[i] = false;
                _createPedestalImgs[i] = CreateMapRect($"Pedestal_{i}", _createChamberPos[i].x - 12f, _createChamberPos[i].y - 12f, 24f, 24f, new Color(0.22f, 0.10f, 0.28f, 0.55f));
                _createShellImgs[i] = CreateEntitySprite($"Shell_{i}", shells[i], _createChamberPos[i], 20f, 22f, out _createShellRts[i]);
                _createShellImgs[i].color = new Color(0.45f, 0.45f, 0.52f, 0.55f); // Dormant until created
            }

            SpawnPlayer(
                RetroPixelSpriteBank.GetOrFallback(_art.vesselWalk1, "vessel_1"),
                RetroPixelSpriteBank.GetOrFallback(_art.vesselWalk2, "vessel_2"),
                new Vector2(160f, 90f), 22f, 24f);

            _createClimaxWalk = false;
            _createDialogueActive = false;
            _createDialogueIdx = 0;
            _subtitleText.text = "CREATE (0/4): WALK TO EACH OF THE 4 CHAMBERS & PRESS [SPACE / E].";
        }
        #endregion

        #region Core Update Loop & VHS Simulation
        private void Update()
        {
            if (_finished) return;

            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;

            UpdateVhsVisuals(dt);

            if (_inEndSequence)
            {
                _endSequenceTimer += dt;
                float fade = Mathf.Clamp01((_endSequenceTimer - 0.85f) / 0.85f);
                if (_blackFadeImg != null) _blackFadeImg.color = new Color(0f, 0f, 0f, fade);
                if (_endSequenceTimer >= 1.85f)
                {
                    _finished = true;
                    _onComplete?.Invoke();
                }
                return;
            }

            Vector2 move = ReadMoveInput();
            bool actPressed = ReadActionPressed();

            switch (_type)
            {
                case RetroMinigameType.SandyRepair: UpdateSandy(dt, move, actPressed); break;
                case RetroMinigameType.OrvilleMedical: UpdateOrville(dt, move, actPressed); break;
                case RetroMinigameType.ErlePatrol: UpdateErle(dt, move, actPressed); break;
                case RetroMinigameType.TylerStage: UpdateTyler(dt, move, actPressed); break;
                case RetroMinigameType.VesselCreate: UpdateCreate(dt, move, actPressed); break;
            }
        }

        private void UpdateVhsVisuals(float dt)
        {
            // Smooth glitch decay toward baseline
            _glitchLevel = Mathf.MoveTowards(_glitchLevel, _targetGlitchLevel, dt * 1.15f);

            // Animated VHS noise & rolling tracking band at ~18 FPS
            _noiseTimer += dt;
            if (_noiseTimer >= 0.055f)
            {
                _noiseTimer = 0f;
                _noiseSeed++;
                if (_vhsNoiseImg != null)
                {
                    _vhsNoiseImg.texture = RetroPixelSpriteBank.GetAnimatedVhsNoiseTexture(_noiseSeed, _glitchLevel);
                }
            }

            // Horizontal VHS tracking wobble + screen shake
            Vector2 jitter = Vector2.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                jitter += new Vector2(UnityEngine.Random.Range(-_shakeMagnitude, _shakeMagnitude), UnityEngine.Random.Range(-_shakeMagnitude * 0.5f, _shakeMagnitude * 0.5f));
            }
            if (_glitchLevel > 0.25f && UnityEngine.Random.value < _glitchLevel * 0.5f)
            {
                jitter.x += UnityEngine.Random.Range(-14f * _glitchLevel, 14f * _glitchLevel);
            }
            if (_playfieldRoot != null) _playfieldRoot.anchoredPosition = jitter;

            // Red horror wash decay
            if (_redFlashAlpha > 0f)
            {
                _redFlashAlpha = Mathf.Max(0f, _redFlashAlpha - dt * 1.6f);
                if (_redFlashImg != null) _redFlashImg.color = new Color(0.85f, 0.03f, 0.05f, _redFlashAlpha);
            }

            // Spark burst decay
            if (_sparkTimer > 0f)
            {
                _sparkTimer = Mathf.Max(0f, _sparkTimer - dt);
                if (_sparkTimer <= 0f && _sparkRt != null) _sparkRt.gameObject.SetActive(false);
            }

            // VCR OSD blinking PLAY / TRACKING indicator & ticking tape counter
            bool blink = Mathf.FloorToInt(_elapsed * 2f) % 2 == 0;
            if (_osdPlayText != null)
            {
                if (_glitchLevel > 0.45f)
                {
                    _osdPlayText.color = new Color(1f, 0.28f, 0.30f, 0.96f);
                    _osdPlayText.text = blink ? "⚠ TRACKING ERR" : "◄◄ VHS NOISE";
                }
                else
                {
                    _osdPlayText.color = new Color(0.86f, 0.98f, 0.88f, 0.92f);
                    _osdPlayText.text = blink ? "● PLAY ►" : "  PLAY ►";
                }
            }
            if (_osdTimeText != null)
            {
                int secs = Mathf.FloorToInt(_elapsed);
                int mins = secs / 60;
                int rem = secs % 60;
                _osdTimeText.text = $"SP  CH-03\n00:{mins:00}:{rem:00}";
            }
        }

        private void TriggerGlitch(float peakLevel, float shakeDur, float shakeMag, bool playAudio = false, bool heavyAudio = false)
        {
            _glitchLevel = Mathf.Max(_glitchLevel, peakLevel);
            _shakeTimer = Mathf.Max(_shakeTimer, shakeDur);
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, shakeMag);
            if (playAudio)
            {
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroGlitchClip(heavyAudio), 0.95f, ignoreListenerPause: true);
            }
        }

        private void ShowSpark(Vector2 pos, Color tint, float duration = 0.22f)
        {
            if (_sparkRt == null) return;
            SetVirtualCenter(_sparkRt, pos, 22f, 22f);
            _sparkImg.color = tint;
            _sparkRt.gameObject.SetActive(true);
            _sparkTimer = duration;
        }

        private void UpdateBeacon(Vector2 targetPos, bool active, Color color)
        {
            if (_beaconRt == null) return;
            _beaconRt.gameObject.SetActive(active);
            if (!active) return;
            float bob = Mathf.Sin(_elapsed * 7f) * 3f;
            SetVirtualCenter(_beaconRt, new Vector2(targetPos.x, targetPos.y + 18f + bob), 13f, 13f);
            _beaconImg.color = color;
        }

        private void MovePlayer(Vector2 delta, float minX, float maxX, float minY, float maxY, float w = 22f, float h = 24f)
        {
            if (delta.sqrMagnitude > 0.0001f)
            {
                _playerPos += delta;
                _playerPos.x = Mathf.Clamp(_playerPos.x, minX, maxX);
                _playerPos.y = Mathf.Clamp(_playerPos.y, minY, maxY);

                if (Mathf.Abs(delta.x) > 0.01f) _playerFacingLeft = delta.x < 0f;

                _walkAnimTimer += Time.unscaledDeltaTime;
                if (_walkAnimTimer >= 0.16f)
                {
                    _walkAnimTimer = 0f;
                    _walkFrame = !_walkFrame;
                    if (_playerImg != null) _playerImg.sprite = _walkFrame ? _playerSprite2 : _playerSprite1;
                }

                _stepSoundTimer += Time.unscaledDeltaTime;
                if (_stepSoundTimer >= 0.24f)
                {
                    _stepSoundTimer = 0f;
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroStepClip(), 0.55f, ignoreListenerPause: true);
                }
            }

            if (_playerRt != null)
            {
                SetVirtualCenter(_playerRt, _playerPos, w, h);
                _playerRt.localScale = new Vector3(_playerFacingLeft ? -1f : 1f, 1f, 1f);
            }
        }

        private void BeginTapeEndSequence(string endLabel)
        {
            if (_inEndSequence) return;
            _inEndSequence = true;
            _endSequenceTimer = 0f;
            _targetGlitchLevel = 0.85f;
            TriggerGlitch(1.0f, 0.55f, 10f, playAudio: true, heavyAudio: true);
            if (_beaconRt != null) _beaconRt.gameObject.SetActive(false);
            if (_actionBarRoot != null) _actionBarRoot.SetActive(false);
            if (!string.IsNullOrEmpty(endLabel))
            {
                _subtitleText.text = endLabel;
            }
        }
        #endregion

        #region 1. Update Sandy — 4 Sequential Repair Tasks
        private void UpdateSandy(float dt, Vector2 move, bool act)
        {
            if (_sandyHorrorReveal)
            {
                _sandyHorrorTimer += dt;
                if ((_sandyHorrorTimer > 1.2f && act) || _sandyHorrorTimer >= 4.2f)
                {
                    BeginTapeEndSequence("END OF TAPE — SPIKED MACE UNLOCKED.");
                }
                return;
            }

            // Move Sandy inside diner + backstage (pass through divider doorway at y=72..108)
            Vector2 next = _playerPos + move * 72f * dt;
            // Collide with divider wall if trying to cross x=200..216 outside doorway gap
            if (next.x > 194f && next.x < 220f && (next.y < 74f || next.y > 106f))
            {
                next.x = _playerPos.x;
            }
            MovePlayer(next - _playerPos, 36f, 260f, 40f, 140f, 22f, 24f);

            Vector2 target = _sandyTargets[_sandyTaskIdx];
            bool isTask4 = (_sandyTaskIdx == 3);
            UpdateBeacon(target, true, isTask4 ? new Color(1f, 0.22f, 0.25f) : new Color(1f, 0.90f, 0.24f));

            float dist = Vector2.Distance(_playerPos, target);
            if (isTask4)
            {
                _targetGlitchLevel = Mathf.Lerp(0.18f, 0.62f, Mathf.Clamp01(1f - dist / 120f));
            }

            if (dist <= 28f)
            {
                _actionBarRoot.SetActive(true);
                SetVirtualCenter(_actionBarRoot.GetComponent<RectTransform>(), new Vector2(_playerPos.x, _playerPos.y + 18f), 26f, 4f);
                _actionBarFill.anchorMax = new Vector2(_sandyTaps / 3f, 1f);

                if (act)
                {
                    _sandyTaps++;
                    if (!isTask4)
                    {
                        ShowSpark(target, new Color(1f, 0.92f, 0.35f));
                        ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroActionClip(false), 0.75f, ignoreListenerPause: true);
                        if (_sandyTaps >= 3)
                        {
                            _sandyTaps = 0;
                            if (_sandyTaskIdx == 0) _sandyPropImgs[0].sprite = RetroPixelSpriteBank.GetOrFallback(_art.chairFixed, "chair_fixed");
                            else if (_sandyTaskIdx == 1) _sandyPropImgs[1].sprite = RetroPixelSpriteBank.GetOrFallback(_art.tableFixed, "table_fixed");
                            else if (_sandyTaskIdx == 2) _sandyPropImgs[2].sprite = RetroPixelSpriteBank.GetOrFallback(_art.doorFixed, "door_fixed");

                            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroActionClip(true), 0.85f, ignoreListenerPause: true);
                            _sandyTaskIdx++;

                            if (_sandyTaskIdx == 1) _subtitleText.text = "CHAIR FIXED!  TASK 2/4: REPAIR THE WOBBLY TABLE [SPACE / E].";
                            else if (_sandyTaskIdx == 2) _subtitleText.text = "TABLE FIXED!  TASK 3/4: REPAIR THE BACKSTAGE DOOR [SPACE / E].";
                            else
                            {
                                TriggerGlitch(0.55f, 0.30f, 6f, playAudio: true, heavyAudio: false);
                                _subtitleText.text = "<color=#f87171>TASK 4/4: DEFECTIVE PART DETECTED IN BACKSTAGE... INSPECT IT.</color>";
                            }
                        }
                    }
                    else
                    {
                        // Task 4 Horror Reveal — GDD p.28 exact final line!
                        _actionBarRoot.SetActive(false);
                        _sandyPropImgs[3].sprite = RetroPixelSpriteBank.GetOrFallback(_art.staffHorror, "staff_horror");
                        ShowSpark(target, new Color(0.95f, 0.10f, 0.12f), 0.45f);
                        _redFlashAlpha = 0.72f;
                        _targetGlitchLevel = 0.78f;
                        TriggerGlitch(1.0f, 0.55f, 11f, playAudio: true, heavyAudio: true);
                        ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroVoiceBlipClip(0), 0.9f, ignoreListenerPause: true);

                        _sandyHorrorReveal = true;
                        _sandyHorrorTimer = 0f;
                        _centerCardBg.SetActive(true);
                        _centerCardText.color = new Color(1f, 0.75f, 0.75f);
                        _centerCardText.text = "\"His arm is too defective.\nI need to remove it and put it back properly!\"";
                        _subtitleText.text = "<color=#fca5a5>PRESS [SPACE / E] TO CONTINUE...</color>";
                    }
                }
            }
            else
            {
                _actionBarRoot.SetActive(false);
            }
        }
        #endregion

        #region 2. Update Orville — 3 Injured Children
        private void UpdateOrville(float dt, Vector2 move, bool act)
        {
            if (_orvilleBeatPause)
            {
                _orvilleBeatTimer += dt;
                if (_orvilleBeatTimer >= 2.2f || (_orvilleBeatTimer > 0.9f && act))
                {
                    _orvilleBeatPause = false;
                    _centerCardBg.SetActive(false);
                    if (_orvilleChildIdx >= 3)
                    {
                        BeginTapeEndSequence("END OF TAPE — HARPOON UNLOCKED.");
                    }
                }
                return;
            }

            MovePlayer(move * 68f * dt, 36f, 284f, 40f, 138f, 24f, 26f);

            Vector2 target = _orvilleChildPos[_orvilleChildIdx];
            bool isThird = (_orvilleChildIdx == 2);
            UpdateBeacon(target, true, isThird ? new Color(1f, 0.18f, 0.22f) : new Color(0.42f, 0.95f, 0.88f));

            float dist = Vector2.Distance(_playerPos, target);
            if (_orvilleChildIdx == 1) _targetGlitchLevel = 0.26f;
            if (_orvilleChildIdx == 2) _targetGlitchLevel = Mathf.Lerp(0.38f, 0.78f, Mathf.Clamp01(1f - dist / 140f));

            if (dist <= 28f && act)
            {
                if (_orvilleChildIdx == 0)
                {
                    // Child 1: bandage + scent of blood + slight visual glitch (GDD p.28)
                    _orvilleChildImgs[0].sprite = RetroPixelSpriteBank.GetOrFallback(_art.childBandaged, "child_bandaged");
                    ShowSpark(target, new Color(0.55f, 1f, 0.85f));
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroActionClip(true), 0.8f, ignoreListenerPause: true);
                    TriggerGlitch(0.50f, 0.22f, 5f, playAudio: true, heavyAudio: false);
                    _redFlashAlpha = 0.25f;

                    _orvilleChildIdx = 1;
                    _subtitleText.text = "<color=#fde047>SCENT OF BLOOD DETECTED...  PATIENT 2/3: BANDAGE THE SECOND CHILD.</color>";
                }
                else if (_orvilleChildIdx == 1)
                {
                    // Child 2: "brrr, brrr" sound + increasing interference (GDD p.28)
                    _orvilleChildImgs[1].sprite = RetroPixelSpriteBank.GetOrFallback(_art.childBandaged, "child_bandaged");
                    ShowSpark(target, new Color(1f, 0.35f, 0.35f), 0.35f);
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetOrvilleBrrrClip(), 1.0f, ignoreListenerPause: true);
                    TriggerGlitch(0.82f, 0.65f, 9f, playAudio: true, heavyAudio: false);
                    _redFlashAlpha = 0.45f;

                    _orvilleChildIdx = 2;
                    _orvilleBeatPause = true;
                    _orvilleBeatTimer = 0f;
                    _centerCardBg.SetActive(true);
                    _centerCardText.color = new Color(1f, 0.55f, 0.55f);
                    _centerCardText.text = "\"brrr... brrr...\"\n<size=20>BLOOD SENSOR INTERFERENCE CRITICAL</size>";
                    _subtitleText.text = "<color=#f87171>PATIENT 3/3: APPROACH THE THIRD CHILD...</color>";
                }
                else
                {
                    // Child 3: care protocol collapses; Orville loses control and bites the child's head (GDD p.28)
                    _playerPos = Vector2.Lerp(_playerPos, target, 0.65f);
                    SetVirtualCenter(_playerRt, _playerPos, 24f, 26f);
                    _orvilleChildImgs[2].sprite = RetroPixelSpriteBank.GetOrFallback(_art.childHorror, "child_horror");
                    ShowSpark(target, new Color(0.95f, 0.05f, 0.08f), 0.55f);
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetJumpscareClip("orville", false), 0.72f, ignoreListenerPause: true);
                    _redFlashAlpha = 0.85f;
                    _targetGlitchLevel = 0.92f;
                    TriggerGlitch(1.0f, 0.75f, 14f, playAudio: true, heavyAudio: true);

                    _orvilleChildIdx = 3;
                    _orvilleBeatPause = true;
                    _orvilleBeatTimer = 0f;
                    _centerCardBg.SetActive(true);
                    _centerCardText.color = new Color(1f, 0.32f, 0.35f);
                    _centerCardText.text = "CARE PROTOCOL COLLAPSED\n<size=22>\"INJURY REMOVED.\"</size>";
                    _subtitleText.text = "<color=#fca5a5>SIGNAL LOST...</color>";
                }
            }
        }
        #endregion

        #region 3. Update Erle — 3 Scrolling Police-Car Pursuits
        private void UpdateErle(float dt, Vector2 move, bool act)
        {
            if (_erleCatchPause)
            {
                _erleCatchTimer += dt;
                float hold = _erleTruthRevealed ? 3.8f : 1.65f;
                if (_erleCatchTimer >= hold || (_erleCatchTimer > 1.0f && act))
                {
                    _erleCatchPause = false;
                    _centerCardBg.SetActive(false);

                    if (_erleTruthRevealed)
                    {
                        BeginTapeEndSequence("END OF TAPE — ELECTRIC GUN UNLOCKED.");
                    }
                    else
                    {
                        // Reset for next pursuit
                        _playerPos = new Vector2(160f, 46f);
                        _suspectPos = new Vector2(115f + _erleStage * 45f, 144f);
                        _suspectRt.gameObject.SetActive(true);
                        _subtitleText.text = _erleStage == 1
                            ? "PURSUIT 2/3: CATCH THE SECOND FLEEING SUSPECT!"
                            : "<color=#fde047>PURSUIT 3/3: HIGH-SPEED CHASE — INTERCEPT TARGET!</color>";
                    }
                }
                return;
            }

            // Scroll Atari road dashes & roadside props downward
            float scrollSpeed = 120f + _erleStage * 32f;
            for (int i = 0; i < _roadDashes.Count; i++)
            {
                var rt = _roadDashes[i];
                float y = rt.anchorMin.y * VirtualH - scrollSpeed * dt;
                if (y < -18f) y += VirtualH + 24f;
                SetVirtualRect(rt, rt.anchorMin.x * VirtualW, y, 4f, 16f);
            }
            for (int i = 0; i < _roadProps.Count; i++)
            {
                var rt = _roadProps[i];
                float y = rt.anchorMin.y * VirtualH - scrollSpeed * 0.85f * dt;
                if (y < -18f) y += VirtualH + 24f;
                SetVirtualRect(rt, rt.anchorMin.x * VirtualW, y, 22f, 16f);
            }

            // Flash siren lights on Erle's police cruiser
            _walkAnimTimer += dt;
            if (_walkAnimTimer >= 0.14f)
            {
                _walkAnimTimer = 0f;
                _walkFrame = !_walkFrame;
                if (_playerImg != null) _playerImg.sprite = _walkFrame ? _playerSprite2 : _playerSprite1;
                if (_suspectImg != null) _suspectImg.sprite = _walkFrame
                    ? RetroPixelSpriteBank.GetOrFallback(_art.suspectRun2, "suspect_2")
                    : RetroPixelSpriteBank.GetOrFallback(_art.suspectRun1, "suspect_1");
            }

            _sirenTimer += dt;
            if (_sirenTimer >= 0.95f || act)
            {
                _sirenTimer = 0f;
                ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroSirenClip(), 0.55f, ignoreListenerPause: true);
            }

            // Steer cruiser on the 3-lane road (clamped between asphalt borders)
            Vector2 carDelta = new Vector2(move.x * 115f, move.y * 85f) * dt;
            _playerPos += carDelta;
            _playerPos.x = Mathf.Clamp(_playerPos.x, 98f, 222f);
            _playerPos.y = Mathf.Clamp(_playerPos.y, 38f, 148f);
            SetVirtualCenter(_playerRt, _playerPos, 26f, 30f);

            // Suspect weaves across lanes and gently drifts closer so player can always catch them
            _suspectWeavePhase += dt * (2.2f + _erleStage * 0.85f);
            float weaveTargetX = 160f + Mathf.Sin(_suspectWeavePhase) * (46f + _erleStage * 8f);
            _suspectPos.x = Mathf.MoveTowards(_suspectPos.x, weaveTargetX, (75f + _erleStage * 18f) * dt);
            _suspectPos.y = Mathf.Max(68f, _suspectPos.y - (6f + (_erleStage * 2f)) * dt);
            SetVirtualCenter(_suspectRt, _suspectPos, 18f, 20f);
            UpdateBeacon(_suspectPos, true, _erleStage == 2 ? new Color(1f, 0.25f, 0.28f) : new Color(0.35f, 0.78f, 1f));

            if (_erleStage == 2) _targetGlitchLevel = 0.34f;

            // Check interception
            if (Vector2.Distance(_playerPos, _suspectPos) <= 22f)
            {
                _suspectRt.gameObject.SetActive(false);
                UpdateBeacon(Vector2.zero, false, Color.white);
                _erleCatchPause = true;
                _erleCatchTimer = 0f;

                if (_erleStage < 2)
                {
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroActionClip(true), 0.9f, ignoreListenerPause: true);
                    ShowSpark(_suspectPos, new Color(0.40f, 0.85f, 1f), 0.35f);
                    if (_erleStage == 1) TriggerGlitch(0.45f, 0.20f, 4f, playAudio: true, heavyAudio: false);

                    _centerCardBg.SetActive(true);
                    _centerCardText.color = new Color(0.65f, 0.92f, 1f);
                    _centerCardText.text = _erleStage == 0
                        ? "\"HOWDY, PARTNER!\"\n<size=22>SUSPECT APPREHENDED (1/3)</size>"
                        : "\"JUSTICE SERVED!\"\n<size=22>SUSPECT APPREHENDED (2/3)</size>";
                    _erleStage++;
                }
                else
                {
                    // Stage 3: Image breaks down — reveals he ran people over! (GDD p.29)
                    _erleTruthRevealed = true;
                    _redFlashAlpha = 0.78f;
                    _targetGlitchLevel = 0.82f;
                    TriggerGlitch(1.0f, 0.75f, 14f, playAudio: true, heavyAudio: true);

                    // Spawn red tire skid marks & motionless victims behind the patrol car!
                    Sprite victimSpr = RetroPixelSpriteBank.GetOrFallback(_art.victimTruth, "victim_truth");
                    CreateMapRect("SkidL", _playerPos.x - 9f, 18f, 3f, Mathf.Max(20f, _playerPos.y - 24f), new Color(0.55f, 0.04f, 0.06f, 0.85f));
                    CreateMapRect("SkidR", _playerPos.x + 6f, 18f, 3f, Mathf.Max(20f, _playerPos.y - 24f), new Color(0.55f, 0.04f, 0.06f, 0.85f));

                    Vector2[] victimSpots =
                    {
                        new Vector2(Mathf.Clamp(_playerPos.x - 18f, 94f, 224f), Mathf.Max(42f, _playerPos.y - 36f)),
                        new Vector2(Mathf.Clamp(_playerPos.x + 14f, 94f, 224f), Mathf.Max(34f, _playerPos.y - 54f)),
                        new Vector2(160f, 44f)
                    };
                    for (int v = 0; v < victimSpots.Length; v++)
                    {
                        CreateEntitySprite($"VictimTruth_{v}", victimSpr, victimSpots[v], 24f, 24f, out _);
                    }

                    _centerCardBg.SetActive(true);
                    _centerCardText.color = new Color(1f, 0.38f, 0.40f);
                    _centerCardText.text = "IDENTITY SCANNER FAILURE\n<size=22>THERE WERE NO CRIMINALS.\nHE RAN THEM OVER.</size>";
                    _subtitleText.text = "<color=#fca5a5>PRESS [SPACE / E] TO CONTINUE...</color>";
                }
            }
        }
        #endregion

        #region 4. Update Tyler — 3 Stage Entrances & "GREAT SHOW!"
        private void UpdateTyler(float dt, Vector2 move, bool act)
        {
            // Curtain transitions
            if (_curtainOpening)
            {
                _curtainOpenT = Mathf.MoveTowards(_curtainOpenT, 1f, dt * 1.15f);
                ApplyCurtainVisual();
                if (_curtainOpenT >= 1f) _curtainOpening = false;
                return;
            }
            if (_curtainClosing)
            {
                _curtainOpenT = Mathf.MoveTowards(_curtainOpenT, 0f, dt * 1.35f);
                ApplyCurtainVisual();
                if (_curtainOpenT <= 0f)
                {
                    _curtainClosing = false;
                    AdvanceTylerStage();
                }
                return;
            }

            if (_tylerShowGreatShowCard)
            {
                _tylerBeatTimer += dt;
                if ((_tylerBeatTimer > 1.1f && act) || _tylerBeatTimer >= 3.4f)
                {
                    BeginTapeEndSequence("END OF TAPE — SHOTGUN UNLOCKED.");
                }
                return;
            }

            if (_tylerPerformedThisStage)
            {
                _tylerBeatTimer += dt;
                // Bounce cheerful crowd on Stages 0 & 1
                if (_tylerStage < 2)
                {
                    for (int i = 0; i < _crowdRts.Count; i++)
                    {
                        float bounce = Mathf.Abs(Mathf.Sin(_elapsed * 9f + i * 0.7f)) * 5f;
                        SetVirtualCenter(_crowdRts[i], new Vector2(56f + i * 30f, 38f + bounce), 22f, 24f);
                    }
                    // On Stage 1 Encore, flash dead crowd for 1 eerie VHS frame!
                    if (_tylerStage == 1 && _tylerBeatTimer > 0.75f && _tylerBeatTimer < 0.92f)
                    {
                        SetCrowdBloody(true);
                        TriggerGlitch(0.75f, 0.16f, 6f);
                    }
                    else if (_tylerStage == 1)
                    {
                        SetCrowdBloody(false);
                    }

                    if (_tylerBeatTimer >= 1.65f)
                    {
                        _curtainClosing = true;
                        _tylerPerformedThisStage = false;
                    }
                }
                else
                {
                    // Stage 2 (3rd entrance): bloody Tyler roaring -> "GREAT SHOW!" card (GDD p.29)
                    if (_tylerBeatTimer >= 1.55f)
                    {
                        _tylerShowGreatShowCard = true;
                        _tylerBeatTimer = 0f;
                        _centerCardBg.SetActive(true);
                        _centerCardText.color = new Color(1f, 0.88f, 0.25f);
                        _centerCardText.text = "<size=52>GREAT SHOW!</size>";
                        ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroVoiceBlipClip(4), 0.95f, ignoreListenerPause: true);
                        _subtitleText.text = "<color=#fde047>PRESS [SPACE / E] TO CONTINUE...</color>";
                    }
                }
                return;
            }

            // Walk Tyler horizontally along the wooden stage from backstage left into the spotlight
            MovePlayer(new Vector2(move.x * 74f * dt, 0f), 36f, 272f, 84f, 84f, 26f, 28f);

            Vector2 spotCenter = new Vector2(176f, 84f);
            bool isHorrorStage = (_tylerStage == 2);
            UpdateBeacon(spotCenter, true, isHorrorStage ? new Color(1f, 0.18f, 0.20f) : new Color(1f, 0.92f, 0.35f));

            if (Mathf.Abs(_playerPos.x - spotCenter.x) <= 24f && act)
            {
                _tylerPerformedThisStage = true;
                _tylerBeatTimer = 0f;
                UpdateBeacon(Vector2.zero, false, Color.white);

                if (!isHorrorStage)
                {
                    ShowSpark(new Vector2(_playerPos.x, _playerPos.y + 14f), new Color(1f, 0.94f, 0.40f), 0.45f);
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroActionClip(true), 0.9f, ignoreListenerPause: true);
                    _subtitleText.text = _tylerStage == 0
                        ? "♪ CHEERFUL TYLERLAND MELODY PLAYS — THE CROWD CHEERS! ♪"
                        : "♪ ENCORE PERFORMANCE — WAIT... WHAT WAS THAT FLICKER? ♪";
                }
                else
                {
                    // Stage 3: Bloodstained Tyler looks at bodies and roars mockingly!
                    _playerImg.sprite = _playerSprite2;
                    ShowSpark(_playerPos, new Color(0.95f, 0.08f, 0.10f), 0.6f);
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroRoarClip(), 1.0f, ignoreListenerPause: true);
                    _redFlashAlpha = 0.72f;
                    _targetGlitchLevel = 0.78f;
                    TriggerGlitch(1.0f, 0.65f, 12f, playAudio: true, heavyAudio: true);
                    _subtitleText.text = "<color=#f87171>TYLER LOOKS DOWN AT THE BODIES AND ROARS MOCKINGLY.</color>";
                }
            }
        }

        private void AdvanceTylerStage()
        {
            _tylerStage++;
            _playerPos = new Vector2(46f, 84f);
            _playerFacingLeft = false;
            SetVirtualCenter(_playerRt, _playerPos, 26f, 28f);
            _playerRt.localScale = Vector3.one;
            _curtainOpening = true;

            if (_tylerStage == 1)
            {
                _subtitleText.text = "ENTRANCE 2/3: STEP BACK ONTO THE STAGE FOR THE ENCORE [SPACE / E].";
            }
            else
            {
                // Stage 3: Bloodstained Tyler + motionless bodies + crimson spotlight
                _playerSprite1 = RetroPixelSpriteBank.GetOrFallback(_art.tylerBloody1, "tyler_blood_1");
                _playerSprite2 = RetroPixelSpriteBank.GetOrFallback(_art.tylerBloody2, "tyler_blood_2");
                _playerImg.sprite = _playerSprite1;
                SetCrowdBloody(true);
                if (_spotlightImg != null) _spotlightImg.color = new Color(0.85f, 0.08f, 0.10f, 0.24f);
                _targetGlitchLevel = 0.44f;
                TriggerGlitch(0.85f, 0.45f, 8f, playAudio: true, heavyAudio: true);
                _subtitleText.text = "<color=#f87171>ENTRANCE 3/3: STEP INTO THE CRIMSON SPOTLIGHT...</color>";
            }
        }

        private void SetCrowdBloody(bool bloody)
        {
            Sprite spr = bloody
                ? RetroPixelSpriteBank.GetOrFallback(_art.crowdBodies, "crowd_bodies")
                : RetroPixelSpriteBank.GetOrFallback(_art.crowdCheer, "crowd_cheer");
            for (int i = 0; i < _crowdImgs.Count; i++)
            {
                _crowdImgs[i].sprite = spr;
                SetVirtualCenter(_crowdRts[i], new Vector2(56f + i * 30f, bloody ? 33f : 38f), 22f, 24f);
            }
        }

        private void ApplyCurtainVisual()
        {
            // When openT=0 curtains cover 0..160 & 160..320; when openT=1 they pull back to 0..24 & 296..320
            float halfWidth = Mathf.Lerp(162f, 22f, _curtainOpenT);
            SetVirtualRect(_curtainLeftRt, 0f, 54f, halfWidth, 126f);
            SetVirtualRect(_curtainRightRt, VirtualW - halfWidth, 54f, halfWidth, 126f);
        }
        #endregion

        #region 5. Update Vessel CREATE — Underground 4-Chamber Ritual & Climax
        private void UpdateCreate(float dt, Vector2 move, bool act)
        {
            if (_createDialogueActive)
            {
                _createDialogueTimer += dt;
                if (_createDialogueTimer >= 1.85f || (_createDialogueTimer > 0.55f && act))
                {
                    _createDialogueTimer = 0f;
                    _createDialogueIdx++;
                    if (_createDialogueIdx >= CreateLines.Length)
                    {
                        BeginTapeEndSequence("VESSEL AWAKENED — NIGHT 6 BEGINS.");
                    }
                    else
                    {
                        ShowCreateDialogueLine(_createDialogueIdx);
                    }
                }
                return;
            }

            if (_createClimaxWalk)
            {
                _createClimaxWalkT = Mathf.Clamp01(_createClimaxWalkT + dt * 0.55f);
                Vector2[] surroundTargets =
                {
                    new Vector2(160f, 66f),  // Sandy below
                    new Vector2(188f, 90f),  // Orville right
                    new Vector2(132f, 90f),  // Erle left
                    new Vector2(160f, 114f)  // Tyler above
                };
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p = Vector2.Lerp(_createChamberPos[i], surroundTargets[i], _createClimaxWalkT);
                    SetVirtualCenter(_createShellRts[i], p, 20f, 22f);
                }
                _stepSoundTimer += dt;
                if (_stepSoundTimer >= 0.28f)
                {
                    _stepSoundTimer = 0f;
                    ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroStepClip(), 0.65f, ignoreListenerPause: true);
                }

                if (_createClimaxWalkT >= 1f)
                {
                    _createClimaxWalk = false;
                    _createDialogueActive = true;
                    _createDialogueIdx = 0;
                    _createDialogueTimer = 0f;
                    ShowCreateDialogueLine(0);
                }
                return;
            }

            // Constrain Vessel inside the cross-shaped underground hallways
            Vector2 next = _playerPos + move * 72f * dt;
            bool inHoriz = next.x >= 36f && next.x <= 284f && next.y >= 78f && next.y <= 102f;
            bool inVert = next.x >= 148f && next.x <= 172f && next.y >= 34f && next.y <= 146f;
            bool inCenter = next.x >= 134f && next.x <= 186f && next.y >= 72f && next.y <= 108f;
            if (!inHoriz && !inVert && !inCenter)
            {
                // Try axis slide
                Vector2 tryX = new Vector2(next.x, _playerPos.y);
                Vector2 tryY = new Vector2(_playerPos.x, next.y);
                bool okX = (tryX.x >= 36f && tryX.x <= 284f && tryX.y >= 78f && tryX.y <= 102f)
                        || (tryX.x >= 148f && tryX.x <= 172f && tryX.y >= 34f && tryX.y <= 146f)
                        || (tryX.x >= 134f && tryX.x <= 186f && tryX.y >= 72f && tryX.y <= 108f);
                bool okY = (tryY.x >= 36f && tryY.x <= 284f && tryY.y >= 78f && tryY.y <= 102f)
                        || (tryY.x >= 148f && tryY.x <= 172f && tryY.y >= 34f && tryY.y <= 146f)
                        || (tryY.x >= 134f && tryY.x <= 186f && tryY.y >= 72f && tryY.y <= 108f);
                next = okX ? tryX : (okY ? tryY : _playerPos);
            }
            MovePlayer(next - _playerPos, 36f, 284f, 34f, 146f, 22f, 24f);

            int doneCount = 0;
            int firstUndone = -1;
            for (int i = 0; i < 4; i++)
            {
                if (_createDone[i]) doneCount++;
                else if (firstUndone < 0) firstUndone = i;
            }

            if (doneCount < 4)
            {
                UpdateBeacon(_createChamberPos[firstUndone], true, new Color(0.88f, 0.45f, 1f));
                for (int i = 0; i < 4; i++)
                {
                    if (_createDone[i]) continue;
                    if (Vector2.Distance(_playerPos, _createChamberPos[i]) <= 24f && act)
                    {
                        _createDone[i] = true;
                        doneCount++;
                        _createShellImgs[i].color = Color.white;
                        _createPedestalImgs[i].color = new Color(0.85f, 0.16f, 0.24f, 0.85f);
                        ShowSpark(_createChamberPos[i], new Color(0.95f, 0.55f, 1f), 0.38f);
                        ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroVoiceBlipClip(i), 0.9f, ignoreListenerPause: true);
                        TriggerGlitch(0.55f, 0.24f, 6f, playAudio: true, heavyAudio: false);
                        _targetGlitchLevel = 0.14f + doneCount * 0.10f;

                        string[] names = { "SANDY", "ORVILLE", "ERLE", "TYLER" };
                        if (doneCount < 4)
                        {
                            _subtitleText.text = $"CREATED {names[i]} ({doneCount}/4). CONTINUE TO THE REMAINING CHAMBERS.";
                        }
                        else
                        {
                            _centerSigilImg.color = new Color(0.95f, 0.14f, 0.22f, 0.95f);
                            _subtitleText.text = "<color=#f87171>ALL FOUR CREATED (4/4). RETURN TO THE CENTER.</color>";
                        }
                        break;
                    }
                }
            }
            else
            {
                // All 4 created -> guide Vessel back to center!
                Vector2 hub = new Vector2(160f, 90f);
                UpdateBeacon(hub, true, new Color(1f, 0.18f, 0.22f));
                if (Vector2.Distance(_playerPos, hub) <= 14f)
                {
                    _playerPos = hub;
                    SetVirtualCenter(_playerRt, _playerPos, 22f, 24f);
                    UpdateBeacon(Vector2.zero, false, Color.white);
                    _createClimaxWalk = true;
                    _createClimaxWalkT = 0f;
                    _targetGlitchLevel = 0.62f;
                    TriggerGlitch(0.90f, 0.45f, 8f, playAudio: true, heavyAudio: true);
                    _subtitleText.text = "<color=#f87171>THE FOUR ANIMATRONICS EMERGE FROM THEIR DOORS...</color>";
                }
            }
        }

        private void ShowCreateDialogueLine(int idx)
        {
            _centerCardBg.SetActive(true);
            _centerCardText.color = idx == CreateLines.Length - 1 ? new Color(1f, 0.26f, 0.30f) : new Color(0.98f, 0.85f, 0.88f);
            string accumulated = "";
            for (int i = 0; i <= idx; i++)
            {
                accumulated += (i > 0 ? "\n" : "") + $"\"{CreateLines[i]}\"";
            }
            _centerCardText.text = accumulated;
            _redFlashAlpha = 0.32f + idx * 0.14f;
            TriggerGlitch(0.75f + idx * 0.08f, 0.30f, 7f + idx * 2f, playAudio: true, heavyAudio: idx >= 2);
            ProceduralAudioFactory.PlayOneShotSfx(ProceduralAudioFactory.GetRetroVoiceBlipClip(idx + 1), 1.0f, ignoreListenerPause: true);
            _subtitleText.text = "<color=#fca5a5>PRESS [SPACE / E] OR WAIT...</color>";
        }
        #endregion

        #region Input Helpers (Unity New Input System)
        private static Vector2 ReadMoveInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;

            Vector2 v = new Vector2(x, y);
            if (v.sqrMagnitude > 1f) v.Normalize();
            return v;
        }

        private static bool ReadActionPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.spaceKey.wasPressedThisFrame
                || kb.eKey.wasPressedThisFrame
                || kb.enterKey.wasPressedThisFrame;
        }
        #endregion
    }
}
