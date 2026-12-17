using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Tylerland.Config;

namespace Tylerland.UI
{
    public enum MenuIconKind
    {
        None = 0,
        Gear = 1,
        Pause = 2,
        Play = 3,
        Close = 4
    }
    /// <summary>
    /// Shared atmospheric horror UGUI factory for MainMenu, PauseMenu, SettingsPanel, and BetweenNightsUI.
    /// Ensures crisp responsive Canvas layouts (1920x1080 reference), proper InputSystemUIInputModule EventSystem,
    /// and consistent dark security-terminal styling with zero missing asset dependencies.
    /// </summary>
    public static class TylerlandUIKit
    {
        public static readonly Color BgBackdrop = new Color(0.03f, 0.035f, 0.055f, 0.94f);
        public static readonly Color PanelDark = new Color(0.07f, 0.08f, 0.12f, 0.97f);
        public static readonly Color CardBg = new Color(0.10f, 0.12f, 0.18f, 0.96f);
        public static readonly Color AccentCrimson = new Color(0.76f, 0.16f, 0.18f, 1f);
        public static readonly Color AccentCrimsonHover = new Color(0.92f, 0.24f, 0.26f, 1f);
        public static readonly Color AccentEmerald = new Color(0.14f, 0.56f, 0.34f, 1f);
        public static readonly Color AccentGold = new Color(0.86f, 0.66f, 0.18f, 1f);
        public static readonly Color AccentPurple = new Color(0.48f, 0.24f, 0.72f, 1f);
        public static readonly Color AccentBlue = new Color(0.18f, 0.42f, 0.68f, 1f);
        public static readonly Color BtnNeutral = new Color(0.16f, 0.18f, 0.25f, 1f);
        public static readonly Color TextPrimary = new Color(0.94f, 0.95f, 0.98f, 1f);
        public static readonly Color TextMuted = new Color(0.64f, 0.68f, 0.78f, 1f);
        public static readonly Color BorderSubtle = new Color(0.26f, 0.30f, 0.40f, 0.85f);

        private static Font _cachedFont;
        private static Sprite _whiteSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCachedResources()
        {
            _cachedFont = null;
            _whiteSprite = null;
        }

        private const string PrimaryFontResourcePath = "Fonts/KNYuanmo-Regular";

        public static Font DefaultFont
        {
            get
            {
                if (_cachedFont == null)
                {
                    _cachedFont = Resources.Load<Font>(PrimaryFontResourcePath);
                    if (_cachedFont == null)
                    {
                        _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    }
                    if (_cachedFont == null)
                    {
                        _cachedFont = Font.CreateDynamicFontFromOSFont("Segoe UI", 16);
                    }
                }
                return _cachedFont;
            }
        }

