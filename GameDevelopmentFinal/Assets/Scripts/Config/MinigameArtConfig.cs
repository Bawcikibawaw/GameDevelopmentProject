using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tylerland.Config
{
    /// <summary>
    /// Swappable pixel-art sprite container for all 5 retro VHS/FNAF arcade minigames:
    /// Night 1 Sandy, Night 2 Orville, Night 3 Erle, Night 4 Tyler, and Post-Night 5 Vessel CREATE.
    /// Any unassigned slot automatically falls back to crisp procedural Atari-style pixel-art placeholders
    /// from RetroPixelSpriteBank, so real pixel art can be dropped in later with zero code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "MinigameArtConfig", menuName = "Tylerland/Minigame Art Config")]
    public class MinigameArtConfig : ScriptableObject
    {
        public const string ResourcesPath = "MinigameArtConfig";
        private const string FolderPath = "Assets/Sprites/minigames/";

        [Header("Night 1 — Sandy's Repair Shift")]
        public Sprite sandyMapBackground;
        public Sprite sandyWalk1;
        public Sprite sandyWalk2;
        public Sprite chairBroken;
        public Sprite chairFixed;
        public Sprite tableBroken;
        public Sprite tableFixed;
        public Sprite doorBroken;
        public Sprite doorFixed;
        public Sprite staffIdle;
        public Sprite staffHorror;

        [Header("Night 2 — Orville's Medical Bay")]
        public Sprite orvilleMapBackground;
        public Sprite orvilleWalk1;
        public Sprite orvilleWalk2;
        public Sprite childInjured;
        public Sprite childBandaged;
        public Sprite childHorror;

        [Header("Night 3 — Sheriff Erle's Patrol")]
        public Sprite erleRoadBackground;
        public Sprite erleCar1;
        public Sprite erleCar2;
        public Sprite suspectRun1;
        public Sprite suspectRun2;
        public Sprite victimTruth;

        [Header("Night 4 — Tyler's Stage Show")]
        public Sprite tylerStageBackground;
        public Sprite tylerNormal1;
        public Sprite tylerNormal2;
        public Sprite tylerBloody1;
        public Sprite tylerBloody2;
        public Sprite crowdCheer;
        public Sprite crowdBodies;

        [Header("Post-Night 5 — Vessel CREATE")]
        public Sprite createHubBackground;
        public Sprite vesselWalk1;
        public Sprite vesselWalk2;
        public Sprite createShellSandy;
        public Sprite createShellOrville;
        public Sprite createShellErle;
        public Sprite createShellTyler;

        [Header("Shared Retro Arcade FX")]
        public Sprite arrowBeacon;
        public Sprite sparkBurst;

        private static MinigameArtConfig _cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
        }

        public static MinigameArtConfig LoadOrResolve()
        {
            if (_cached != null) return _cached;

            _cached = Resources.Load<MinigameArtConfig>(ResourcesPath);
            if (_cached == null)
            {
                _cached = CreateInstance<MinigameArtConfig>();
            }

#if UNITY_EDITOR
            _cached.FillMissingFromEditorFolder();
#endif
            return _cached;
        }

#if UNITY_EDITOR
        public void FillMissingFromEditorFolder()
        {
            // Night 1 — Sandy
            if (sandyMapBackground == null) sandyMapBackground = LoadSprite("sandy_bg.png");
            if (sandyWalk1 == null) sandyWalk1 = LoadSprite("sandy_walk1.png");
            if (sandyWalk2 == null) sandyWalk2 = LoadSprite("sandy_walk2.png");
            if (chairBroken == null) chairBroken = LoadSprite("chair_broken.png");
            if (chairFixed == null) chairFixed = LoadSprite("chair_fixed.png");
            if (tableBroken == null) tableBroken = LoadSprite("table_broken.png");
            if (tableFixed == null) tableFixed = LoadSprite("table_fixed.png");
            if (doorBroken == null) doorBroken = LoadSprite("door_broken.png");
            if (doorFixed == null) doorFixed = LoadSprite("door_fixed.png");
            if (staffIdle == null) staffIdle = LoadSprite("staff_idle.png");
            if (staffHorror == null) staffHorror = LoadSprite("staff_horror.png");

            // Night 2 — Orville
            if (orvilleMapBackground == null) orvilleMapBackground = LoadSprite("orville_bg.png");
            if (orvilleWalk1 == null) orvilleWalk1 = LoadSprite("orville_walk1.png");
            if (orvilleWalk2 == null) orvilleWalk2 = LoadSprite("orville_walk2.png");
            if (childInjured == null) childInjured = LoadSprite("child_injured.png");
            if (childBandaged == null) childBandaged = LoadSprite("child_bandaged.png");
            if (childHorror == null) childHorror = LoadSprite("child_horror.png");

            // Night 3 — Erle
            if (erleRoadBackground == null) erleRoadBackground = LoadSprite("erle_bg.png");
            if (erleCar1 == null) erleCar1 = LoadSprite("erle_car1.png");
            if (erleCar2 == null) erleCar2 = LoadSprite("erle_car2.png");
            if (suspectRun1 == null) suspectRun1 = LoadSprite("suspect_1.png");
            if (suspectRun2 == null) suspectRun2 = LoadSprite("suspect_2.png");
            if (victimTruth == null) victimTruth = LoadSprite("victim_truth.png");

            // Night 4 — Tyler
            if (tylerStageBackground == null) tylerStageBackground = LoadSprite("tyler_bg.png");
            if (tylerNormal1 == null) tylerNormal1 = LoadSprite("tyler_normal1.png");
            if (tylerNormal2 == null) tylerNormal2 = LoadSprite("tyler_normal2.png");
            if (tylerBloody1 == null) tylerBloody1 = LoadSprite("tyler_bloody1.png");
            if (tylerBloody2 == null) tylerBloody2 = LoadSprite("tyler_bloody2.png");
            if (crowdCheer == null) crowdCheer = LoadSprite("crowd_cheer.png");
            if (crowdBodies == null) crowdBodies = LoadSprite("crowd_bodies.png");

            // Post-Night 5 — CREATE
            if (createHubBackground == null) createHubBackground = LoadSprite("create_bg.png");
            if (vesselWalk1 == null) vesselWalk1 = LoadSprite("vessel_1.png");
            if (vesselWalk2 == null) vesselWalk2 = LoadSprite("vessel_2.png");
            if (createShellSandy == null) createShellSandy = LoadSprite("shell_sandy.png");
            if (createShellOrville == null) createShellOrville = LoadSprite("shell_orville.png");
            if (createShellErle == null) createShellErle = LoadSprite("shell_erle.png");
            if (createShellTyler == null) createShellTyler = LoadSprite("shell_tyler.png");

            // Shared FX
            if (arrowBeacon == null) arrowBeacon = LoadSprite("arrow_beacon.png");
            if (sparkBurst == null) sparkBurst = LoadSprite("spark_burst.png");
        }

        private static Sprite LoadSprite(string fileName)
        {
            string path = FolderPath + fileName;
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;

            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] is Sprite sp) return sp;
                }
            }
            return null;
        }
#endif
    }
}
