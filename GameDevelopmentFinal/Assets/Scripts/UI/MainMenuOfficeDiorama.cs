using UnityEngine;
using Tylerland.Config;
using Tylerland.Office;

namespace Tylerland.UI
{
    /// <summary>
    /// Live 45-degree top-down, 360-degree rotating cutaway diorama of the Tylerland Security Office
    /// for the Main Menu background. Uses the real hand-drawn office walls, checkered floor, desk + props,
    /// dark corridors, and doorway animatronic sprites (Erle, Tyler, Orville, Sandy), fading near-side walls
    /// smoothly out of the camera's way while animatronics periodically appear in visible doorways with
    /// eerie occasional Nightmare flicker glitches.
    /// </summary>
    public class MainMenuOfficeDiorama : MonoBehaviour
    {
        [Header("45-Degree Orbit Camera")]
        [SerializeField] private float _orbitRadius = 9.4f;
        [SerializeField] private float _orbitHeight = 8.9f;
        [SerializeField] private float _orbitSpeedDegrees = 8.5f;
        [SerializeField] private float _cameraFov = 42f;
        [SerializeField] private Vector3 _lookTarget = new Vector3(0f, 1.05f, 0f);

        private ShopUIArtConfig _art;
        private Camera _cam;
        private Transform _dioramaRoot;
        private float _orbitAngleDeg = 32f;

        // 0=Left(Erle), 1=Center(Tyler), 2=Right(Orville), 3=Rear(Sandy)
        private static readonly Vector3[] WallPositions =
        {
            new Vector3(-4.82f, 1.75f, 0f),
            new Vector3(0f, 1.75f, 4.82f),
            new Vector3(4.82f, 1.75f, 0f),
            new Vector3(0f, 1.75f, -4.82f)
        };

        private static readonly Quaternion[] WallRotations =
        {
            Quaternion.Euler(0f, -90f, 0f),
            Quaternion.Euler(0f, 0f, 0f),
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, 180f, 0f)
        };

        // Inward-facing normal of each wall (points toward office center)
        private static readonly Vector3[] WallInwardNormals =
        {
            Vector3.right,
            Vector3.back,
            Vector3.left,
            Vector3.forward
        };

        private static readonly Vector3[] OutwardDirs =
        {
            Vector3.left,
            Vector3.forward,
            Vector3.right,
            Vector3.back
        };

        private readonly SpriteRenderer[] _wallRenderers = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _corridorRenderers = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _animRenderers = new SpriteRenderer[4];
        private readonly float[] _wallAlpha = new float[4];

        // Doorway apparition state per door
        private readonly bool[] _animVisible = new bool[4];
        private readonly float[] _animAlpha = new float[4];
        private readonly float[] _animStayTimer = new float[4];
        private readonly float[] _animGlitchTimer = new float[4];
        private readonly bool[] _animIsNightmareGlitch = new bool[4];
        private float _nextSpawnCountdown = 1.4f;

        private SpriteRenderer _floorRenderer;
        private SpriteRenderer _lampGlowRenderer;
        private static Sprite _lampGlowSprite;

