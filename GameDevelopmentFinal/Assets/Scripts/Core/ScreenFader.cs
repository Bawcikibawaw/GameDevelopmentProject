using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Tylerland.Core
{
    /// <summary>
    /// Screen fader for smooth visual state transitions (fade to black / fade from black).
    /// Can automatically generate a fullscreen canvas if one is not wired up in the inspector.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private Image _fadeImage;

        private Coroutine _currentFadeRoutine;

        // 9A (Night Intro Card) & 10A (6:00 AM Celebration Card) overlay state rendered cleanly above the black fade
        private enum OverlayCardMode
        {
            None = 0,
            NightIntro = 1,
            SixAmCelebration = 2
        }

        private OverlayCardMode _overlayMode = OverlayCardMode.None;
        private int _overlayNightNumber = 1;
        private float _overlayElapsed = 0f;
        private float _overlayDuration = 3.0f;

        private GUIStyle _cardTimeStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardSubStyle;
        private GUIStyle _sixAmDigitStyle;
        private GUIStyle _sixAmSuffixStyle;

        public void ShowNightIntroCard(int nightNumber, float duration)
        {
            _overlayMode = OverlayCardMode.NightIntro;
            _overlayNightNumber = Mathf.Max(1, nightNumber);
            _overlayElapsed = 0f;
            _overlayDuration = Mathf.Max(1.0f, duration);
        }

        public void ShowSixAmCelebration(int completedNight, float duration)
        {
            _overlayMode = OverlayCardMode.SixAmCelebration;
            _overlayNightNumber = Mathf.Max(1, completedNight);
            _overlayElapsed = 0f;
            _overlayDuration = Mathf.Max(2.0f, duration);
        }

        public void ClearOverlayCard()
        {
            _overlayMode = OverlayCardMode.None;
            _overlayElapsed = 0f;
        }

        private void Update()
        {
            if (_overlayMode != OverlayCardMode.None)
            {
                _overlayElapsed += Time.unscaledDeltaTime;
            }
        }

        private void EnsureCardStyles()
        {
            if (_cardTimeStyle != null) return;
            _cardTimeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 66,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _cardTimeStyle.normal.textColor = new Color(0.95f, 0.94f, 0.90f, 1f);

            _cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 40,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _cardTitleStyle.normal.textColor = new Color(0.86f, 0.82f, 0.72f, 1f);

            _cardSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _cardSubStyle.normal.textColor = new Color(0.74f, 0.68f, 0.60f, 1f);

            _sixAmDigitStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 92,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _sixAmDigitStyle.normal.textColor = new Color(0.98f, 0.96f, 0.88f, 1f);

            _sixAmSuffixStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 92,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _sixAmSuffixStyle.normal.textColor = new Color(0.98f, 0.96f, 0.88f, 1f);
        }

        private void OnGUI()
        {
            if (_overlayMode == OverlayCardMode.None) return;

            Tylerland.UI.TylerlandUIKit.ApplyGlobalGuiFont();
            EnsureCardStyles();

            float sw = Screen.width;
            float sh = Screen.height;

            // Subtle analog CRT scanlines over the black transition screen
            GUI.color = new Color(1f, 1f, 1f, 0.032f);
            for (float y = 0f; y < sh; y += 6f)
            {
                GUI.DrawTexture(new Rect(0f, y, sw, 2f), Texture2D.whiteTexture);
            }

            if (_overlayMode == OverlayCardMode.NightIntro)
            {
                DrawNightIntroCardGui(sw, sh);
            }
            else if (_overlayMode == OverlayCardMode.SixAmCelebration)
            {
                DrawSixAmCelebrationGui(sw, sh);
            }

            GUI.color = Color.white;
        }

        private void DrawNightIntroCardGui(float sw, float sh)
        {
            float t = _overlayElapsed;
            float dur = Mathf.Max(1.0f, _overlayDuration);
            float alpha = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((dur - t) / 0.45f);
            bool reduceFlash = AudioSettingsManager.ReduceFlashing;

            // Brief CRT static flicker on first 0.28s
            if (!reduceFlash && t < 0.28f)
            {
                float bandAlpha = (1f - t / 0.28f) * 0.22f;
                GUI.color = new Color(0.88f, 0.86f, 0.82f, bandAlpha);
                float bandY = ((t * 420f) % sh);
                GUI.DrawTexture(new Rect(0f, bandY, sw, 28f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, (bandY + sh * 0.47f) % sh, sw, 14f), Texture2D.whiteTexture);
            }

            float jitterX = (!reduceFlash && t < 0.22f) ? Mathf.Sin(t * 140f) * 4f : 0f;
            float cx = sw * 0.5f + jitterX;
            float cy = sh * 0.5f;

            // Thin vintage divider rule
            GUI.color = new Color(0.82f, 0.76f, 0.62f, alpha * 0.42f);
            GUI.DrawTexture(new Rect(cx - 210f, cy - 2f, 420f, 2f), Texture2D.whiteTexture);

            // "12:00 AM"
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(cx - 320f, cy - 92f, 640f, 84f), "12:00 AM", _cardTimeStyle);

            // "NIGHT X"
            string nightTitle = _overlayNightNumber == 6
                ? "NIGHT 6"
                : (_overlayNightNumber >= 7 ? "NIGHT 7" : $"NIGHT {_overlayNightNumber}");
            GUI.Label(new Rect(cx - 320f, cy + 12f, 640f, 58f), nightTitle, _cardTitleStyle);

            // Optional atmospheric subtitle
            string sub = _overlayNightNumber == 6
                ? "THE VESSEL"
                : (_overlayNightNumber >= 7 ? "THE TRUE VESSEL" : "TYLERLAND: ANIMAL KINGDOM");
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.78f);
            GUI.Label(new Rect(cx - 360f, cy + 72f, 720f, 36f), sub, _cardSubStyle);
        }

        private void DrawSixAmCelebrationGui(float sw, float sh)
        {
            float t = _overlayElapsed;
            float dur = Mathf.Max(2.0f, _overlayDuration);
            float masterAlpha = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((dur - t) / 0.48f);

            float cx = sw * 0.5f;
            float cy = sh * 0.47f;

            // Scale cleanly for any viewport width so chunky KNYuanmo digits never wrap or clip
            int clockFontSize = Mathf.Clamp(Mathf.RoundToInt(sw * 0.052f), 54, 92);
            _sixAmDigitStyle.fontSize = clockFontSize;
            _sixAmSuffixStyle.fontSize = clockFontSize;

            // Classic FNAF vertical roll from "5:59" to "6:00" between 1.15s and 1.78s
            float rollT = Mathf.Clamp01((t - 1.15f) / 0.63f);
            rollT = rollT * rollT * (3f - 2f * rollT); // SmoothStep

            Vector2 timeSize5 = _sixAmDigitStyle.CalcSize(new GUIContent("5:59"));
            Vector2 timeSize6 = _sixAmDigitStyle.CalcSize(new GUIContent("6:00"));
            Vector2 amSize = _sixAmSuffixStyle.CalcSize(new GUIContent(" AM"));

            float timeW = Mathf.Max(timeSize5.x, timeSize6.x) + 12f;
            float amW = amSize.x + 12f;
            float rowH = Mathf.Max(timeSize5.y, amSize.y) + 18f;
            float totalW = timeW + amW;
            float leftX = cx - totalW * 0.5f;
            float topY = cy - rowH * 0.5f;

            // Subtle warm golden glow once 6:00 AM locks in
            float glow = Mathf.Clamp01((t - 1.72f) / 0.45f);
            Color numTint = Color.Lerp(new Color(0.95f, 0.94f, 0.88f, masterAlpha), new Color(1f, 0.92f, 0.58f, masterAlpha), glow);
            GUI.color = numTint;

            // Clipped vertical roll window for "5:59" -> "6:00"
            GUI.BeginGroup(new Rect(leftX, topY, timeW, rowH));
            float offset5 = -rollT * rowH;
            float offset6 = (1f - rollT) * rowH;
            GUI.Label(new Rect(0f, offset5, timeW, rowH), "5:59", _sixAmDigitStyle);
            GUI.Label(new Rect(0f, offset6, timeW, rowH), "6:00", _sixAmDigitStyle);
            GUI.EndGroup();

            // Rock-steady " AM" directly beside the rolling clock on one unclipped line
            GUI.Label(new Rect(leftX + timeW, topY, amW, rowH), " AM", _sixAmSuffixStyle);

            // Fade in "NIGHT X COMPLETE" once 6:00 AM settles
            if (glow > 0.01f)
            {
                GUI.color = new Color(0.95f, 0.88f, 0.62f, masterAlpha * glow * 0.65f);
                GUI.DrawTexture(new Rect(cx - 210f, topY + rowH + 12f, 420f, 2f), Texture2D.whiteTexture);

                GUI.color = new Color(0.96f, 0.93f, 0.82f, masterAlpha * glow);
                GUI.Label(new Rect(cx - 360f, topY + rowH + 24f, 720f, 52f), $"NIGHT {_overlayNightNumber} COMPLETE", _cardTitleStyle);
            }
        }

        private void Awake()
        {
            EnsureCanvasSetup();
        }

        private void EnsureCanvasSetup()
        {
            if (_canvasGroup != null) return;

            // Check if we have one attached or in children
            _canvasGroup = GetComponentInChildren<CanvasGroup>();
            if (_canvasGroup != null) return;

            // Auto-generate UI overlay canvas
            var canvasObj = new GameObject("ScreenFaderCanvas");
            canvasObj.transform.SetParent(transform, false);

            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999; // Always on top

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            canvasObj.AddComponent<GraphicRaycaster>();

            _canvasGroup = canvasObj.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            var imageObj = new GameObject("FadeImage");
            imageObj.transform.SetParent(canvasObj.transform, false);

            _fadeImage = imageObj.AddComponent<Image>();
            _fadeImage.color = Color.black;
            _fadeImage.raycastTarget = false;

            var rect = _fadeImage.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        /// <summary>
        /// Fades the screen to black (opaque).
        /// </summary>
        public Coroutine FadeToBlack(float duration, Action onComplete = null)
        {
            EnsureCanvasSetup();
            if (_currentFadeRoutine != null) StopCoroutine(_currentFadeRoutine);
            _currentFadeRoutine = StartCoroutine(FadeRoutine(1f, duration, onComplete));
            return _currentFadeRoutine;
        }

        /// <summary>
        /// Fades the screen from black to clear (transparent).
        /// </summary>
        public Coroutine FadeFromBlack(float duration, Action onComplete = null)
        {
            EnsureCanvasSetup();
            if (_currentFadeRoutine != null) StopCoroutine(_currentFadeRoutine);
            _currentFadeRoutine = StartCoroutine(FadeRoutine(0f, duration, onComplete));
            return _currentFadeRoutine;
        }

        public IEnumerator FadeRoutine(float targetAlpha, float duration, Action onComplete)
        {
            EnsureCanvasSetup();
            bool shouldBlock = targetAlpha > 0.01f;
            _canvasGroup.blocksRaycasts = shouldBlock;
            _canvasGroup.interactable = shouldBlock;
            if (_fadeImage != null) _fadeImage.raycastTarget = shouldBlock;

            float startAlpha = _canvasGroup.alpha;
            float elapsed = 0f;

            if (duration <= 0.001f)
            {
                _canvasGroup.alpha = targetAlpha;
                _canvasGroup.blocksRaycasts = shouldBlock;
                _canvasGroup.interactable = shouldBlock;
                if (_fadeImage != null) _fadeImage.raycastTarget = shouldBlock;
                _currentFadeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
                yield return null;
            }

            _canvasGroup.alpha = targetAlpha;
            _canvasGroup.blocksRaycasts = shouldBlock;
            _canvasGroup.interactable = shouldBlock;
            if (_fadeImage != null) _fadeImage.raycastTarget = shouldBlock;
            _currentFadeRoutine = null;
            onComplete?.Invoke();
        }

        public void SetAlphaImmediate(float alpha)
        {
            EnsureCanvasSetup();
            if (_currentFadeRoutine != null)
            {
                StopCoroutine(_currentFadeRoutine);
                _currentFadeRoutine = null;
            }
            if (alpha <= 0.01f)
            {
                ClearOverlayCard();
            }
            bool shouldBlock = alpha > 0.01f;
            _canvasGroup.alpha = alpha;
            _canvasGroup.blocksRaycasts = shouldBlock;
            _canvasGroup.interactable = shouldBlock;
            if (_fadeImage != null) _fadeImage.raycastTarget = shouldBlock;
        }
    }
}
