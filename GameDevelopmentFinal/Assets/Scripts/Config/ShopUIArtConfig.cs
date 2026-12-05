using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tylerland.Config
{
    /// <summary>
    /// Holds the hand-drawn 2D UI & Shop sprites from Assets/Sprites/shops and UI/
    /// for the Night-End Clipboard (Route Choice), Mara's Shop (Normal Market), and Soul Shop.
    /// Placed in Assets/Resources/ShopUIArtConfig.asset so all sprites are automatically bundled
    /// in both Unity Editor Play Mode and Standalone Builds.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopUIArtConfig", menuName = "Tylerland/Shop UI Art Config")]
    public class ShopUIArtConfig : ScriptableObject
    {
        public const string ResourcesPath = "ShopUIArtConfig";
        private const string FolderPath = "Assets/Sprites/shops and UI/";

        [Header("Night End / Between-Nights Clipboard")]
        public Sprite nightEndClipboard;
        public Sprite nightEndPaycheckPaper;
        public Sprite nightEndForecastPaper;
        public Sprite nightEndRoutePaper;

        [Header("Normal Market — Mara's Shop")]
        public Sprite normalShopBackground;
        public Sprite normalShopForeground;
        public Sprite normalShopKeeper;
        public Sprite normalShopSign;
        public Sprite normalShopTipsJar;

        [Header("Soul Shop")]
        public Sprite soulShopBackground;
        public Sprite soulShopForeground;

        [Header("Shared Shop Button Cards (shop.normal and soul.buttons)")]
        public Sprite shopButtonTan;          // _0 (warm tan highlight / action card)
        public Sprite shopButtonLavender;     // _1 (standard lavender item card)
        public Sprite shopButtonSoulDiamond;  // _2 (dark-rimmed lavender diamond card for Soul Shop)

        public bool HasNightEndArt => nightEndClipboard != null && nightEndRoutePaper != null;
        public bool HasNormalShopArt => normalShopBackground != null && normalShopForeground != null;
        public bool HasSoulShopArt => soulShopBackground != null && soulShopForeground != null;

        private static ShopUIArtConfig _cached;

        /// <summary>
        /// Loads ShopUIArtConfig from Resources (works in all builds) and auto-fills any missing
        /// references from Assets/Sprites/shops and UI/ when running in the Unity Editor.
        /// </summary>
        public static ShopUIArtConfig LoadOrResolve()
        {
            if (_cached != null) return _cached;

            _cached = Resources.Load<ShopUIArtConfig>(ResourcesPath);
            if (_cached == null)
            {
                _cached = CreateInstance<ShopUIArtConfig>();
            }

#if UNITY_EDITOR
            _cached.FillMissingFromEditorFolder();
#endif
            return _cached;
        }

#if UNITY_EDITOR
        public void FillMissingFromEditorFolder()
        {
            if (nightEndClipboard == null) nightEndClipboard = LoadFirstSprite(FolderPath + "nightend.clipboard.png");
            if (nightEndPaycheckPaper == null) nightEndPaycheckPaper = LoadFirstSprite(FolderPath + "Nightendpaper1.png");
            if (nightEndForecastPaper == null) nightEndForecastPaper = LoadFirstSprite(FolderPath + "nightendpaper2.png");
            if (nightEndRoutePaper == null) nightEndRoutePaper = LoadFirstSprite(FolderPath + "nightend.papers2.png");

            if (normalShopBackground == null) normalShopBackground = LoadFirstSprite(FolderPath + "shop.normal.background.png");
            if (normalShopForeground == null) normalShopForeground = LoadFirstSprite(FolderPath + "shop.normal.foreground.png");
            if (normalShopKeeper == null) normalShopKeeper = LoadFirstSprite(FolderPath + "shop.normal.shopkeeper.png");
            if (normalShopSign == null) normalShopSign = LoadFirstSprite(FolderPath + "shop.normal.shopsign.png");
            if (normalShopTipsJar == null) normalShopTipsJar = LoadFirstSprite(FolderPath + "shop.normal.jar.png");

            if (soulShopBackground == null) soulShopBackground = LoadFirstSprite(FolderPath + "shop.soul.background.png");
            if (soulShopForeground == null) soulShopForeground = LoadFirstSprite(FolderPath + "shop.soul.foreground.png");

            if (shopButtonTan == null || shopButtonLavender == null || shopButtonSoulDiamond == null)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(FolderPath + "shop.normal and soul.buttons.png");
                if (all != null)
                {
                    foreach (var obj in all)
                    {
                        if (!(obj is Sprite sp)) continue;
                        if (sp.name.EndsWith("_0") && shopButtonTan == null) shopButtonTan = sp;
                        else if (sp.name.EndsWith("_1") && shopButtonLavender == null) shopButtonLavender = sp;
                        else if (sp.name.EndsWith("_2") && shopButtonSoulDiamond == null) shopButtonSoulDiamond = sp;
                    }
                }
            }
        }

        private static Sprite LoadFirstSprite(string assetPath)
        {
            var single = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (single != null) return single;

            var all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (all != null)
            {
                foreach (var obj in all)
                {
                    if (obj is Sprite sp) return sp;
                }
            }
            return null;
        }
#endif
    }
}
