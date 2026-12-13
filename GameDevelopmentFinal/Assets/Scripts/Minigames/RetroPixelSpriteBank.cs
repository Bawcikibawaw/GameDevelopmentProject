using System.Collections.Generic;
using UnityEngine;

namespace Tylerland.Minigames
{
    /// <summary>
    /// Procedural 8-bit / Atari FNAF-style pixel-art placeholder sprite generator.
    /// Every generated texture uses FilterMode.Point with crisp 16x16 / 20x20 / 24x24 pixel art
    /// so all 5 minigames look unmistakably like vintage arcade minigames immediately, while
    /// allowing seamless 1:1 replacement when real pixel art is assigned in MinigameArtConfig.
    /// </summary>
    public static class RetroPixelSpriteBank
    {
        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        private static Texture2D _vhsNoiseTex;
        private static Color32[] _vhsNoiseBuffer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cache.Clear();
            _vhsNoiseTex = null;
            _vhsNoiseBuffer = null;
        }

        public static Sprite GetOrFallback(Sprite overrideSprite, string placeholderKey)
        {
            if (overrideSprite != null)
            {
                if (overrideSprite.texture != null)
                    overrideSprite.texture.filterMode = FilterMode.Point;
                return overrideSprite;
            }
            return GetPlaceholder(placeholderKey);
        }

        public static Sprite GetPlaceholder(string key)
        {
            if (_cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            Sprite created = BuildSprite(key);
            _cache[key] = created;
            return created;
        }

        /// <summary>
        /// Animated crisp pixel noise texture for VHS static / tracking snow.
        /// </summary>
        public static Texture2D GetAnimatedVhsNoiseTexture(int seed, float glitchStrength)
        {
            const int W = 160;
            const int H = 90;
            if (_vhsNoiseTex == null)
            {
                _vhsNoiseTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                _vhsNoiseTex.filterMode = FilterMode.Point;
                _vhsNoiseTex.wrapMode = TextureWrapMode.Repeat;
                _vhsNoiseBuffer = new Color32[W * H];
            }

            uint state = (uint)(seed * 747796405 + 2891336453);
            int bandRow = (seed * 3) % H;
            int bandThickness = Mathf.Clamp(Mathf.RoundToInt(4 + glitchStrength * 16f), 4, 24);

            for (int y = 0; y < H; y++)
            {
                int dy = Mathf.Abs(y - bandRow);
                if (dy > H / 2) dy = H - dy;
                bool inBand = dy < bandThickness;
                bool isScanline = (y & 1) == 0;

                for (int x = 0; x < W; x++)
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    byte r = (byte)(state & 0xFF);

                    byte alpha;
                    byte lum;
                    if (inBand)
                    {
                        lum = r > 110 ? (byte)240 : (byte)50;
                        alpha = (byte)Mathf.Clamp(Mathf.RoundToInt((28f + glitchStrength * 165f) * (r / 255f)), 0, 235);
                    }
                    else
                    {
                        lum = r;
                        float baseAlpha = isScanline ? 18f : 8f;
                        alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(baseAlpha + glitchStrength * (r > 180 ? 120f : 32f)), 0, 210);
                    }

                    byte red = lum;
                    byte grn = (glitchStrength > 0.45f && (state & 7) == 0) ? (byte)(lum / 3) : lum;
                    byte blu = (glitchStrength > 0.45f && (state & 7) == 0) ? (byte)(lum / 3) : lum;
                    _vhsNoiseBuffer[y * W + x] = new Color32(red, grn, blu, alpha);
                }
            }

