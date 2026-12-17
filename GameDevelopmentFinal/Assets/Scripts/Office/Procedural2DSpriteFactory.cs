using System.Collections.Generic;
using UnityEngine;

namespace Tylerland.Office
{
    /// <summary>
    /// Generates 100% 2D runtime placeholder Sprites (for Walls with transparent doorway cutouts,
    /// Doors, Corridors, Security Desk, Floor, Ceiling, Camera Room Stages, and Doorway Animatronics)
    /// whenever an artist PNG sprite has not yet been assigned in the Inspector.
    /// Uses batch Color32[] + SetPixels32 + non-readable GPU upload for fast generation and minimal RAM.
    /// </summary>
    public static class Procedural2DSpriteFactory
    {
        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cache.Clear();
        }

        private static Sprite BakeSprite(string cacheKey, string spriteName, int w, int h, Color32[] pixels, float ppu, FilterMode filterMode = FilterMode.Bilinear)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            sprite.name = spriteName;
            _cache[cacheKey] = sprite;
            return sprite;
        }

        public static Sprite GetOrCreateWallSprite(int directionIndex, Color tint)
        {
            string key = $"wall_{directionIndex}_{ColorUtility.ToHtmlStringRGBA(tint)}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 500;
            const int h = 175;
            const int doorHalfW = 50;
            const int doorHeight = 140;
            const int centerX = w / 2;

            var pixels = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 wallBase = tint;
            Color32 wainscot = Color.Lerp(tint, new Color(0.12f, 0.10f, 0.14f, 1f), 0.45f);
            Color32 stripeCol = new Color(0.75f, 0.18f, 0.18f, 1f);
            Color32 frameCol = new Color(0.18f, 0.20f, 0.24f, 1f);
            Color32 outlineCol = new Color(0.05f, 0.05f, 0.07f, 1f);
            Color32 wallPanelLine = Color.Lerp(tint, new Color(0.05f, 0.05f, 0.07f, 1f), 0.35f);
            Color32 wainscotPanelLine = Color.Lerp(wainscot, outlineCol, 0.35f);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                bool isStripe = y >= 48 && y < 54;
                bool isHorizOutline = y == 47 || y == 54 || y < 4 || y > h - 4;
                bool isWainscot = y < 48;

                for (int x = 0; x < w; x++)
                {
                    int dx = x >= centerX ? x - centerX : centerX - x;

                    if (dx < doorHalfW && y < doorHeight)
                    {
                        pixels[row + x] = clear;
                        continue;
                    }

                    if (dx < doorHalfW + 8 && y < doorHeight + 8)
                    {
                        pixels[row + x] = (dx == doorHalfW || y == doorHeight) ? outlineCol : frameCol;
                        continue;
                    }

                    if (isStripe) pixels[row + x] = stripeCol;
                    else if (isHorizOutline) pixels[row + x] = outlineCol;
                    else if (x % 50 == 0) pixels[row + x] = isWainscot ? wainscotPanelLine : wallPanelLine;
                    else pixels[row + x] = isWainscot ? wainscot : wallBase;
                }
            }

            return BakeSprite(key, $"2D_Wall_Placeholder_{directionIndex}", w, h, pixels, 50f);
        }

        /// <summary>
        /// Clean procedural placeholder front wall (with transparent doorway cutout) strictly for the Dark Room.
        /// </summary>
        public static Sprite GetOrCreateDarkRoomFrontWallPlaceholder(int directionIndex)
        {
            string key = $"darkroom_front_ph_{directionIndex}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 500;
            const int h = 175;
            const int doorHalfW = 54;
            const int doorHeight = 142;
            const int centerX = w / 2;

            var pixels = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 baseCol = new Color32(142, 146, 156, 255);
            Color32 gridCol = new Color32(114, 118, 128, 255);
            Color32 lowerCol = new Color32(118, 122, 132, 255);
            Color32 frameCol = new Color32(78, 82, 92, 255);
            Color32 borderCol = new Color32(52, 55, 62, 255);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                bool isLower = y < 44;
                bool isGridY = (y % 25 == 0) || y == 44;

                for (int x = 0; x < w; x++)
                {
                    int dx = x >= centerX ? x - centerX : centerX - x;
                    if (dx < doorHalfW && y < doorHeight)
                    {
                        pixels[row + x] = clear;
                        continue;
                    }
                    if (dx < doorHalfW + 8 && y < doorHeight + 8)
                    {
                        pixels[row + x] = (dx == doorHalfW || y == doorHeight || dx == doorHalfW + 7 || y == doorHeight + 7) ? borderCol : frameCol;
                        continue;
                    }

                    bool isGridX = (x % 25 == 0);
                    if (y < 3 || y >= h - 3) pixels[row + x] = borderCol;
                    else if (isGridX || isGridY) pixels[row + x] = gridCol;
                    else pixels[row + x] = isLower ? lowerCol : baseCol;
                }
            }

            return BakeSprite(key, $"DarkRoom_FrontWall_Placeholder_{directionIndex}", w, h, pixels, 50f);
        }

        /// <summary>
        /// Clean procedural placeholder side wall strictly for the Dark Room depth perspective.
        /// </summary>
        public static Sprite GetOrCreateDarkRoomSideWallPlaceholder(int directionIndex)
        {
            string key = $"darkroom_side_ph_{directionIndex}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256;
            const int h = 175;
            var pixels = new Color32[w * h];

            Color32 baseCol = new Color32(134, 138, 148, 255);
            Color32 lowerCol = new Color32(110, 114, 124, 255);
            Color32 gridCol = new Color32(104, 108, 118, 255);
            Color32 trimCol = new Color32(62, 66, 74, 255);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                bool isLower = y < 44;
                bool isGridY = (y % 25 == 0) || y == 44;

                for (int x = 0; x < w; x++)
                {
                    bool isGridX = (x % 32 == 0);
                    if (y < 4 || y >= h - 4 || x < 3 || x >= w - 3) pixels[row + x] = trimCol;
                    else if (isGridX || isGridY) pixels[row + x] = gridCol;
                    else pixels[row + x] = isLower ? lowerCol : baseCol;
                }
            }

            return BakeSprite(key, $"DarkRoom_SideWall_Placeholder_{directionIndex}", w, h, pixels, 50f);
        }

        /// <summary>
        /// Clean procedural placeholder floor or ceiling tile grid strictly for the Dark Room.
        /// </summary>
        public static Sprite GetOrCreateDarkRoomFloorOrCeilingPlaceholder(bool isCeiling)
        {
            string key = isCeiling ? "darkroom_ceil_ph" : "darkroom_floor_ph";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 128;
            var pixels = new Color32[size * size];
            Color32 c1 = isCeiling ? new Color32(108, 112, 120, 255) : new Color32(126, 130, 138, 255);
            Color32 c2 = isCeiling ? new Color32(96, 100, 108, 255) : new Color32(106, 110, 118, 255);
            Color32 line = new Color32(74, 78, 86, 255);

            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    if (x % 32 == 0 || y % 32 == 0) pixels[row + x] = line;
                    else pixels[row + x] = (((x / 32) + (y / 32)) % 2 == 0) ? c1 : c2;
                }
            }

            return BakeSprite(key, isCeiling ? "DarkRoom_Ceiling_Placeholder" : "DarkRoom_Floor_Placeholder", size, size, pixels, 32f);
        }

        /// <summary>
        /// Clean procedural placeholder backdrop for the lightened Dark Room doorway (replaces lit corridor art with placeholder).
        /// </summary>
        public static Sprite GetOrCreateDarkRoomLitCorridorPlaceholder(int directionIndex)
        {
            string key = $"darkroom_lit_corr_ph_{directionIndex}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 160;
            const int h = 220;
            var pixels = new Color32[w * h];
            Color32 wall = new Color32(138, 142, 152, 255);
            Color32 floor = new Color32(118, 122, 130, 255);
            Color32 ceil = new Color32(104, 108, 116, 255);
            Color32 back = new Color32(82, 86, 94, 255);
            Color32 line = new Color32(68, 72, 80, 255);

            float cx = w * 0.5f;
            float cy = h * 0.48f;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float ny = Mathf.Abs((y - cy) / (h * 0.5f));
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x - cx) / (w * 0.5f));
                    float d = Mathf.Max(nx, ny);
                    if (d < 0.34f)
                    {
                        pixels[row + x] = (x % 16 == 0 || y % 16 == 0) ? line : back;
                    }
                    else if (Mathf.Abs(nx - ny) < 0.025f || x % 20 == 0 || y % 20 == 0)
                    {
                        pixels[row + x] = line;
                    }
                    else if (ny > nx)
                    {
                        pixels[row + x] = y < cy ? floor : ceil;
                    }
                    else
                    {
                        pixels[row + x] = wall;
                    }
                }
            }

            return BakeSprite(key, $"DarkRoom_LitCorridor_Placeholder_{directionIndex}", w, h, pixels, 50f);
        }

        public static Sprite GetOrCreateCorridorSprite(int directionIndex, Color accentColor)
        {
            string key = $"corridor_{directionIndex}_{ColorUtility.ToHtmlStringRGBA(accentColor)}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 160;
            const int h = 220;
            var pixels = new Color32[w * h];

            float vanishX = w * 0.5f;
            float vanishY = h * 0.48f;
            float invHalfW = 1f / (w * 0.5f);
            float invHalfH = 1f / (h * 0.5f);

            Color deepEnd = new Color(0.05f, 0.05f, 0.08f, 1f);
            Color shadeDark = new Color(0.06f, 0.06f, 0.09f, 1f);
            Color borderLine = new Color(0.04f, 0.04f, 0.06f, 1f);
            Color ceilCol = new Color(0.32f, 0.34f, 0.40f, 1f);
            Color tileLight = new Color(0.28f, 0.28f, 0.34f, 1f);
            Color tileDark = new Color(0.18f, 0.18f, 0.22f, 1f);
            Color sideWallCol = Color.Lerp(new Color(0.25f, 0.26f, 0.32f, 1f), accentColor, 0.18f);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float ny = (y - vanishY) * invHalfH;
                float absNy = ny < 0f ? -ny : ny;
                bool belowVanish = y < vanishY;
                int tileY = y / 12;

                for (int x = 0; x < w; x++)
                {
                    float nx = (x - vanishX) * invHalfW;
                    float absNx = nx < 0f ? -nx : nx;
                    float distFromCenter = absNx > absNy ? absNx : absNy;

                    if (distFromCenter < 0.32f)
                    {
                        pixels[row + x] = deepEnd;
                        continue;
                    }

                    Color baseCol = ceilCol;
                    if (belowVanish && absNy > absNx)
                    {
                        bool checker = ((x / 16) + tileY) % 2 == 0;
                        baseCol = checker ? tileLight : tileDark;
                    }
                    else if (absNx >= absNy)
                    {
                        baseCol = sideWallCol;
                    }

                    float shade = Mathf.Clamp01((distFromCenter - 0.30f) / 0.70f);
                    Color finalCol = Color.Lerp(shadeDark, baseCol, shade);

                    if (Mathf.Abs(absNx - absNy) < 0.03f || Mathf.Abs(distFromCenter - 0.32f) < 0.02f)
                    {
                        finalCol = borderLine;
                    }

                    pixels[row + x] = finalCol;
                }
            }

            return BakeSprite(key, $"2D_Corridor_Placeholder_{directionIndex}", w, h, pixels, 50f);
        }

        public static Sprite GetOrCreateDoorShutterSprite(int doorIndex)
        {
            string key = $"door_shutter_{doorIndex}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 120;
            const int h = 168;
            var pixels = new Color32[w * h];

            Color32 steelLight = new Color(0.42f, 0.45f, 0.50f, 1f);
            Color32 steelDark = new Color(0.24f, 0.26f, 0.30f, 1f);
            Color32 hazardYellow = new Color(0.90f, 0.72f, 0.12f, 1f);
            Color32 hazardBlack = new Color(0.10f, 0.10f, 0.12f, 1f);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                int slat = y % 16;
                Color32 slatCol = slat < 2 ? hazardBlack : (slat < 9 ? steelLight : steelDark);

                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        pixels[row + x] = hazardBlack;
                    }
                    else if (y < 22)
                    {
                        bool stripe = ((x + y) / 10) % 2 == 0;
                        pixels[row + x] = stripe ? hazardYellow : hazardBlack;
                    }
                    else
                    {
                        pixels[row + x] = slatCol;
                    }
                }
            }

            return BakeSprite(key, $"2D_DoorShutter_Placeholder_{doorIndex}", w, h, pixels, 50f);
        }

        public static Sprite GetOrCreateDeskSprite()
        {
            const string key = "office_desk_2d";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 180;
            const int h = 90;
            var pixels = new Color32[w * h];

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 woodTop = new Color(0.36f, 0.24f, 0.16f, 1f);
            Color32 woodFront = new Color(0.24f, 0.16f, 0.10f, 1f);
            Color32 monitorBezel = new Color(0.18f, 0.20f, 0.24f, 1f);
            Color32 monitorScreen = new Color(0.08f, 0.28f, 0.22f, 1f);
            Color32 outline = new Color(0.05f, 0.04f, 0.04f, 1f);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (y < 52)
                    {
                        if (y < 32 && x > 45 && x < w - 45)
                        {
                            pixels[row + x] = clear;
                            continue;
                        }
                        bool border = x < 3 || x >= w - 3 || y < 3 || y >= 49 || (y == 32 && x > 45 && x < w - 45);
                        pixels[row + x] = border ? outline : (y > 42 ? woodTop : woodFront);
                        continue;
                    }

                    if (x >= 65 && x <= 115 && y < 85)
                    {
                        bool bezel = x < 70 || x > 110 || y < 56 || y > 80;
                        pixels[row + x] = bezel ? monitorBezel : monitorScreen;
                        continue;
                    }

                    pixels[row + x] = clear;
                }
            }

            return BakeSprite(key, "2D_Desk_Placeholder", w, h, pixels, 50f);
        }

        public static Sprite GetOrCreateCheckerFloorSprite(Color c1, Color c2)
        {
            string key = $"floor_{ColorUtility.ToHtmlStringRGBA(c1)}_{ColorUtility.ToHtmlStringRGBA(c2)}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 128;
            var pixels = new Color32[size * size];
            Color32 col1 = c1;
            Color32 col2 = c2;

            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                int ty = y >> 4;
                for (int x = 0; x < size; x++)
                {
                    pixels[row + x] = (((x >> 4) + ty) & 1) == 0 ? col1 : col2;
                }
            }

            return BakeSprite(key, "2D_Floor_Placeholder", size, size, pixels, 12.8f, FilterMode.Point);
        }

        public static Sprite GetOrCreateAnimatronic2DSprite(string id, Color themeColor, int damageLevel, float scaleFactor = 1.0f)
        {
            string key = $"anim2d_{id}_{ColorUtility.ToHtmlStringRGBA(themeColor)}_dmg{damageLevel}_s{scaleFactor:F1}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 160;
            const int h = 224;
            var pixels = new Color32[w * h];

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 bodyFill = Color.Lerp(themeColor, new Color(0.08f, 0.08f, 0.12f, 1f), 0.55f);
            Color32 outline = new Color(0.03f, 0.03f, 0.05f, 1f);
            Color32 eyeGlow = Color.Lerp(themeColor, Color.white, 0.35f);
            Color32 white = Color.white;
            Color32 crackColor = new Color(0.02f, 0.02f, 0.02f, 1f);

            float cx = w * 0.5f;
            float headY = h * 0.74f;
            float headR = 30f * scaleFactor;
            float headRSq = headR * headR;
            float headInnerRSq = (headR - 3f) * (headR - 3f);
            float torsoW = 42f * scaleFactor;
            float torsoTop = h * 0.62f;
            float eyeOffsetX = 11f * scaleFactor;
            float eyeY = headY + 2f;
            float eyeRSq = (5.5f * scaleFactor) * (5.5f * scaleFactor);
            float pupilRSq = (5.5f * scaleFactor * 0.45f) * (5.5f * scaleFactor * 0.45f);
            float leftEyeX = cx - eyeOffsetX;
            float rightEyeX = cx + eyeOffsetX;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float dyHead = y - headY;
                float dyHeadSq = dyHead * dyHead;
                float dyEyeSq = (y - eyeY) * (y - eyeY);
                bool earY = y >= headY + headR * 0.5f && y <= headY + headR * 1.35f;
                bool torsoY = y <= torsoTop && y >= 10;
                float curTorsoHalfW = torsoW * (1f - ((float)y / h) * 0.2f);

                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float absDx = dx < 0f ? -dx : dx;
                    float distHeadSq = dx * dx + dyHeadSq;

                    bool inHead = distHeadSq <= headRSq;
                    bool inEars = earY && absDx >= headR * 0.35f && absDx <= headR * 0.75f;
                    bool inTorso = torsoY && absDx <= curTorsoHalfW;

                    if (!inHead && !inEars && !inTorso)
                    {
                        pixels[row + x] = clear;
                        continue;
                    }

                    float dLeftSq = (x - leftEyeX) * (x - leftEyeX) + dyEyeSq;
                    float dRightSq = (x - rightEyeX) * (x - rightEyeX) + dyEyeSq;
                    if (dLeftSq <= eyeRSq || dRightSq <= eyeRSq)
                    {
                        pixels[row + x] = (dLeftSq <= pupilRSq || dRightSq <= pupilRSq) ? white : eyeGlow;
                        continue;
                    }

                    bool isBorder = (inHead && distHeadSq > headInnerRSq) || (inTorso && Mathf.Abs(absDx - curTorsoHalfW) < 3f);
                    Color32 pixel = isBorder ? outline : bodyFill;

                    if (damageLevel >= 1 && ((x + y * 2) % 37) < damageLevel)
                    {
                        pixel = crackColor;
                    }

                    pixels[row + x] = pixel;
                }
            }

            return BakeSprite(key, $"2D_Animatronic_{id}_Dmg{damageLevel}", w, h, pixels, 80f);
        }

        #region Wall Mounted Physical Door & Light Buttons
        public static Sprite GetOrCreateButtonPlateSprite()
        {
            const string key = "button_plate_industrial";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 128;
            const int h = 256;
            var pixels = new Color32[w * h];

            Color32 bgDark = new Color(0.12f, 0.14f, 0.18f, 1f);
            Color bgFace = new Color(0.18f, 0.20f, 0.25f, 1f);
            Color32 border = new Color(0.35f, 0.40f, 0.48f, 1f);
            Color32 hazardYellow = new Color(0.85f, 0.70f, 0.15f, 1f);
            Color32 hazardBlack = new Color(0.10f, 0.10f, 0.12f, 1f);
            Color32 boltColor = new Color(0.65f, 0.70f, 0.78f, 1f);
            Color32 white = Color.white;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                bool isHazardRow = (y >= 5 && y <= 22) || (y >= 233 && y <= 250);
                bool isDivider = y >= 126 && y <= 129;
                bool cornerY = y <= 34 || y >= h - 35;

                for (int x = 0; x < w; x++)
                {
                    if (x < 4 || x >= w - 4 || y < 4 || y >= h - 4)
                    {
                        pixels[row + x] = bgDark;
                        continue;
                    }
                    if (x == 4 || x == w - 5 || y == 4 || y == h - 5)
                    {
                        pixels[row + x] = border;
                        continue;
                    }
                    if (isHazardRow)
                    {
                        pixels[row + x] = (((x + y) / 8) % 2 == 0) ? hazardYellow : hazardBlack;
                        continue;
                    }
                    if (isDivider)
                    {
                        pixels[row + x] = bgDark;
                        continue;
                    }
                    if (cornerY && (x <= 14 || x >= w - 15))
                    {
                        int bx = x <= 14 ? 10 : w - 11;
                        int by = y <= 34 ? 14 : h - 15;
                        int dx = x - bx;
                        int dy = y - by;
                        float distSq = dx * dx + dy * dy;
                        if (distSq <= 12.25f)
                        {
                            pixels[row + x] = distSq <= 2.25f ? white : boltColor;
                            continue;
                        }
                    }
                    float noise = Mathf.PerlinNoise(x * 0.12f, y * 0.05f) * 0.08f;
                    pixels[row + x] = new Color(bgFace.r + noise, bgFace.g + noise, bgFace.b + noise, 1f);
                }
            }

            return BakeSprite(key, "spr_door_button_backplate", w, h, pixels, 300f);
        }

        public static Sprite GetOrCreateLightButtonSprite(bool lit)
        {
            string key = lit ? "button_light_True" : "button_light_False";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 112;
            const int h = 92;
            var pixels = new Color32[w * h];

            Color bodyBase = lit ? new Color(1.0f, 1.0f, 0.92f, 1f) : new Color(0.90f, 0.91f, 0.94f, 1f);
            Color32 bodyBorder = lit ? new Color(1.0f, 0.90f, 0.40f, 1f) : new Color(0.58f, 0.62f, 0.70f, 1f);
            Color textCol = lit ? new Color(0.10f, 0.12f, 0.05f, 1f) : new Color(0.12f, 0.14f, 0.18f, 1f);
            Color32 outerFrame = new Color(0.15f, 0.17f, 0.22f, 1f);
            Color32 glowGlow = new Color(1.0f, 0.96f, 0.50f, 1f);
            Color32 lampOffInner = new Color(0.35f, 0.38f, 0.45f, 1f);
            Color32 lampOffOuter = new Color(0.20f, 0.22f, 0.28f, 1f);
            Color32 white = Color.white;

            float lampX = w * 0.5f;
            float lampY = h - 18f;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float grad = 1.0f - ((float)y / h) * 0.15f;
                Color baseRowCol = new Color(bodyBase.r * grad, bodyBase.g * grad, bodyBase.b * grad, 1f);
                Color textRowCol = Color.Lerp(baseRowCol, textCol, 0.75f);
                float dyLampSq = (y - lampY) * (y - lampY);
                bool inTextBandY = y >= 36 && y <= 48;

                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        pixels[row + x] = outerFrame;
                        continue;
                    }
                    if (x <= 5 || x >= w - 6 || y <= 5 || y >= h - 6)
                    {
                        pixels[row + x] = bodyBorder;
                        continue;
                    }
                    float distSq = (x - lampX) * (x - lampX) + dyLampSq;
                    if (distSq <= 49f)
                    {
                        pixels[row + x] = lit
                            ? (distSq <= 16f ? white : glowGlow)
                            : (distSq <= 16f ? lampOffInner : lampOffOuter);
                        continue;
                    }
                    pixels[row + x] = (inTextBandY && x >= 26 && x <= w - 27) ? textRowCol : baseRowCol;
                }
            }

            return BakeSprite(key, $"spr_button_light_{(lit ? "on" : "off")}", w, h, pixels, 300f);
        }

        public static Sprite GetOrCreateDoorButtonSprite(bool closed, bool brokenOrLocked = false)
        {
            string key = $"button_door_{closed}_{brokenOrLocked}";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 112;
            const int h = 92;
            var pixels = new Color32[w * h];

            Color bodyBase;
            Color32 bodyBorder;
            Color32 lampCol;

            if (brokenOrLocked)
            {
                bodyBase = new Color(0.95f, 0.55f, 0.10f, 1f);
                bodyBorder = new Color(1.0f, 0.85f, 0.30f, 1f);
                lampCol = new Color(1.0f, 0.90f, 0.20f, 1f);
            }
            else if (closed)
            {
                bodyBase = new Color(0.92f, 0.14f, 0.14f, 1f);
                bodyBorder = new Color(1.0f, 0.45f, 0.45f, 1f);
                lampCol = new Color(1.0f, 0.25f, 0.25f, 1f);
            }
            else
            {
                bodyBase = new Color(0.52f, 0.08f, 0.08f, 1f);
                bodyBorder = new Color(0.32f, 0.04f, 0.04f, 1f);
                lampCol = new Color(0.25f, 0.05f, 0.05f, 1f);
            }

            Color32 outerFrame = new Color(0.15f, 0.17f, 0.22f, 1f);
            Color32 white = Color.white;
            float lampX = w * 0.5f;
            float lampY = h - 18f;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float grad = 1.0f - ((float)y / h) * 0.22f;
                Color baseRowCol = new Color(bodyBase.r * grad, bodyBase.g * grad, bodyBase.b * grad, 1f);
                Color textRowCol = Color.Lerp(baseRowCol, Color.white, 0.70f);
                float dyLampSq = (y - lampY) * (y - lampY);
                bool inTextBandY = y >= 36 && y <= 48;

                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        pixels[row + x] = outerFrame;
                        continue;
                    }
                    if (x <= 5 || x >= w - 6 || y <= 5 || y >= h - 6)
                    {
                        pixels[row + x] = bodyBorder;
                        continue;
                    }
                    float distSq = (x - lampX) * (x - lampX) + dyLampSq;
                    if (distSq <= 49f)
                    {
                        pixels[row + x] = distSq <= 16f ? white : lampCol;
                        continue;
                    }
                    pixels[row + x] = (inTextBandY && x >= 26 && x <= w - 27) ? textRowCol : baseRowCol;
                }
            }

            return BakeSprite(key, $"spr_button_door_{(closed ? "closed" : "open")}_{(brokenOrLocked ? "lockout" : "normal")}", w, h, pixels, 300f);
        }

        /// <summary>
        /// Lightweight procedural fracture lines, dark scorch cracks, and faint electrical spark dots
        /// layered subtly over Normal animatronic sprites during Shattered form (6B complement to heavy 6A shading).
        /// </summary>
        public static Sprite GetOrCreateShatteredCracksOverlaySprite()
        {
            const string key = "shattered_cracks_overlay_v1";
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 256;
            var pixels = new Color32[size * size];

            // Deterministic spiderweb crack segments concentrated over the center torso & head silhouette (leaves edges transparent)
            var rng = new System.Random(42719);
            Vector2[] origins =
            {
                new Vector2(128f, 162f), // Head/jaw fracture
                new Vector2(114f, 118f), // Left chest crack
                new Vector2(146f, 102f), // Right rib/casing crack
                new Vector2(126f, 74f)   // Lower torso crack
            };

            for (int o = 0; o < origins.Length; o++)
            {
                int branches = 5;
                for (int b = 0; b < branches; b++)
                {
                    float angle = (b / (float)branches) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.7 - 0.35);
                    Vector2 cur = origins[o];
                    int segs = 4 + rng.Next(3);
                    for (int s = 0; s < segs; s++)
                    {
                        float step = 7f + (float)rng.NextDouble() * 9f;
                        angle += (float)(rng.NextDouble() * 0.85 - 0.425);
                        Vector2 next = cur + new Vector2(Mathf.Cos(angle) * step, Mathf.Sin(angle) * step);
                        // Keep fractures cleanly within central character silhouette bounds
                        if (next.x < 56f || next.x > 200f || next.y < 36f || next.y > 224f) break;

                        float thickness = s == 0 ? 1.85f : (s == 1 ? 1.35f : 0.95f);
                        byte crackAlpha = (byte)(s <= 1 ? 225 : 165);
                        DrawCrackSegment(pixels, size, cur, next, thickness, new Color32(12, 8, 14, crackAlpha));

                        // Occasional subtle amber/electric spark point right at a fracture junction
                        if (s == 1 && rng.NextDouble() < 0.42)
                        {
                            DrawSparkDot(pixels, size, next, 3.2f, new Color32(255, 196, 110, 210));
                        }
                        cur = next;
                    }
                }
            }

            return BakeSprite(key, "Shattered_Cracks_Overlay", size, size, pixels, 100f);
        }

        public static Texture2D GetOrCreateShatteredCracksOverlayTexture()
        {
            var sp = GetOrCreateShatteredCracksOverlaySprite();
            return sp != null ? sp.texture : null;
        }

        private static void DrawCrackSegment(Color32[] pixels, int size, Vector2 a, Vector2 b, float radius, Color32 col)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, b) * 1.6f));
            int radI = Mathf.CeilToInt(radius + 1f);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);
                for (int dy = -radI; dy <= radI; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= size) continue;
                    for (int dx = -radI; dx <= radI; dx++)
                    {
                        int px = cx + dx;
                        if (px < 0 || px >= size) continue;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > radius + 0.6f) continue;
                        float edge = Mathf.Clamp01(1f - Mathf.Max(0f, d - radius * 0.45f) / Mathf.Max(0.25f, radius * 0.65f));
                        byte aByte = (byte)Mathf.RoundToInt(col.a * edge);
                        int idx = py * size + px;
                        if (aByte > pixels[idx].a)
                        {
                            pixels[idx] = new Color32(col.r, col.g, col.b, aByte);
                        }
                    }
                }
            }
        }

        private static void DrawSparkDot(Color32[] pixels, int size, Vector2 center, float radius, Color32 col)
        {
            int cx = Mathf.RoundToInt(center.x);
            int cy = Mathf.RoundToInt(center.y);
            int radI = Mathf.CeilToInt(radius);
            for (int dy = -radI; dy <= radI; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= size) continue;
                for (int dx = -radI; dx <= radI; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= size) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > radius) continue;
                    float falloff = Mathf.Pow(1f - d / radius, 1.8f);
                    byte aByte = (byte)Mathf.RoundToInt(col.a * falloff);
                    int idx = py * size + px;
                    if (aByte > pixels[idx].a)
                    {
                        pixels[idx] = new Color32(col.r, col.g, col.b, aByte);
                    }
                }
            }
        }
        #endregion
    }
}