        /// <summary>
        /// Ensures IMGUI (OnGUI) uses the project's global KNYuanmo-Regular font across all labels, buttons, boxes, and styles.
        /// </summary>
        public static void ApplyGlobalGuiFont()
        {
            Font font = DefaultFont;
            if (font != null && GUI.skin != null && GUI.skin.font != font)
            {
                GUI.skin.font = font;
            }
        }

        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    Color32[] cols = { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
                    tex.SetPixels32(cols);
                    tex.Apply(false, true);
                    _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                }
                return _whiteSprite;
            }
        }

        public static void EnsureEventSystem()
        {
            var all = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EventSystem primary = null;

            for (int i = 0; i < all.Length; i++)
            {
                var candidate = all[i];
                if (candidate == null || !candidate.gameObject.scene.IsValid()) continue;
                if (primary == null)
                {
                    primary = candidate;
                }
                else
                {
                    // Remove duplicate EventSystems so pointer focus never splits
                    Object.Destroy(candidate.gameObject);
                }
            }

            if (primary == null)
            {
                var go = new GameObject("EventSystem");
                primary = go.AddComponent<EventSystem>();
                go.AddComponent<InputSystemUIInputModule>();
            }
            else
            {
                if (!primary.gameObject.activeSelf) primary.gameObject.SetActive(true);
                if (!primary.enabled) primary.enabled = true;

                var inputMod = primary.GetComponent<InputSystemUIInputModule>();
                if (inputMod == null && primary.GetComponent<BaseInputModule>() == null)
                {
                    inputMod = primary.gameObject.AddComponent<InputSystemUIInputModule>();
                }
                if (inputMod != null && !inputMod.enabled)
                {
                    inputMod.enabled = true;
                }
            }

            EventSystem.current = primary;
        }

        public static Canvas CreateOverlayCanvas(string name, int sortingOrder, Transform parent = null)
        {
            EnsureEventSystem();

            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreatePanel(Transform parent, string name, Color color, bool stretchFull = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = color;

            var rt = go.GetComponent<RectTransform>();
            if (stretchFull)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            return rt;
        }

        public static Outline AddBorder(GameObject go, Color color, float thickness = 2f)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
            return outline;
        }

        public static Text CreateText(
            Transform parent,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = DefaultFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.fontStyle = style;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        public static Button CreateButton(
            Transform parent,
            string label,
            Color baseColor,
            UnityAction onClick,
            float height = 56f,
            int fontSize = 22)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = Color.white;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = baseColor;
            colors.highlightedColor = Color.Lerp(baseColor, Color.white, 0.22f);
            colors.pressedColor = Color.Lerp(baseColor, Color.black, 0.22f);
            colors.selectedColor = Color.Lerp(baseColor, Color.white, 0.14f);
            colors.disabledColor = new Color(0.18f, 0.18f, 0.22f, 0.7f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            AddBorder(go, new Color(1f, 1f, 1f, 0.16f), 1.5f);

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var txt = CreateText(go.transform, label, fontSize, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            var trt = txt.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(12f, 4f);
            trt.offsetMax = new Vector2(-12f, -4f);

            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static Slider CreateLabeledSlider(
            Transform parent,
            string labelText,
            float min,
            float max,
            float initialValue,
            bool showPercent,
            UnityAction<float> onValueChanged,
            out Text valueLabel)
        {
            var row = new GameObject("SliderRow_" + labelText, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var rowLe = row.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 46f;
            rowLe.minHeight = 46f;

            // Label
            var lbl = CreateText(row.transform, labelText, 20, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.preferredWidth = 270f;
            lblLe.minWidth = 270f;
            lblLe.preferredHeight = 40f;

            // Slider Root
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            var sliderLe = sliderGo.AddComponent<LayoutElement>();
            sliderLe.flexibleWidth = 1f;
            sliderLe.minWidth = 260f;
            sliderLe.preferredHeight = 32f;

            // Background bar
            var bgRt = CreatePanel(sliderGo.transform, "Background", new Color(0.14f, 0.16f, 0.22f, 1f), false);
            bgRt.anchorMin = new Vector2(0f, 0.30f);
            bgRt.anchorMax = new Vector2(1f, 0.70f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            // Fill Area
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.30f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.70f);
            fillAreaRt.offsetMin = Vector2.zero;
            fillAreaRt.offsetMax = Vector2.zero;

            var fillRt = CreatePanel(fillArea.transform, "Fill", AccentCrimson, false);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // Handle Slide Area
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            var handleRt = CreatePanel(handleArea.transform, "Handle", TextPrimary, false);
            handleRt.sizeDelta = new Vector2(22f, 30f);

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleRt.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(initialValue, min, max);

            // Value readout
            var valTxt = CreateText(
                row.transform,
                showPercent ? $"{Mathf.RoundToInt(slider.value * 100f)}%" : $"{slider.value:F2}",
                19,
                AccentGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            var valLe = valTxt.gameObject.AddComponent<LayoutElement>();
            valLe.preferredWidth = 76f;
            valLe.minWidth = 76f;
            valLe.preferredHeight = 40f;
            valueLabel = valTxt;

            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = showPercent ? $"{Mathf.RoundToInt(v * 100f)}%" : $"{v:F2}";
                onValueChanged?.Invoke(v);
            });

            return slider;
        }

        public static Toggle CreateLabeledToggle(
            Transform parent,
            string labelText,
            bool initialValue,
            UnityAction<bool> onValueChanged)
        {
            var row = new GameObject("ToggleRow_" + labelText, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var rowLe = row.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 42f;
            rowLe.minHeight = 42f;

            var toggleGo = new GameObject("Toggle", typeof(RectTransform), typeof(Toggle));
            toggleGo.transform.SetParent(row.transform, false);
            var toggleLe = toggleGo.AddComponent<LayoutElement>();
            toggleLe.preferredWidth = 34f;
            toggleLe.minWidth = 34f;
            toggleLe.preferredHeight = 34f;

            var bgRt = CreatePanel(toggleGo.transform, "Background", new Color(0.14f, 0.16f, 0.22f, 1f), true);
            AddBorder(bgRt.gameObject, BorderSubtle, 1.5f);

            var checkRt = CreatePanel(bgRt, "Checkmark", AccentEmerald, false);
            checkRt.anchorMin = new Vector2(0.18f, 0.18f);
            checkRt.anchorMax = new Vector2(0.82f, 0.82f);
            checkRt.offsetMin = Vector2.zero;
            checkRt.offsetMax = Vector2.zero;

            var toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = bgRt.GetComponent<Image>();
            toggle.graphic = checkRt.GetComponent<Image>();
            toggle.isOn = initialValue;
            toggle.onValueChanged.AddListener(v => onValueChanged?.Invoke(v));

            var lbl = CreateText(row.transform, labelText, 20, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Normal);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.preferredHeight = 36f;

            return toggle;
        }

        #region Custom Hand-Drawn Bone-Gothic UI Helpers (Assets/Sprites/main menu and UI/)
        public static readonly Color BoneText = new Color(0.86f, 0.82f, 0.75f, 1f);
        public static readonly Color BoneTextMuted = new Color(0.62f, 0.60f, 0.57f, 1f);
        public static readonly Color BoneFill = new Color(0.84f, 0.80f, 0.72f, 1f);
        public static readonly Color DarkTrack = new Color(0.18f, 0.18f, 0.20f, 1f);

        // Exact pixel-measured UV crop rects (Unity bottom-left origin) removing transparent PNG margins
        public static readonly Rect MainMenuPanelCropUv = new Rect(68f / 1408f, 70f / 1080f, 1266f / 1408f, 906f / 1080f);
        public static readonly Rect PauseMenuPanelCropUv = new Rect(82f / 896f, 77f / 832f, 734f / 896f, 683f / 832f);
        public static readonly Rect MenuButtonCropUv = new Rect(66f / 704f, 55f / 192f, 572f / 704f, 73f / 192f);
        public static readonly Rect ExitButtonCropUv = new Rect(64f / 704f, 64f / 192f, 572f / 704f, 73f / 192f);
        public static readonly Rect SliderKnobCropUv = new Rect(22f / 64f, 32f / 128f, 26f / 64f, 68f / 128f);

        public static Rect GetMenuIconCropUv(MenuIconKind kind)
        {
            // mainmenu.icons.png (576x192): Gear, Pause (both bars combined), Play, Close X
            switch (kind)
            {
                case MenuIconKind.Gear:  return new Rect(74f / 576f, 71f / 192f, 45f / 576f, 45f / 192f);
                case MenuIconKind.Pause: return new Rect(204f / 576f, 71f / 192f, 41f / 576f, 45f / 192f);
                case MenuIconKind.Play:  return new Rect(332f / 576f, 71f / 192f, 40f / 576f, 45f / 192f);
                case MenuIconKind.Close: return new Rect(458f / 576f, 71f / 192f, 45f / 576f, 45f / 192f);
                default:                 return new Rect(0f, 0f, 1f, 1f);
            }
        }

        public static RectTransform CreateGothicPanel(Transform parent, string name, bool withHeaderBar)
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            Sprite spr = withHeaderBar ? art?.mainMenuPanel : art?.pauseMenuPanel;
            if (spr == null || spr.texture == null)
            {
                var fb = CreatePanel(parent, name, PanelDark, false);
                AddBorder(fb.gameObject, BoneFill, 2f);
                return fb;
            }

            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = spr.texture;
            raw.uvRect = withHeaderBar ? MainMenuPanelCropUv : PauseMenuPanelCropUv;
            raw.color = Color.white;
            raw.raycastTarget = true;
            return go.GetComponent<RectTransform>();
        }

        public static RawImage CreateMenuIcon(Transform parent, MenuIconKind kind, float size, Color? tint = null)
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            if (kind == MenuIconKind.None || art == null || art.mainMenuIconsSheet == null || art.mainMenuIconsSheet.texture == null)
                return null;

            var go = new GameObject("Icon_" + kind, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = art.mainMenuIconsSheet.texture;
            raw.uvRect = GetMenuIconCropUv(kind);
            raw.color = tint ?? Color.white;
            raw.raycastTarget = false;

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.minWidth = size;
            le.preferredHeight = size;
            le.minHeight = size;
            return raw;
        }

        public static Button CreateGothicButton(
            Transform parent,
            string label,
            bool isExitStyle,
            UnityAction onClick,
            float height = 56f,
            int fontSize = 20,
            MenuIconKind icon = MenuIconKind.None)
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            Sprite spr = isExitStyle
                ? (art?.mainMenuExitButton != null ? art.mainMenuExitButton : art?.mainMenuButton)
                : art?.mainMenuButton;

            if (spr == null || spr.texture == null)
            {
                return CreateButton(parent, label, isExitStyle ? AccentCrimson : BtnNeutral, onClick, height, fontSize);
            }

            var go = new GameObject("GothicBtn_" + label, typeof(RectTransform), typeof(RawImage), typeof(Button));
            go.transform.SetParent(parent, false);

            var raw = go.GetComponent<RawImage>();
            raw.texture = spr.texture;
            raw.uvRect = isExitStyle && art.mainMenuExitButton != null ? ExitButtonCropUv : MenuButtonCropUv;
            raw.color = Color.white;
            raw.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = raw;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.highlightedColor = new Color(1.22f, 1.20f, 1.15f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.75f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            // Centered content row so optional icon sits cleanly beside the label
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(go.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(18f, 4f);
            crt.offsetMax = new Vector2(-18f, -4f);

            var hlg = content.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            if (icon != MenuIconKind.None)
            {
                float iconSize = Mathf.Clamp(height * 0.44f, 18f, 28f);
                CreateMenuIcon(content.transform, icon, iconSize, isExitStyle ? new Color(0.96f, 0.56f, 0.46f, 1f) : BoneText);
            }

            Color textCol = isExitStyle ? new Color(0.96f, 0.62f, 0.54f, 1f) : BoneText;
            var txt = CreateText(content.transform, label, fontSize, textCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;

            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static Slider CreateGothicSlider(
            Transform parent,
            string labelText,
            float min,
            float max,
            float initialValue,
            bool showPercent,
            UnityAction<float> onValueChanged,
            out Text valueLabel)
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            var row = new GameObject("GothicSliderRow_" + labelText, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var rowLe = row.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 52f;
            rowLe.minHeight = 52f;

            // Label (left, matching reference)
            var lbl = CreateText(row.transform, labelText, 21, BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.preferredWidth = 275f;
            lblLe.minWidth = 275f;
            lblLe.preferredHeight = 44f;

            // Slider Root
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            var sliderLe = sliderGo.AddComponent<LayoutElement>();
            sliderLe.flexibleWidth = 1f;
            sliderLe.minWidth = 260f;
            sliderLe.preferredHeight = 48f;

            // Thin charcoal track bar
            var bgRt = CreatePanel(sliderGo.transform, "Background", DarkTrack, false);
            bgRt.anchorMin = new Vector2(0f, 0.39f);
            bgRt.anchorMax = new Vector2(1f, 0.61f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            // Warm bone-ivory fill bar
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.39f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.61f);
            fillAreaRt.offsetMin = Vector2.zero;
            fillAreaRt.offsetMax = Vector2.zero;

            var fillRt = CreatePanel(fillArea.transform, "Fill", BoneFill, false);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // Handle Slide Area
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(12f, 0f);
            handleAreaRt.offsetMax = new Vector2(-12f, 0f);

            RectTransform handleRt;
            Graphic handleGraphic;
            if (art != null && art.mainMenuSliderHandle != null && art.mainMenuSliderHandle.texture != null)
            {
                var hGo = new GameObject("Handle", typeof(RectTransform), typeof(RawImage));
                hGo.transform.SetParent(handleArea.transform, false);
                var raw = hGo.GetComponent<RawImage>();
                raw.texture = art.mainMenuSliderHandle.texture;
                raw.uvRect = SliderKnobCropUv;
                raw.color = Color.white;
                handleRt = hGo.GetComponent<RectTransform>();
                handleRt.sizeDelta = new Vector2(22f, 54f);
                handleGraphic = raw;
            }
            else
            {
                handleRt = CreatePanel(handleArea.transform, "Handle", BoneFill, false);
                handleRt.sizeDelta = new Vector2(20f, 40f);
                handleGraphic = handleRt.GetComponent<Image>();
            }

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleGraphic;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = Mathf.Clamp(initialValue, min, max);

            // Percentage readout (right, muted bone)
            var valTxt = CreateText(
                row.transform,
                showPercent ? $"{Mathf.RoundToInt(slider.value * 100f)}%" : $"{slider.value:F2}",
                20,
                BoneTextMuted,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            var valLe = valTxt.gameObject.AddComponent<LayoutElement>();
            valLe.preferredWidth = 76f;
            valLe.minWidth = 76f;
            valLe.preferredHeight = 44f;
            valueLabel = valTxt;

            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = showPercent ? $"{Mathf.RoundToInt(v * 100f)}%" : $"{v:F2}";
                onValueChanged?.Invoke(v);
            });

            return slider;
        }

        public static Toggle CreateGothicToggle(
            Transform parent,
            string labelText,
            bool initialValue,
            UnityAction<bool> onValueChanged)
        {
            var art = ShopUIArtConfig.LoadOrResolve();
            if (art == null || art.mainMenuToggleRing == null || art.mainMenuToggleDot == null)
            {
                return CreateLabeledToggle(parent, labelText, initialValue, onValueChanged);
            }

            var row = new GameObject("GothicToggleRow_" + labelText, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var rowLe = row.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 44f;
            rowLe.minHeight = 44f;

            var toggleGo = new GameObject("Toggle", typeof(RectTransform), typeof(Toggle));
            toggleGo.transform.SetParent(row.transform, false);
            var toggleLe = toggleGo.AddComponent<LayoutElement>();
            toggleLe.preferredWidth = 38f;
            toggleLe.minWidth = 38f;
            toggleLe.preferredHeight = 38f;

            // Outer 4-point bone ring (mainmenu.littlebutton_1)
            var ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
            ringGo.transform.SetParent(toggleGo.transform, false);
            var ringRt = ringGo.GetComponent<RectTransform>();
            ringRt.anchorMin = Vector2.zero;
            ringRt.anchorMax = Vector2.one;
            ringRt.offsetMin = Vector2.zero;
            ringRt.offsetMax = Vector2.zero;
            var ringImg = ringGo.GetComponent<Image>();
            ringImg.sprite = art.mainMenuToggleRing;
            ringImg.preserveAspect = true;
            ringImg.color = Color.white;

            // Inner bone dot checkmark (mainmenu.littlebutton_0)
            var dotGo = new GameObject("DotCheckmark", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(ringGo.transform, false);
            var dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0.24f, 0.24f);
            dotRt.anchorMax = new Vector2(0.76f, 0.76f);
            dotRt.offsetMin = Vector2.zero;
            dotRt.offsetMax = Vector2.zero;
            var dotImg = dotGo.GetComponent<Image>();
            dotImg.sprite = art.mainMenuToggleDot;
            dotImg.preserveAspect = true;
            dotImg.color = Color.white;

            var toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = ringImg;
            toggle.graphic = dotImg;
            toggle.isOn = initialValue;
            toggle.onValueChanged.AddListener(v => onValueChanged?.Invoke(v));

            var lbl = CreateText(row.transform, labelText, 20, BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.preferredHeight = 38f;

            return toggle;
        }
        #endregion
    }
}
