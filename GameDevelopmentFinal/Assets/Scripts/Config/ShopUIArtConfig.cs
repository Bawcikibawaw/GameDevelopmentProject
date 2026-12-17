using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tylerland.Config
{
    /// <summary>
    /// Holds the hand-drawn 2D UI, Shop v2, Soul Shop v2, and Dark Room sprites
    /// for the Night-End Clipboard, Mara's Shop (shop.ver2), Soul Shop (soulshop.ver2), and Dark Rooms (darkroom).
    /// Placed in Assets/Resources/ShopUIArtConfig.asset so all sprites are automatically bundled
    /// in both Unity Editor Play Mode and Standalone Builds.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopUIArtConfig", menuName = "Tylerland/Shop UI Art Config")]
    public class ShopUIArtConfig : ScriptableObject
    {
        public const string ResourcesPath = "ShopUIArtConfig";
        private const string FolderPath = "Assets/Sprites/shops and UI/";
        private const string ShopV2Folder = "Assets/Sprites/shop.ver2/";
        private const string SoulShopV2Folder = "Assets/Sprites/soulshop.ver2/";
        private const string DarkRoomFolder = "Assets/Sprites/darkroom/";
        private const string MainMenuUIFolder = "Assets/Sprites/main menu and UI/";
        private const string WinDeathFolder = "Assets/Sprites/Win and Death screens/";
        private const string DuvarlarFolder = "Assets/Sprites/Duvarlar/";
        private const string CorridorFolder = "Assets/Sprites/office.corridor.dark/";
        private const string DoorwayFolder = "Assets/Sprites/doorway/";
        private const string DeskSheetPath = "Assets/Sprites/office.table.1.png";

        [Header("Night End / Between-Nights Clipboard")]
        public Sprite nightEndClipboard;
        public Sprite nightEndPaycheckPaper;
        public Sprite nightEndForecastPaper;
        public Sprite nightEndRoutePaper;
        public Sprite nightEndButtonGreen;    // buttons2_0 (dark olive-green plaque button)
        public Sprite nightEndButtonBrown;    // buttons2_1 (dark warm-brown plaque button)

        [Header("Normal Market — Mara's Shop (shop.ver2)")]
        public Sprite normalShopBackground;
        public Sprite normalShopForeground;
        public Sprite normalShopKeeper;
        public Sprite normalShopSign;
        public Sprite normalShopTipsJar;
        public Sprite normalShopDecor;
        public Sprite normalShopDownButton;
        public Sprite[] normalShopCharacterIcons = new Sprite[4]; // [0]=Sandy, [1]=Orville, [2]=Erle, [3]=Tyler

        [Header("Soul Shop (soulshop.ver2)")]
        public Sprite soulShopBackground;
        public Sprite soulShopForeground;
        public Sprite soulShopKeeper;
        public Sprite soulShopButton;
        public Sprite soulShopDownButton;
        public Sprite soulShopSoulIconsSheet;
        public Sprite[] soulShopCharacterIcons = new Sprite[4]; // [0]=Sandy, [1]=Orville, [2]=Erle, [3]=Tyler

        [Header("Shared Shop Button Cards (shop.buttons.ver2)")]
        public Sprite shopButtonTan;          // shop.buttons.ver2_0 (gold/tan lion hover card)
        public Sprite shopButtonLavender;     // shop.buttons.ver2_1 (lavender Mara-mask default card)
        public Sprite shopButtonSoulDiamond;  // soulshop.button (monochrome stitched-skull card)

        [Header("Dark Room 2D Sprites (Assets/Sprites/darkroom/)")]
        public Sprite darkRoomSideWall;   // darkroom.wall1.png (solid side walls)
        public Sprite darkRoomFrontWall;  // darkroom.wall2.png (front wall with doorway cutout)
        public Sprite darkRoomFloor;      // darkroom.floor.png
        public Sprite darkRoomCeiling;    // darkroom.celling.png

        [Header("Main Menu, Settings, Pause & Office HUD (Assets/Sprites/main menu and UI/)")]
        public Sprite mainMenuLogo;           // mainmenu.logo.png (Tylerland Animal Kingdom oval crest)
        public Sprite mainMenuPanel;          // mainmenu.panel.png (bone-bordered black lion panel with top header bar)
        public Sprite pauseMenuPanel;         // pausemenu.panel.png (bone-bordered black lion panel without header bar)
        public Sprite mainMenuButton;         // mainmenu.button.png (bone double-bordered black button)
        public Sprite mainMenuExitButton;     // mainmenu.button.exit.png (red/orange double-bordered black button)
        public Sprite mainMenuSliderHandle;   // mainmenu.slider.png (ornate vertical bone pill-diamond slider knob)
        public Sprite mainMenuToggleDot;      // mainmenu.littlebutton_0 (bone inner dot checkmark)
        public Sprite mainMenuToggleRing;     // mainmenu.littlebutton_1 (bone 4-point ring toggle frame)
        public Sprite mainMenuIconsSheet;     // mainmenu.icons_0 (texture holds Gear, Pause, Play, Close icons)
        public Sprite officePanelBack;        // office.panel.back.png (dark monitor screen backing)
        public Sprite officePanelFront;       // office.panel.front.png (grungy sliding bezel with left rails)
        public Sprite[] officeWeaponIcons = new Sprite[4]; // office.panel.icons_0..3: Electric Gun, Shotgun, Harpoon, Spiked Mace

        [Header("Main Menu 45-Deg Rotating Office Diorama Sprites")]
        public Sprite[] dioramaWalls = new Sprite[4];            // [0]=Left, [1]=Center, [2]=Right, [3]=Rear
        public Sprite dioramaFloor;                              // spr_floor.png
        public Sprite dioramaCorridorDark;                       // office.corridor.dark.png
        public Sprite dioramaDesk;                               // office.table.1_4
        public Sprite dioramaDeskLamp;                           // office.table.1_0
        public Sprite dioramaDeskClock;                          // office.table.1_1
        public Sprite dioramaDeskMonitor;                        // office.table.1_2
        public Sprite dioramaDeskPlushie;                        // office.table.1_3
        public Sprite[] dioramaDoorwayNormal = new Sprite[4];    // [0]=Erle, [1]=Tyler, [2]=Orville, [3]=Sandy
        public Sprite[] dioramaDoorwayNightmare = new Sprite[4]; // [0]=Erle, [1]=Tyler, [2]=Orville, [3]=Sandy

        [Header("Win & Death Screens (Assets/Sprites/Win and Death screens/)")]
        public Sprite deathScreenBackground;  // deathscreen.background.png (1920x1080 black with crisp red frame)
        public Sprite deathScreenForeground;  // deathscreen.foreground.png (512x704 red-eyed skull)
        public Sprite winScreenBackground;    // winscreen.background.png (1920x1080 blurred Tyler stage)
        public Sprite winScreenCheck;         // winscreen.check.png (1536x640 "You're fired :)" $200.00 paycheck)
        public Sprite winScreenBanner;        // winscreen.win.png (960x448 handwritten "Good job!!!")

        [Header("Archive Newspaper (Assets/Sprites/Newspaper.png)")]
        public Sprite newspaperBackground;    // Newspaper.png (1920x1080 crumpled vintage newsprint)

        public bool HasNightEndArt => nightEndClipboard != null && nightEndRoutePaper != null;
        public bool HasNormalShopArt => normalShopBackground != null && normalShopForeground != null;
        public bool HasSoulShopArt => soulShopBackground != null && soulShopForeground != null;
        public bool HasMainMenuArt => mainMenuPanel != null && mainMenuButton != null;
        public bool HasOfficeHudPanelArt => officePanelFront != null && officePanelBack != null;
        public bool HasDeathScreenArt => deathScreenBackground != null && deathScreenForeground != null;
        public bool HasWinScreenArt => winScreenBackground != null && winScreenCheck != null && winScreenBanner != null;
        public bool HasNewspaperArt => newspaperBackground != null;

        private static ShopUIArtConfig _cached;

        /// <summary>
        /// Loads ShopUIArtConfig from Resources (works in all builds) and auto-fills any missing
        /// references from the sprite folders when running in the Unity Editor.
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

        public Sprite GetNormalCharacterIcon(int tabIndex)
        {
            if (normalShopCharacterIcons != null && tabIndex >= 0 && tabIndex < normalShopCharacterIcons.Length)
                return normalShopCharacterIcons[tabIndex];
            return null;
        }

        public Sprite GetSoulCharacterIcon(int tabIndex)
        {
            if (soulShopCharacterIcons != null && tabIndex >= 0 && tabIndex < soulShopCharacterIcons.Length)
                return soulShopCharacterIcons[tabIndex];
            return null;
        }

#if UNITY_EDITOR
        public void FillMissingFromEditorFolder()
        {
            if (nightEndClipboard == null) nightEndClipboard = LoadFirstSprite(FolderPath + "nightend.clipboard.png");
            if (nightEndPaycheckPaper == null) nightEndPaycheckPaper = LoadFirstSprite(FolderPath + "Nightendpaper1.png");
            if (nightEndForecastPaper == null) nightEndForecastPaper = LoadFirstSprite(FolderPath + "nightendpaper2.png");
            if (nightEndRoutePaper == null) nightEndRoutePaper = LoadFirstSprite(FolderPath + "nightend.papers2.png");

            // Mara's Shop v2 (shop.ver2)
            if (normalShopBackground == null) normalShopBackground = LoadFirstSprite(ShopV2Folder + "shop.background.ver2.png");
            if (normalShopForeground == null) normalShopForeground = LoadFirstSprite(ShopV2Folder + "shop.foreground.ver2.png");
            if (normalShopKeeper == null) normalShopKeeper = LoadFirstSprite(ShopV2Folder + "shop.shopkeeper.ver2.png");
            if (normalShopSign == null) normalShopSign = LoadFirstSprite(ShopV2Folder + "shop.shopsign.ver2.png");
            if (normalShopTipsJar == null) normalShopTipsJar = LoadFirstSprite(ShopV2Folder + "shop.jar.ver2.png");
            if (normalShopDecor == null) normalShopDecor = LoadFirstSprite(ShopV2Folder + "shop.decor.png");
            if (normalShopDownButton == null) normalShopDownButton = LoadFirstSprite(ShopV2Folder + "shop.downbutton.png");

            // Soul Shop v2 (soulshop.ver2)
            if (soulShopBackground == null) soulShopBackground = LoadFirstSprite(SoulShopV2Folder + "soulshop.background.png");
            if (soulShopForeground == null) soulShopForeground = LoadFirstSprite(SoulShopV2Folder + "soulshop.foreground.png");
            if (soulShopKeeper == null) soulShopKeeper = LoadFirstSprite(SoulShopV2Folder + "soulshop.shopkeeper.fixed.png");
            if (soulShopButton == null) soulShopButton = LoadFirstSprite(SoulShopV2Folder + "soulshop.button.png");
            if (soulShopDownButton == null) soulShopDownButton = LoadFirstSprite(SoulShopV2Folder + "soulshop.downbutton.png");
            if (soulShopSoulIconsSheet == null) soulShopSoulIconsSheet = LoadFirstSprite(SoulShopV2Folder + "soulshop.soulicons.png");

            // Shop buttons v2: _0 = Gold/Tan Lion (hover), _1 = Lavender Mara-Mask (default)
            if (shopButtonTan == null || shopButtonLavender == null)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(ShopV2Folder + "shop.buttons.ver2.png");
                if (all != null)
                {
                    foreach (var obj in all)
                    {
                        if (!(obj is Sprite sp)) continue;
                        if (sp.name.EndsWith("_0") && shopButtonTan == null) shopButtonTan = sp;
                        else if (sp.name.EndsWith("_1") && shopButtonLavender == null) shopButtonLavender = sp;
                    }
                }
            }
            if (shopButtonSoulDiamond == null) shopButtonSoulDiamond = soulShopButton;

            // Character icons sheet order in PNG matches mockup tab order: [0]=Sandy, [1]=Erle, [2]=Orville, [3]=Tyler
            FillCharacterIcons(ShopV2Folder + "shop.charactericons.png", ref normalShopCharacterIcons);
            FillCharacterIcons(SoulShopV2Folder + "soulshop.animatronicsicons.png", ref soulShopCharacterIcons);

            // Dark Room 2D sprites
            if (darkRoomSideWall == null) darkRoomSideWall = LoadFirstSprite(DarkRoomFolder + "darkroom.wall1.png");
            if (darkRoomFrontWall == null) darkRoomFrontWall = LoadFirstSprite(DarkRoomFolder + "darkroom.wall2.png");
            if (darkRoomFloor == null) darkRoomFloor = LoadFirstSprite(DarkRoomFolder + "darkroom.floor.png");
            if (darkRoomCeiling == null) darkRoomCeiling = LoadFirstSprite(DarkRoomFolder + "darkroom.celling.png");

            // Main Menu, Settings, Pause & Office HUD sprites
            if (mainMenuLogo == null) mainMenuLogo = LoadFirstSprite(MainMenuUIFolder + "mainmenu.logo.png");
            if (mainMenuPanel == null) mainMenuPanel = LoadFirstSprite(MainMenuUIFolder + "mainmenu.panel.png");
            if (pauseMenuPanel == null) pauseMenuPanel = LoadFirstSprite(MainMenuUIFolder + "pausemenu.panel.png");
            if (mainMenuButton == null) mainMenuButton = LoadFirstSprite(MainMenuUIFolder + "mainmenu.button.png");
            if (mainMenuExitButton == null) mainMenuExitButton = LoadFirstSprite(MainMenuUIFolder + "mainmenu.button.exit.png");
            if (mainMenuSliderHandle == null) mainMenuSliderHandle = LoadFirstSprite(MainMenuUIFolder + "mainmenu.slider.png");
            if (mainMenuIconsSheet == null) mainMenuIconsSheet = LoadFirstSprite(MainMenuUIFolder + "mainmenu.icons.png");
            if (officePanelBack == null) officePanelBack = LoadFirstSprite(MainMenuUIFolder + "office.panel.back.png");
            if (officePanelFront == null) officePanelFront = LoadFirstSprite(MainMenuUIFolder + "office.panel.front.png");

            if (mainMenuToggleDot == null || mainMenuToggleRing == null)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(MainMenuUIFolder + "mainmenu.littlebutton.png");
                if (all != null)
                {
                    foreach (var obj in all)
                    {
                        if (!(obj is Sprite sp)) continue;
                        if (sp.name.EndsWith("_0") && mainMenuToggleDot == null) mainMenuToggleDot = sp;
                        else if (sp.name.EndsWith("_1") && mainMenuToggleRing == null) mainMenuToggleRing = sp;
                    }
                }
            }

            FillCharacterIcons(MainMenuUIFolder + "office.panel.icons.png", ref officeWeaponIcons);

            // Main Menu 45-degree rotating office diorama sprites
            if (dioramaWalls == null || dioramaWalls.Length != 4) dioramaWalls = new Sprite[4];
            string[] wallFiles = { "spr_wall_left.png", "spr_wall_center.png", "spr_wall_right.png", "spr_wall_rear.png" };
            for (int i = 0; i < 4; i++)
            {
                if (dioramaWalls[i] == null) dioramaWalls[i] = LoadFirstSprite(DuvarlarFolder + wallFiles[i]);
            }
            if (dioramaFloor == null) dioramaFloor = LoadFirstSprite(DuvarlarFolder + "spr_floor.png");
            if (dioramaCorridorDark == null) dioramaCorridorDark = LoadFirstSprite(CorridorFolder + "office.corridor.dark.png");

            if (dioramaDesk == null || dioramaDeskLamp == null || dioramaDeskClock == null || dioramaDeskMonitor == null || dioramaDeskPlushie == null)
            {
                var deskAll = AssetDatabase.LoadAllAssetsAtPath(DeskSheetPath);
                if (deskAll != null)
                {
                    foreach (var obj in deskAll)
                    {
                        if (!(obj is Sprite sp)) continue;
                        if (sp.name == "office.table.1_0" && dioramaDeskLamp == null) dioramaDeskLamp = sp;
                        else if (sp.name == "office.table.1_1" && dioramaDeskClock == null) dioramaDeskClock = sp;
                        else if (sp.name == "office.table.1_2" && dioramaDeskMonitor == null) dioramaDeskMonitor = sp;
                        else if (sp.name == "office.table.1_3" && dioramaDeskPlushie == null) dioramaDeskPlushie = sp;
                        else if (sp.name == "office.table.1_4" && dioramaDesk == null) dioramaDesk = sp;
                    }
                }
            }

            if (dioramaDoorwayNormal == null || dioramaDoorwayNormal.Length != 4) dioramaDoorwayNormal = new Sprite[4];
            if (dioramaDoorwayNightmare == null || dioramaDoorwayNightmare.Length != 4) dioramaDoorwayNightmare = new Sprite[4];
            string[] animOrder = { "erle", "tyler", "orville", "sandy" };
            for (int i = 0; i < 4; i++)
            {
                if (dioramaDoorwayNormal[i] == null) dioramaDoorwayNormal[i] = LoadFirstSprite($"{DoorwayFolder}doorway.{animOrder[i]}.normal.png");
                if (dioramaDoorwayNightmare[i] == null) dioramaDoorwayNightmare[i] = LoadFirstSprite($"{DoorwayFolder}doorway.{animOrder[i]}.nightmare.png");
            }

            // Win & Death Screens
            if (deathScreenBackground == null) deathScreenBackground = LoadFirstSprite(WinDeathFolder + "deathscreen.background.png");
            if (deathScreenForeground == null) deathScreenForeground = LoadFirstSprite(WinDeathFolder + "deathscreen.foreground.png");
            if (winScreenBackground == null)   winScreenBackground   = LoadFirstSprite(WinDeathFolder + "winscreen.background.png");
            if (winScreenCheck == null)        winScreenCheck        = LoadFirstSprite(WinDeathFolder + "winscreen.check.png");
            if (winScreenBanner == null)       winScreenBanner       = LoadFirstSprite(WinDeathFolder + "winscreen.win.png");

            // Archive Newspaper & Night Summary Buttons (buttons2.png)
            if (newspaperBackground == null)   newspaperBackground   = LoadFirstSprite("Assets/Sprites/Newspaper.png");
            if (nightEndButtonGreen == null || nightEndButtonBrown == null)
            {
                var btnAll = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/buttons2.png");
                if (btnAll != null)
                {
                    foreach (var obj in btnAll)
                    {
                        if (!(obj is Sprite sp)) continue;
                        if (sp.name.EndsWith("_0") && nightEndButtonGreen == null) nightEndButtonGreen = sp;
                        else if (sp.name.EndsWith("_1") && nightEndButtonBrown == null) nightEndButtonBrown = sp;
                    }
                }
            }
        }

        private static void FillCharacterIcons(string assetPath, ref Sprite[] target)
        {
            if (target == null || target.Length != 4) target = new Sprite[4];
            if (target[0] != null && target[1] != null && target[2] != null && target[3] != null) return;

            var all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (all == null) return;
            foreach (var obj in all)
            {
                if (!(obj is Sprite sp)) continue;
                if (sp.name.EndsWith("_0") && target[0] == null) target[0] = sp;      // Sandy
                else if (sp.name.EndsWith("_1") && target[1] == null) target[1] = sp; // Erle
                else if (sp.name.EndsWith("_2") && target[2] == null) target[2] = sp; // Orville
                else if (sp.name.EndsWith("_3") && target[3] == null) target[3] = sp; // Tyler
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
