using System;
using UnityEngine;
using UnityEngine.UI;
using Tylerland.Core;

namespace Tylerland.UI
{
    /// <summary>
    /// Reusable UGUI Settings panel used in BOTH the dedicated MainMenu scene and the in-game Pause Menu.
    /// Provides Master, Voice/Phone, SFX, Music/Ambience, and Brightness sliders + accessibility/display toggles.
    /// </summary>
    public class SettingsPanelUI
    {
        public GameObject Root { get; private set; }

        private Slider _masterSlider;
        private Slider _voiceSlider;
        private Slider _sfxSlider;
        private Slider _musicSlider;
        private Slider _brightnessSlider;

        private Text _masterValLabel;
        private Text _voiceValLabel;
        private Text _sfxValLabel;
        private Text _musicValLabel;
        private Text _brightnessValLabel;

        private Toggle _subtitlesToggle;
        private Toggle _fullscreenToggle;
        private Toggle _fpsToggle;
        private Toggle _reduceFlashToggle;
        private Toggle _shakeToggle;

        public SettingsPanelUI(Transform parent, Action onClose)
        {
            AudioSettingsManager.EnsureLoaded();

            var panel = TylerlandUIKit.CreateGothicPanel(parent, "SettingsPanel", withHeaderBar: true);
            panel.anchorMin = new Vector2(0.125f, 0.045f);
            panel.anchorMax = new Vector2(0.875f, 0.955f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            Root = panel.gameObject;

            // Top Header Band — sits dead-center inside mainmenu.panel.png's carved top banner (y = 89.2%..97.8%)
            var headerBand = new GameObject("SettingsHeaderBand", typeof(RectTransform));
            headerBand.transform.SetParent(panel, false);
            var hrt = headerBand.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.03f, 0.892f);
            hrt.anchorMax = new Vector2(0.97f, 0.978f);
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            var hhlg = headerBand.AddComponent<HorizontalLayoutGroup>();
            hhlg.spacing = 14f;
            hhlg.childAlignment = TextAnchor.MiddleCenter;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = false;

            TylerlandUIKit.CreateMenuIcon(headerBand.transform, MenuIconKind.Gear, 34f, TylerlandUIKit.BoneText);
            var title = TylerlandUIKit.CreateText(headerBand.transform, "SETTINGS — AUDIO, VOICE & DISPLAY", 32, TylerlandUIKit.BoneText, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Body Content Area strictly below mainmenu.panel.png's top ivory divider bar
            var body = new GameObject("SettingsBody", typeof(RectTransform));
            body.transform.SetParent(panel, false);
            var brt = body.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.028f, 0.032f);
            brt.anchorMax = new Vector2(0.972f, 0.876f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;

            var vlg = body.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 10, 12);
            vlg.spacing = 10f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Audio Section Header
            var audioHdr = TylerlandUIKit.CreateText(body.transform, "AUDIO & VOICE CHANNELS", 17, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            audioHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            _masterSlider = TylerlandUIKit.CreateGothicSlider(body.transform, "Master Volume", 0f, 1f, AudioSettingsManager.MasterVolume, true, v => AudioSettingsManager.SetMasterVolume(v), out _masterValLabel);
            _voiceSlider = TylerlandUIKit.CreateGothicSlider(body.transform, "Voice / Phone Volume", 0f, 1f, AudioSettingsManager.VoiceVolume, true, v => AudioSettingsManager.SetVoiceVolume(v), out _voiceValLabel);
            _sfxSlider = TylerlandUIKit.CreateGothicSlider(body.transform, "SFX Volume", 0f, 1f, AudioSettingsManager.SfxVolume, true, v => AudioSettingsManager.SetSfxVolume(v), out _sfxValLabel);
            _musicSlider = TylerlandUIKit.CreateGothicSlider(body.transform, "Music / Ambience", 0f, 1f, AudioSettingsManager.MusicVolume, true, v => AudioSettingsManager.SetMusicVolume(v), out _musicValLabel);

            // Quick Audio Test Row (bone double-bordered black buttons)
            var testRow = new GameObject("AudioTestRow", typeof(RectTransform));
            testRow.transform.SetParent(body.transform, false);
            var testHlg = testRow.AddComponent<HorizontalLayoutGroup>();
            testHlg.spacing = 18f;
            testHlg.childForceExpandWidth = true;
            testRow.AddComponent<LayoutElement>().preferredHeight = 58f;

            TylerlandUIKit.CreateGothicButton(testRow.transform, "TEST VOICE CHANNEL", isExitStyle: false, () => AudioSettingsManager.PlayTestTone(true), 56f, 17);
            TylerlandUIKit.CreateGothicButton(testRow.transform, "TEST SFX CHANNEL", isExitStyle: false, () => AudioSettingsManager.PlayTestTone(false), 56f, 17);

            // Display & Accessibility Header
            var dispHdr = TylerlandUIKit.CreateText(body.transform, "DISPLAY & ACCESSIBILITY", 17, TylerlandUIKit.BoneTextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            dispHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            _brightnessSlider = TylerlandUIKit.CreateGothicSlider(body.transform, "Brightness", 0.7f, 1.3f, AudioSettingsManager.Brightness, true, v => AudioSettingsManager.SetBrightness(v), out _brightnessValLabel);

            // 2-Column Toggles Grid (bone star-ring + center dot)
            var toggleGrid = new GameObject("ToggleGrid", typeof(RectTransform));
            toggleGrid.transform.SetParent(body.transform, false);
            var glg = toggleGrid.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(590f, 46f);
            glg.spacing = new Vector2(26f, 8f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            toggleGrid.AddComponent<LayoutElement>().preferredHeight = 160f;

            _subtitlesToggle = TylerlandUIKit.CreateGothicToggle(toggleGrid.transform, "Show Phone & Voice Subtitles", AudioSettingsManager.SubtitlesEnabled, v => AudioSettingsManager.SetSubtitlesEnabled(v));
            _fullscreenToggle = TylerlandUIKit.CreateGothicToggle(toggleGrid.transform, "Fullscreen Display", AudioSettingsManager.Fullscreen, v => AudioSettingsManager.SetFullscreen(v));
            _fpsToggle = TylerlandUIKit.CreateGothicToggle(toggleGrid.transform, "Show FPS Performance Counter", AudioSettingsManager.ShowFpsCounter, v => AudioSettingsManager.SetShowFpsCounter(v));
            _reduceFlashToggle = TylerlandUIKit.CreateGothicToggle(toggleGrid.transform, "Reduce Hallway Fluorescent Flicker", AudioSettingsManager.ReduceFlashing, v => AudioSettingsManager.SetReduceFlashing(v));
            _shakeToggle = TylerlandUIKit.CreateGothicToggle(toggleGrid.transform, "Camera Screen Shake", AudioSettingsManager.ScreenShakeEnabled, v => AudioSettingsManager.SetScreenShakeEnabled(v));

            // Spacer
            var spacer = new GameObject("Spacer", typeof(RectTransform));
            spacer.transform.SetParent(body.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Footer Buttons (bone double-bordered black buttons matching reference)
            var footer = new GameObject("SettingsFooter", typeof(RectTransform));
            footer.transform.SetParent(body.transform, false);
            var footerHlg = footer.AddComponent<HorizontalLayoutGroup>();
            footerHlg.spacing = 22f;
            footerHlg.childForceExpandWidth = true;
            footer.AddComponent<LayoutElement>().preferredHeight = 64f;

            TylerlandUIKit.CreateGothicButton(footer.transform, "↺  RESET DEFAULTS", isExitStyle: false, () =>
            {
                AudioSettingsManager.ResetToDefaults();
                RefreshControlsFromManager();
            }, 62f, 19);

            TylerlandUIKit.CreateGothicButton(footer.transform, "✓  SAVE & BACK [ESC]", isExitStyle: false, () =>
            {
                AudioSettingsManager.FlushPendingSave();
                SetVisible(false);
                onClose?.Invoke();
            }, 62f, 20);

            Root.SetActive(false);
        }

        public void RefreshControlsFromManager()
        {
            AudioSettingsManager.EnsureLoaded();
            SyncSlider(_masterSlider, _masterValLabel, AudioSettingsManager.MasterVolume);
            SyncSlider(_voiceSlider, _voiceValLabel, AudioSettingsManager.VoiceVolume);
            SyncSlider(_sfxSlider, _sfxValLabel, AudioSettingsManager.SfxVolume);
            SyncSlider(_musicSlider, _musicValLabel, AudioSettingsManager.MusicVolume);
            SyncSlider(_brightnessSlider, _brightnessValLabel, AudioSettingsManager.Brightness);

            if (_subtitlesToggle != null) _subtitlesToggle.SetIsOnWithoutNotify(AudioSettingsManager.SubtitlesEnabled);
            if (_fullscreenToggle != null) _fullscreenToggle.SetIsOnWithoutNotify(AudioSettingsManager.Fullscreen);
            if (_fpsToggle != null) _fpsToggle.SetIsOnWithoutNotify(AudioSettingsManager.ShowFpsCounter);
            if (_reduceFlashToggle != null) _reduceFlashToggle.SetIsOnWithoutNotify(AudioSettingsManager.ReduceFlashing);
            if (_shakeToggle != null) _shakeToggle.SetIsOnWithoutNotify(AudioSettingsManager.ScreenShakeEnabled);
        }

        private static void SyncSlider(Slider slider, Text valueLabel, float value)
        {
            if (slider != null) slider.SetValueWithoutNotify(value);
            if (valueLabel != null) valueLabel.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        public void SetVisible(bool visible)
        {
            if (visible) RefreshControlsFromManager();
            else AudioSettingsManager.FlushPendingSave();
            if (Root != null) Root.SetActive(visible);
        }

        public bool IsVisible => Root != null && Root.activeSelf;
    }
}