        public void Build()
        {
            _art = ShopUIArtConfig.LoadOrResolve();
            _cam = Camera.main;

            if (_cam != null)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0.012f, 0.012f, 0.016f, 1f);
                _cam.fieldOfView = _cameraFov;
                _cam.nearClipPlane = 0.3f;
                _cam.farClipPlane = 80f;
            }

            if (_dioramaRoot != null) Destroy(_dioramaRoot.gameObject);
            var rootGo = new GameObject("MainMenu_OfficeDiorama");
            rootGo.transform.SetParent(transform, false);
            _dioramaRoot = rootGo.transform;

            BuildFloorAndGlow();
            BuildWallsCorridorsAndAnimatronics();
            UpdateCameraTransform(0f);
            UpdateWallCutawayAlphas(immediate: true);
        }

        private void BuildFloorAndGlow()
        {
            // Checkered office floor (10.1m x 10.1m)
            var floorGo = new GameObject("Diorama_Floor");
            floorGo.transform.SetParent(_dioramaRoot, false);
            floorGo.transform.localPosition = Vector3.zero;
            floorGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _floorRenderer = floorGo.AddComponent<SpriteRenderer>();
            _floorRenderer.sprite = _art != null ? _art.dioramaFloor : null;
            _floorRenderer.sortingOrder = 0;
            _floorRenderer.color = new Color(0.58f, 0.58f, 0.64f, 1f);
            if (_floorRenderer.sprite != null)
            {
                OfficeArtManager.FitSpriteRendererToSize(_floorRenderer, new Vector2(10.1f, 10.1f));
            }

            // Subtle warm overhead bulb glow pool centered on the checkered floor
            var glowGo = new GameObject("Diorama_CenterGlowPool");
            glowGo.transform.SetParent(_dioramaRoot, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            glowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _lampGlowRenderer = glowGo.AddComponent<SpriteRenderer>();
            _lampGlowRenderer.sprite = GetOrCreateLampGlowSprite();
            _lampGlowRenderer.sortingOrder = 2;
            _lampGlowRenderer.transform.localScale = new Vector3(6.8f, 6.8f, 1f);
            _lampGlowRenderer.color = new Color(1.0f, 0.84f, 0.56f, 0.32f);
        }

        private void BuildWallsCorridorsAndAnimatronics()
        {
            string[] labels = { "Left_Erle", "Center_Tyler", "Right_Orville", "Rear_Sandy" };
            Vector2 wallSize = new Vector2(9.85f, 3.50f);
            Vector2 corrSize = new Vector2(3.10f, 3.35f);
            Vector2 animSize = new Vector2(2.05f, 2.75f);

            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = OutwardDirs[i];

                // 1. Office Wall with doorway cutout (sortingOrder = 10)
                var wallGo = new GameObject("Diorama_Wall_" + labels[i]);
                wallGo.transform.SetParent(_dioramaRoot, false);
                wallGo.transform.localPosition = WallPositions[i];
                wallGo.transform.localRotation = WallRotations[i];
                var wsr = wallGo.AddComponent<SpriteRenderer>();
                wsr.sprite = (_art != null && _art.dioramaWalls != null && i < _art.dioramaWalls.Length) ? _art.dioramaWalls[i] : null;
                wsr.sortingOrder = 10;
                wsr.color = new Color(0.62f, 0.62f, 0.68f, 1f);
                if (wsr.sprite != null) OfficeArtManager.FitSpriteRendererToSize(wsr, wallSize);
                _wallRenderers[i] = wsr;

                // 2. Dark corridor backdrop right behind doorway (sortingOrder = 1)
                var corrGo = new GameObject("Diorama_Corridor_" + labels[i]);
                corrGo.transform.SetParent(_dioramaRoot, false);
                corrGo.transform.localPosition = new Vector3(dir.x * 5.42f, 1.48f, dir.z * 5.42f);
                corrGo.transform.localRotation = WallRotations[i];
                var csr = corrGo.AddComponent<SpriteRenderer>();
                csr.sprite = _art != null ? _art.dioramaCorridorDark : null;
                csr.sortingOrder = 1;
                csr.color = new Color(0.32f, 0.34f, 0.40f, 1f);
                if (csr.sprite != null) OfficeArtManager.FitSpriteRendererToSize(csr, corrSize);
                _corridorRenderers[i] = csr;

                // 3. Doorway animatronic sprite standing inside the doorway (sortingOrder = 5)
                var animGo = new GameObject("Diorama_Animatronic_" + labels[i]);
                animGo.transform.SetParent(_dioramaRoot, false);
                animGo.transform.localPosition = new Vector3(dir.x * 5.05f, 1.42f, dir.z * 5.05f);
                animGo.transform.localRotation = WallRotations[i];
                var asr = animGo.AddComponent<SpriteRenderer>();
                asr.sprite = (_art != null && _art.dioramaDoorwayNormal != null && i < _art.dioramaDoorwayNormal.Length)
                    ? _art.dioramaDoorwayNormal[i]
                    : null;
                asr.sortingOrder = 5;
                asr.color = new Color(0.85f, 0.85f, 0.90f, 0f);
                asr.enabled = false;
                if (asr.sprite != null) OfficeArtManager.FitSpriteRendererToSize(asr, animSize);
                _animRenderers[i] = asr;

                _wallAlpha[i] = 1f;
                _animVisible[i] = false;
                _animAlpha[i] = 0f;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateCameraTransform(dt);
            UpdateWallCutawayAlphas(immediate: false);
            UpdateDoorwayApparitions(dt);
            UpdateAmbientFlicker();
        }

        private void UpdateCameraTransform(float dt)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            _orbitAngleDeg = (_orbitAngleDeg + _orbitSpeedDegrees * dt) % 360f;
            float rad = _orbitAngleDeg * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Sin(rad) * _orbitRadius, _orbitHeight, Mathf.Cos(rad) * _orbitRadius);
            _cam.transform.position = pos;
            _cam.transform.LookAt(_lookTarget, Vector3.up);
        }

        private void UpdateWallCutawayAlphas(bool immediate)
        {
            if (_cam == null) return;
            Vector3 camFlat = new Vector3(_cam.transform.position.x, 0f, _cam.transform.position.z).normalized;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < 4; i++)
            {
                // Far-side walls have inward normal pointing toward camera (dot > 0) -> visible!
                // Near-side walls between camera and center (dot <= 0) -> smoothly cutaway to transparent!
                float facing = Vector3.Dot(WallInwardNormals[i], camFlat);
                float targetAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.08f, 0.24f, facing));

                _wallAlpha[i] = immediate
                    ? targetAlpha
                    : Mathf.MoveTowards(_wallAlpha[i], targetAlpha, dt * 3.8f);

                if (_wallRenderers[i] != null)
                {
                    _wallRenderers[i].enabled = _wallAlpha[i] > 0.01f;
                    _wallRenderers[i].color = new Color(0.62f, 0.62f, 0.68f, _wallAlpha[i]);
                }
                if (_corridorRenderers[i] != null)
                {
                    _corridorRenderers[i].enabled = _wallAlpha[i] > 0.01f;
                    _corridorRenderers[i].color = new Color(0.32f, 0.34f, 0.40f, _wallAlpha[i]);
                }
            }
        }

        private void UpdateDoorwayApparitions(float dt)
        {
            _nextSpawnCountdown -= dt;
            if (_nextSpawnCountdown <= 0f)
            {
                TrySpawnAnimatronicInVisibleDoorway();
                _nextSpawnCountdown = Random.Range(2.4f, 4.6f);
            }

            Vector2 animSize = new Vector2(2.05f, 2.75f);

            for (int i = 0; i < 4; i++)
            {
                var sr = _animRenderers[i];
                if (sr == null) continue;

                // If this wall is rotating to the near cutaway side, dismiss the apparition cleanly
                if (_animVisible[i] && _wallAlpha[i] < 0.45f)
                {
                    _animVisible[i] = false;
                }

                if (_animVisible[i])
                {
                    _animStayTimer[i] -= dt;
                    if (_animStayTimer[i] <= 0f)
                    {
                        _animVisible[i] = false;
                    }
                    else
                    {
                        // Occasional creepy split-second Nightmare sprite glitch!
                        _animGlitchTimer[i] -= dt;
                        if (_animGlitchTimer[i] <= 0f)
                        {
                            if (!_animIsNightmareGlitch[i] && Random.value < 0.42f)
                            {
                                _animIsNightmareGlitch[i] = true;
                                _animGlitchTimer[i] = Random.Range(0.11f, 0.22f);
                            }
                            else
                            {
                                _animIsNightmareGlitch[i] = false;
                                _animGlitchTimer[i] = Random.Range(1.1f, 2.3f);
                            }
                        }
                    }
                }

                float targetA = _animVisible[i] ? 1f : 0f;
                _animAlpha[i] = Mathf.MoveTowards(_animAlpha[i], targetA, dt * (_animVisible[i] ? 2.4f : 1.8f));

                float finalAlpha = _animAlpha[i] * _wallAlpha[i];
                sr.enabled = finalAlpha > 0.01f;
                if (sr.enabled)
                {
                    Sprite desired = _animIsNightmareGlitch[i]
                        ? GetSpriteSafe(_art?.dioramaDoorwayNightmare, i) ?? GetSpriteSafe(_art?.dioramaDoorwayNormal, i)
                        : GetSpriteSafe(_art?.dioramaDoorwayNormal, i);

                    if (desired != null && sr.sprite != desired)
                    {
                        sr.sprite = desired;
                        OfficeArtManager.FitSpriteRendererToSize(sr, animSize);
                    }

                    Color tint = _animIsNightmareGlitch[i]
                        ? new Color(0.95f, 0.44f, 0.48f, finalAlpha)
                        : new Color(0.84f, 0.84f, 0.90f, finalAlpha);
                    sr.color = tint;
                }
            }
        }

        private void TrySpawnAnimatronicInVisibleDoorway()
        {
            // Collect visible far-side doorways that don't already have an animatronic showing
            int[] candidates = new int[4];
            int count = 0;
            int activeCount = 0;

            for (int i = 0; i < 4; i++)
            {
                if (_animVisible[i]) activeCount++;
                else if (_wallAlpha[i] > 0.82f) candidates[count++] = i;
            }

            if (activeCount >= 2 || count == 0) return;

            int pick = candidates[Random.Range(0, count)];
            _animVisible[pick] = true;
            _animStayTimer[pick] = Random.Range(3.2f, 5.4f);
            _animIsNightmareGlitch[pick] = false;
            _animGlitchTimer[pick] = Random.Range(0.9f, 2.1f);
        }

        private void UpdateAmbientFlicker()
        {
            if (_lampGlowRenderer == null) return;
            float flicker = 0.30f + 0.08f * Mathf.PerlinNoise(Time.unscaledTime * 6.5f, 1.7f);
            _lampGlowRenderer.color = new Color(1.0f, 0.84f, 0.56f, flicker);
        }

        private static Sprite GetSpriteSafe(Sprite[] arr, int idx)
        {
            if (arr == null || idx < 0 || idx >= arr.Length) return null;
            return arr[idx];
        }

        private static Sprite GetOrCreateLampGlowSprite()
        {
            if (_lampGlowSprite != null) return _lampGlowSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    px[y * size + x] = new Color32(255, 224, 168, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _lampGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _lampGlowSprite;
        }
    }
}