            _vhsNoiseTex.SetPixels32(_vhsNoiseBuffer);
            _vhsNoiseTex.Apply(false, false);
            return _vhsNoiseTex;
        }

        private static Sprite BuildSprite(string key)
        {
            switch (key)
            {
                // Night 1 — Sandy (green snake head, orange overalls, orange hard hat, wrench)
                case "sandy_1": return FromAscii(new[]
                {
                    "....OOOOOO......",
                    "...OOOOOOOO.....",
                    "..OOOOOOOOOO....",
                    "...GGGGGGGG.....",
                    "..GGKGGGGKGG....",
                    "..GGGGGGGGGG....",
                    "...GGKKKKGG.....",
                    "....GGGGGG......",
                    "..GGOOOOOOGG..W.",
                    "..GGOOYYOOGG.WW.",
                    "..GGOOOOOOGGWW..",
                    "...OOOOOOOO.W...",
                    "...OOOOOOOO.....",
                    "...OOO..OOO.....",
                    "...OOO..OOO.....",
                    "..KKKK..KKKK...."
                }, PaletteMain);

                case "sandy_2": return FromAscii(new[]
                {
                    "....OOOOOO......",
                    "...OOOOOOOO.....",
                    "..OOOOOOOOOO....",
                    "...GGGGGGGG.....",
                    "..GGKGGGGKGG....",
                    "..GGGGGGGGGG....",
                    "...GGKKKKGG.....",
                    "....GGGGGG......",
                    "..GGOOOOOOGG.WW.",
                    "..GGOOYYOOGGWW..",
                    "..GGOOOOOOGGW...",
                    "...OOOOOOOO.....",
                    "...OOOOOOOO.....",
                    "..OOO....OOO....",
                    "..OOO....OOO....",
                    ".KKKK....KKKK..."
                }, PaletteMain);

                case "chair_broken": return FromAscii(new[]
                {
                    "................",
                    ".....BB.........",
                    ".....BB.........",
                    "....BBB.........",
                    "....BB..........",
                    "...BBBBBBBB.....",
                    "...BBBBBBBBB....",
                    "....BB....BB....",
                    "....BB.....BB...",
                    "...BB.......BB..",
                    "...BB........BB.",
                    "..BB............",
                    "....YY....YY....",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "chair_fixed": return FromAscii(new[]
                {
                    "................",
                    "....BB..........",
                    "....BB..........",
                    "....BB..........",
                    "....BB..........",
                    "....BBBBBBBB....",
                    "....BBBBBBBB....",
                    "....BB....BB....",
                    "....BB....BB....",
                    "....BB....BB....",
                    "....BB....BB....",
                    "....BB....BB....",
                    "................",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "table_broken": return FromAscii(new[]
                {
                    "................",
                    "................",
                    "................",
                    "..BBBBBB........",
                    "..BBBBBBBB......",
                    ".....BBBBBBBB...",
                    ".......BBBBBBB..",
                    "...BB.....BB....",
                    "...BB......BB...",
                    "..BB........BB..",
                    "..BB............",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "table_fixed": return FromAscii(new[]
                {
                    "................",
                    "................",
                    "................",
                    ".BBBBBBBBBBBBBB.",
                    ".BBBBBBBBBBBBBB.",
                    "...BB......BB...",
                    "...BB......BB...",
                    "...BB......BB...",
                    "...BB......BB...",
                    "...BB......BB...",
                    "...BB......BB...",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "door_broken": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BSSSSSSSSSSB..",
                    "..BS........SB..",
                    "..BS...SS...SB..",
                    "..BS..SS....SB..",
                    "..BS.SS..YY.SB..",
                    "..BS..SS....SB..",
                    "..BS...SS...SB..",
                    "..BS........SB..",
                    "..BS........SB..",
                    "..BS........SB..",
                    "..BS........SB..",
                    "..BS........SB..",
                    "..BSSSSSSSSSSB..",
                    "..BB........BB..",
                    "................"
                }, PaletteMain);

                case "door_fixed": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BSSSSSSSSSSB..",
                    "..BSSSSSSSSSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSSSSSSSSSB..",
                    "..BSSSSSSSSYSB..",
                    "..BSSSSSSSSSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSBBBBBBSSB..",
                    "..BSSSSSSSSSSB..",
                    "..BSSSSSSSSSSB..",
                    "..BBBBBBBBBBBB..",
                    "................"
                }, PaletteMain);

                case "staff_idle": return FromAscii(new[]
                {
                    ".....PPPPPP.....",
                    "....PPPPPPPP....",
                    "....PPKPPKPP....",
                    "....PPPPPPPP....",
                    ".....PPKKPP.....",
                    "......PPPP......",
                    "...CCCCCCCCCC...",
                    "..PPCCCCCCCCPP..",
                    "..PPCCCCCCCCPP..",
                    "..PPCCCCCCCCPP..",
                    "....CCCCCCCC....",
                    "....DDDDDDDD....",
                    "....DDD..DDD....",
                    "....DDD..DDD....",
                    "....DDD..DDD....",
                    "...KKKK..KKKK..."
                }, PaletteMain);

                case "staff_horror": return FromAscii(new[]
                {
                    ".....PPPPPP.....",
                    "....PPPPPPPP....",
                    "....PPKPPKPP....",
                    "....PPPPPPPP....",
                    ".....PKKKKP.....",
                    "......PPPP......",
                    "...CCCCCCCCRR...",
                    "..PPCCCCCCRRRR..",
                    "..PPCCCCCCRRR.R.",
                    "..PPCCCCCCRR.RR.",
                    "....CCCCCCRR....",
                    "....DDDDDDDD..R.",
                    "....DDD..DDD.RR.",
                    "....DDD..DDD....",
                    "....DDD..DDD....",
                    "...KKKK..KKKK..."
                }, PaletteMain);

                // Night 2 — Orville (orca head, white doctor coat, cyan stethoscope)
                case "orville_1": return FromAscii(new[]
                {
                    "....KKKKKKKK....",
                    "...KKKKKKKKKK...",
                    "..KKWWKKKKWWKK..",
                    "..KKKWKKKKWKKK..",
                    "..KKKKKKKKKKKK..",
                    "...KWWWWWWWWK...",
                    "....KKKKKKKK....",
                    "..WWWWCCCCWWWW..",
                    "..WWWWWCCWWWWW..",
                    "..WWWWWWRWWWWW..",
                    "..WWWWWRRRWWWW..",
                    "..WWWWWWWRWWWW..",
                    "...WWWWWWWWWW...",
                    "...KKK....KKK...",
                    "...KKK....KKK...",
                    "..KKKK....KKKK.."
                }, PaletteMain);

                case "orville_2": return FromAscii(new[]
                {
                    "....KKKKKKKK....",
                    "...KKKKKKKKKK...",
                    "..KKWWKKKKWWKK..",
                    "..KKKWKKKKWKKK..",
                    "..KKKKKKKKKKKK..",
                    "...KWWWWWWWWK...",
                    "....KKKKKKKK....",
                    "..WWWWCCCCWWWW..",
                    "..WWWWWCCWWWWW..",
                    "..WWWWWWRWWWWW..",
                    "..WWWWWRRRWWWW..",
                    "..WWWWWWWRWWWW..",
                    "...WWWWWWWWWW...",
                    "....KKK..KKK....",
                    "....KKK..KKK....",
                    "...KKKK..KKKK..."
                }, PaletteMain);

                case "child_injured": return FromAscii(new[]
                {
                    "................",
                    ".....PPPPPP.....",
                    "....PPPPPPPP....",
                    "....PPCPPC.P....",
                    "....PPPPPPPP....",
                    ".....PPKKPP.....",
                    "....CCCCCCCC....",
                    "...PPCCCCCCPP...",
                    "...PPCCCCCCPP...",
                    "....CCCCCCCC....",
                    "....DDDDDDDD....",
                    "....DDD..DRR....",
                    "....DDD..DRR....",
                    "...KKKK..KKKK...",
                    "................",
                    "................"
                }, PaletteMain);

                case "child_bandaged": return FromAscii(new[]
                {
                    "................",
                    ".....PPPPPP.....",
                    "....PPPPPPPP....",
                    "....PPKPPKPP....",
                    "....PPPPPPPP....",
                    ".....PPWWPP.....",
                    "....CCCCCCCC....",
                    "...PPCCCCCCPP...",
                    "...PPCCCCCCPP...",
                    "....CCCCCCCC....",
                    "....DDDDDDDD....",
                    "....DDD..DWW....",
                    "....DDD..DWW....",
                    "...KKKK..KKKK...",
                    "................",
                    "................"
                }, PaletteMain);

                case "child_horror": return FromAscii(new[]
                {
                    "................",
                    "....RRRRRRRR....",
                    "...RRRRRRRRRR...",
                    "...RRKRRRRKRR...",
                    "...RRRRRRRRRR...",
                    "....RRRRRRRR....",
                    "....RRCCCCRR....",
                    "...RRRCCCCRRR...",
                    "....CCCCCCCC....",
                    "....RRRRRRRR....",
                    "....DRR..RRD....",
                    "...RRRR..RRRR...",
                    "....RR....RR....",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                // Night 3 — Erle Sheriff Patrol Car (top-down flashing red/blue siren + golden badge)
                case "erle_car_1": return FromAscii(new[]
                {
                    ".....DDDDDD.....",
                    "....DWWWWWWd....",
                    "...DWWCCCCWWD...",
                    "...DWWCCCCWWD...",
                    "..KKDDDDDDDDKK..",
                    "..KKDDWWWWDDKK..",
                    "...DDWWRRBBDD...",
                    "...DDWWRRBBDD...",
                    "...DDWWYYWWDD...",
                    "...DDWWWWWWDD...",
                    "..KKDDDDDDDDKK..",
                    "..KKDDCCCCDDKK..",
                    "...DDDDDDDDDD...",
                    "...DRRDDDDDRR...",
                    "....DDDDDDDD....",
                    "................"
                }, PaletteMain);

                case "erle_car_2": return FromAscii(new[]
                {
                    ".....DDDDDD.....",
                    "....DWWWWWWd....",
                    "...DWWCCCCWWD...",
                    "...DWWCCCCWWD...",
                    "..KKDDDDDDDDKK..",
                    "..KKDDWWWWDDKK..",
                    "...DDWWBBRRDD...",
                    "...DDWWBBRRDD...",
                    "...DDWWYYWWDD...",
                    "...DDWWWWWWDD...",
                    "..KKDDDDDDDDKK..",
                    "..KKDDCCCCDDKK..",
                    "...DDDDDDDDDD...",
                    "...DRRDDDDDRR...",
                    "....DDDDDDDD....",
                    "................"
                }, PaletteMain);

                case "suspect_1": return FromAscii(new[]
                {
                    ".....RRRRRR.....",
                    "....RRRRRRRR....",
                    "....RRKRRKRR....",
                    "....RRRRRRRR....",
                    ".....RRRRRR.....",
                    "...RRRRRRRRRR...",
                    "..RRRRRRRRRRRR..",
                    "..RR.RRRRRR.RR..",
                    ".....RRRRRR.....",
                    "....KKKKKKKK....",
                    "....KKK..KKK....",
                    "...KKK....KKK...",
                    "..KKK......KKK..",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "suspect_2": return FromAscii(new[]
                {
                    ".....RRRRRR.....",
                    "....RRRRRRRR....",
                    "....RRKRRKRR....",
                    "....RRRRRRRR....",
                    ".....RRRRRR.....",
                    "...RRRRRRRRRR...",
                    "..RR.RRRRRR.RR..",
                    ".....RRRRRR.....",
                    ".....RRRRRR.....",
                    "....KKKKKKKK....",
                    ".....KK..KK.....",
                    "....KKK..KKK....",
                    "....KK....KK....",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "victim_truth": return FromAscii(new[]
                {
                    "................",
                    "................",
                    "......RRRR......",
                    "....RRRRRRRR....",
                    "...RRPPPPPPPR...",
                    "..RRRPPKPPKRRR..",
                    "..RRRRPPPPPRRR..",
                    "...RRCCCCCCRRR..",
                    ".RRRRCCCCCCRRRR.",
                    "..RRRDDDDDDRRR..",
                    "...RRDD..DDRR...",
                    "....RRR..RRR....",
                    ".....RR..RR.....",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                // Night 4 — Tyler the Lion (brown mane, red stage suit, gold buttons, mic)
                case "tyler_norm_1": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BBBOOOOOOBBB..",
                    "..BBOOOOOOOOBB..",
                    "..BBOOKOOKOOBB..",
                    "..BBOOOOOOOOBB..",
                    "..BBBOOOOOOBBB..",
                    "...BBBOOOOBBB...",
                    "..RRRRRRRRRRRR..",
                    "..RRRRRYYRRRRR.S",
                    "..RRRRRRRRRRRR.S",
                    "..RRRRRYYRRRRRS.",
                    "...RRRRRRRRRR...",
                    "...KKKKKKKKKK...",
                    "...KKK....KKK...",
                    "...KKK....KKK...",
                    "..KKKK....KKKK.."
                }, PaletteMain);

                case "tyler_norm_2": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BBBOOOOOOBBB..",
                    "..BBOOOOOOOOBB..",
                    "..BBOOKOOKOOBB..",
                    "..BBOOOOOOOOBB..",
                    "..BBBOOOOOOBBB..",
                    "...BBBOOOOBBB...",
                    "..RRRRRRRRRRRR.S",
                    "..RRRRRYYRRRRRS.",
                    "..RRRRRRRRRRRR..",
                    "..RRRRRYYRRRRR..",
                    "...RRRRRRRRRR...",
                    "...KKKKKKKKKK...",
                    "....KKK..KKK....",
                    "....KKK..KKK....",
                    "...KKKK..KKKK..."
                }, PaletteMain);

                case "tyler_blood_1": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BBBRROOROBBB..",
                    "..BBROOOROROBB..",
                    "..BBROKRRKROBB..",
                    "..BBRORRRRORBB..",
                    "..BBBRRRRRRBBB..",
                    "...BBBRRRRBBB...",
                    "..RRRRRRRRRRRR..",
                    "..RRKRRYYRRKRR..",
                    "..RRRRRKKRRRRR..",
                    "..RRKRRYYRRRRR..",
                    "...RRRRRRRRRR...",
                    "...KKKRRRRKKK...",
                    "...KKK....KKK...",
                    "...RRR....RRR...",
                    "..KKKK....KKKK.."
                }, PaletteMain);

                case "tyler_blood_2": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BBBRROOROBBB..",
                    "..BBROOOROROBB..",
                    "..BBROKWWKROBB..",
                    "..BBRORRRRORBB..",
                    "..BBBRRKKRRBBB..",
                    "...BBBRKKRBBB...",
                    "..RRRRRRRRRRRR..",
                    "..RRKRRYYRRKRR..",
                    "..RRRRRKKRRRRR..",
                    "..RRKRRYYRRRRR..",
                    "...RRRRRRRRRR...",
                    "...KKKRRRRKKK...",
                    "....KKK..KKK....",
                    "....RRR..RRR....",
                    "...KKKK..KKKK..."
                }, PaletteMain);

                case "crowd_cheer": return FromAscii(new[]
                {
                    "..Y..........Y..",
                    "...P..PPPP..P...",
                    "....PPKPPKPP....",
                    "....PPPPPPPP....",
                    "...CCCCCCCCCC...",
                    "..PCCCCCCCCCCP..",
                    "....CCCCCCCC....",
                    "....DDDDDDDD....",
                    "................",
                    "..P..........P..",
                    "...P..PPPP..P...",
                    "....PPKPPKPP....",
                    "....OOOOOOOO....",
                    "...OOOOOOOOOO...",
                    "....DDDDDDDD....",
                    "................"
                }, PaletteMain);

                case "crowd_bodies": return FromAscii(new[]
                {
                    "................",
                    "....RRRR........",
                    "..RRPPPPRRRR....",
                    "...RCCCCCRRR....",
                    "....DDDDDDR.....",
                    "................",
                    ".........RRRR...",
                    ".......RRPPPPR..",
                    "......RRRCCCCR..",
                    ".......RRDDDRR..",
                    "..RRRR..........",
                    ".RRPPPRRR.......",
                    "..RROOORRR......",
                    "...RRRR.........",
                    "................",
                    "................"
                }, PaletteMain);

                // Post-Night 5 — Vessel / Percy Silhouette + Animatronic Shells
                case "vessel_1": return FromAscii(new[]
                {
                    "....WWWWWWWW....",
                    "...WWWWWWWWWW...",
                    "...WWKKWWKKWW...",
                    "...WWKRWWRKWW...",
                    "...WWWWWWWWWW...",
                    "....WWKKKKWW....",
                    ".....WWWWWW.....",
                    "...KKKKKKKKKK...",
                    "..KKKRRRRRRKKK..",
                    "..KKKRRRRRRKKK..",
                    "..KKKRRRRRRKKK..",
                    "...KKKKKKKKKK...",
                    "...KKK....KKK...",
                    "...KKK....KKK...",
                    "..KKK......KKK..",
                    "................"
                }, PaletteMain);

                case "vessel_2": return FromAscii(new[]
                {
                    "....WWWWWWWW....",
                    "...WWWWWWWWWW...",
                    "...WWKKWWKKWW...",
                    "...WWKRWWRKWW...",
                    "...WWWWWWWWWW...",
                    "....WWKKKKWW....",
                    ".....WWWWWW.....",
                    "...KKKKKKKKKK...",
                    "..KKKRRRRRRKKK..",
                    "..KKKRRRRRRKKK..",
                    "..KKKRRRRRRKKK..",
                    "...KKKKKKKKKK...",
                    "....KKK..KKK....",
                    "....KKK..KKK....",
                    "...KKK....KKK...",
                    "................"
                }, PaletteMain);

                case "erle_shell": return FromAscii(new[]
                {
                    "...BBBBBBBBBB...",
                    "..BBBBBBBBBBBB..",
                    "....WWWWWWWW....",
                    "...WWKWWWWKWW...",
                    "...WWWYYYYWWW...",
                    "....WWYYYYWW....",
                    "...YYYYYYYYYY...",
                    "..BBBBBBBBBBBB..",
                    "..BBBYBBBBYBBB..",
                    "..BBBBBBBBBBBB..",
                    "...BBBBBBBBBB...",
                    "...DDDDDDDDDD...",
                    "...DDD....DDD...",
                    "...DDD....DDD...",
                    "..YYYY....YYYY..",
                    "................"
                }, PaletteMain);

                case "arrow_beacon": return FromAscii(new[]
                {
                    "......YYYY......",
                    "......YYYY......",
                    "......YYYY......",
                    "......YYYY......",
                    "..YYYYYYYYYYYY..",
                    "...YYYYYYYYYY...",
                    "....YYYYYYYY....",
                    ".....YYYYYY.....",
                    "......YYYY......",
                    ".......YY.......",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);

                case "spark_burst": return FromAscii(new[]
                {
                    ".......WW.......",
                    ".......WW.......",
                    "..W....YY....W..",
                    "...W...YY...W...",
                    "....Y.YYYY.Y....",
                    ".....YYYYYY.....",
                    "WWYYYYWWWWYYYYWW",
                    "WWYYYYWWWWYYYYWW",
                    ".....YYYYYY.....",
                    "....Y.YYYY.Y....",
                    "...W...YY...W...",
                    "..W....YY....W..",
                    ".......WW.......",
                    ".......WW.......",
                    "................",
                    "................"
                }, PaletteMain);

                default: return FromAscii(new[]
                {
                    "................",
                    "..WWWWWWWWWWWW..",
                    "..W..........W..",
                    "..W..YYYYYY..W..",
                    "..W..Y....Y..W..",
                    "..W..Y.RR.Y..W..",
                    "..W..Y....Y..W..",
                    "..W..YYYYYY..W..",
                    "..W..........W..",
                    "..WWWWWWWWWWWW..",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"
                }, PaletteMain);
            }
        }

        private static readonly Dictionary<char, Color32> PaletteMain = new Dictionary<char, Color32>
        {
            { '.', new Color32(0, 0, 0, 0) },
            { 'K', new Color32(18, 16, 22, 255) },
            { 'W', new Color32(236, 238, 244, 255) },
            { 'S', new Color32(148, 156, 170, 255) },
            { 'G', new Color32(82, 196, 78, 255) },
            { 'O', new Color32(234, 128, 36, 255) },
            { 'Y', new Color32(246, 214, 72, 255) },
            { 'R', new Color32(216, 36, 44, 255) },
            { 'B', new Color32(126, 76, 42, 255) },
            { 'C', new Color32(66, 178, 224, 255) },
            { 'D', new Color32(46, 56, 86, 255) },
            { 'd', new Color32(36, 42, 66, 255) },
            { 'P', new Color32(244, 198, 164, 255) }
        };

        private static Sprite FromAscii(string[] rows, Dictionary<char, Color32> palette)
        {
            int h = rows.Length;
            int w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                // Flip Y so row[0] is top of sprite
                string row = rows[h - 1 - y];
                for (int x = 0; x < w; x++)
                {
                    char c = x < row.Length ? row[x] : '.';
                    pixels[y * w + x] = palette.TryGetValue(c, out var col) ? col : new Color32(0, 0, 0, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        }
    }
}
