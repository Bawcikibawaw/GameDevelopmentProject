using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tylerland.Config
{
    /// <summary>
    /// Centralized AudioClip pool asset for Tyler (Normal & Nightmare) and Erle (Normal & Nightmare Good/Bad Cop).
    /// Stored at Assets/Resources/AnimatronicVoicelineBank.asset so every clip in Assets/Voicelines/
    /// is bundled automatically in both Unity Editor Play Mode and Standalone Builds.
    /// </summary>
    [CreateAssetMenu(fileName = "AnimatronicVoicelineBank", menuName = "Tylerland/Animatronic Voiceline Bank")]
    public class AnimatronicVoicelineBank : ScriptableObject
    {
        public const string ResourcesPath = "AnimatronicVoicelineBank";

        [Header("Erle — Normal / Shattered (Erle1..5)")]
        public AudioClip[] erleNormalClips = new AudioClip[0];

        [Header("Erle — Nightmare Good Cop (ErleGoodCop1..5)")]
        public AudioClip[] erleNightmareGoodCopClips = new AudioClip[0];

        [Header("Erle — Nightmare Bad Cop (ErleBadCop..5)")]
        public AudioClip[] erleNightmareBadCopClips = new AudioClip[0];

        [Header("Tyler — Normal / Shattered Phases (1..4)")]
        public AudioClip[] tylerPhase1Clips = new AudioClip[0];
        public AudioClip[] tylerPhase2Clips = new AudioClip[0];
        public AudioClip[] tylerPhase3Clips = new AudioClip[0];
        public AudioClip[] tylerPhase4Clips = new AudioClip[0];

        [Header("Tyler — Normal / Shattered Combat")]
        public AudioClip[] tylerNormalAttackClips = new AudioClip[0];
        public AudioClip[] tylerNormalDefendClips = new AudioClip[0];

        [Header("Tyler — Nightmare Obedience Gimmick Orders")]
        [Tooltip("TylerNightmareGimmick 1.mp3 — 'Hide your face.'")]
        public AudioClip tylerGimmickHideYourFace;
        [Tooltip("TylerNightmareGimmick 2.mp3 — 'Look at me.'")]
        public AudioClip tylerGimmickLookAtMe;
        [Tooltip("TylerNightmareGimmick 3.mp3 — 'Don't move.'")]
        public AudioClip tylerGimmickDontMove;

        [Header("Tyler — Nightmare Defend & Random")]
        public AudioClip[] tylerNightmareDefendClips = new AudioClip[0];
        public AudioClip[] tylerNightmareRandomClips = new AudioClip[0];

        [Header("Orville — Sound Pack (Idle, Approach, Siren, Jumpscares)")]
        public AudioClip orvilleIdleCall;
        public AudioClip orvilleApproach;
        public AudioClip orvilleSirenWarning;
        public AudioClip orvilleNormalJumpscare;
        public AudioClip orvilleNightmareJumpscare;

        [Header("Sandy — Robot Jumpscares (Normal & Nightmare)")]
        public AudioClip sandyNormalJumpscare;
        public AudioClip sandyNightmareJumpscare;

        private static AnimatronicVoicelineBank _cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cached = null;
        }

        public static AnimatronicVoicelineBank LoadOrResolve()
        {
            if (_cached != null) return _cached;

            _cached = Resources.Load<AnimatronicVoicelineBank>(ResourcesPath);
            if (_cached == null)
            {
                _cached = CreateInstance<AnimatronicVoicelineBank>();
            }

#if UNITY_EDITOR
            _cached.FillMissingFromEditorFolder();
#endif
            return _cached;
        }

        public AudioClip[] GetTylerPhasePool(int stageIndex)
        {
            switch (Mathf.Clamp(stageIndex, 0, 3))
            {
                case 0: return tylerPhase1Clips;
                case 1: return tylerPhase2Clips;
                case 2: return tylerPhase3Clips;
                default: return tylerPhase4Clips;
            }
        }

        public AudioClip GetCustomJumpscareClip(string animatronicId, bool isNightmare)
        {
            if (string.IsNullOrEmpty(animatronicId)) return null;
            string lower = animatronicId.ToLowerInvariant();
            if (lower.Contains("orville") || lower.Contains("shark"))
            {
                return isNightmare
                    ? (orvilleNightmareJumpscare != null ? orvilleNightmareJumpscare : orvilleNormalJumpscare)
                    : orvilleNormalJumpscare;
            }
            if (lower.Contains("sandy") || lower.Contains("snake"))
            {
                return isNightmare
                    ? (sandyNightmareJumpscare != null ? sandyNightmareJumpscare : sandyNormalJumpscare)
                    : sandyNormalJumpscare;
            }
            return null;
        }

#if UNITY_EDITOR
        [ContextMenu("Auto-Fill Voicelines From Assets/Voicelines")]
        public void FillMissingFromEditorFolder()
        {
            if (IsEmpty(erleNormalClips))
                erleNormalClips = LoadClips("Assets/Voicelines/Erle", "Erle1.mp3", "Erle2.mp3", "Erle3.mp3", "Erle4.mp3", "Erle5.mp3");

            if (IsEmpty(erleNightmareGoodCopClips))
                erleNightmareGoodCopClips = LoadClips("Assets/Voicelines/Erle", "ErleGoodCop1.mp3", "ErleGoodCop2.mp3", "ErleGoodCop3.mp3", "ErleGoodCop4.mp3", "ErleGoodCop5.mp3");

            if (IsEmpty(erleNightmareBadCopClips))
                erleNightmareBadCopClips = LoadClips("Assets/Voicelines/Erle", "ErleBadCop.mp3", "ErleBadCop2.mp3", "ErleBadCop3.mp3", "ErleBadCop4.mp3", "ErleBadCop5.mp3");

            if (IsEmpty(tylerPhase1Clips))
                tylerPhase1Clips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerPhase1Ses1.mp3", "TylerPhase1Ses2.mp3", "TylerPhase1Ses3.mp3", "TylerPhase1Ses4.mp3", "TylerPhase1Ses5.mp3", "TylerPhase1Ses6.mp3");

            if (IsEmpty(tylerPhase2Clips))
                tylerPhase2Clips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerPhase2Ses1.mp3", "TylerPhase2Ses2.mp3", "TylerPhase2Ses3.mp3", "TylerPhase2Ses4.mp3", "TylerPhase2Ses5.mp3", "TylerPhase2Ses6.mp3");

            if (IsEmpty(tylerPhase3Clips))
                tylerPhase3Clips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerPhase3Ses1.mp3", "TylerPhase3Ses2.mp3", "TylerPhase3Ses3.mp3", "TylerPhase3Ses4.mp3", "TylerPhase3Ses5.mp3", "TylerPhase3Ses6.mp3");

            if (IsEmpty(tylerPhase4Clips))
                tylerPhase4Clips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerPhase4Ses1.mp3", "TylerPhase4Ses2.mp3", "TylerPhase4Ses3.mp3", "TylerPhase4Ses4.mp3", "TylerPhase4Ses5.mp3");

            if (IsEmpty(tylerNormalAttackClips))
                tylerNormalAttackClips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerAttack1.mp3", "TylerAttack2.mp3", "TylerAttack3.mp3");

            if (IsEmpty(tylerNormalDefendClips))
                tylerNormalDefendClips = LoadClips("Assets/Voicelines/Tyler_Normal", "TylerDefend1.mp3", "TylerDefend2.mp3", "TylerDefend3.mp3", "TylerDefend4.mp3");

            if (tylerGimmickHideYourFace == null)
                tylerGimmickHideYourFace = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Tyler_Nightmare/TylerNightmareGimmick 1.mp3");

            if (tylerGimmickLookAtMe == null)
                tylerGimmickLookAtMe = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Tyler_Nightmare/TylerNightmareGimmick 2.mp3");

            if (tylerGimmickDontMove == null)
                tylerGimmickDontMove = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Tyler_Nightmare/TylerNightmareGimmick 3.mp3");

            if (IsEmpty(tylerNightmareDefendClips))
                tylerNightmareDefendClips = LoadClips("Assets/Voicelines/Tyler_Nightmare", "TylerNightmareDefend1.mp3", "TylerNightmareDefend2.mp3", "TylerNightmareDefend3.mp3", "TylerNightmareDefend4.mp3", "TylerNightmareDefend5.mp3");

            if (IsEmpty(tylerNightmareRandomClips))
                tylerNightmareRandomClips = LoadClips("Assets/Voicelines/Tyler_Nightmare", "TylerNightmareRandom1.mp3", "TylerNightmareRandom2.mp3", "TylerNightmareRandom3.mp3", "TylerNightmareRandom4.mp3", "TylerNightmareRandom5.mp3", "TylerNightmareRandom6.mp3", "TylerNightmareRandom7.mp3");

            if (orvilleIdleCall == null)
                orvilleIdleCall = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Orville_Sound_Pack/Orville_01_Idle_Call.mp3");
            if (orvilleApproach == null)
                orvilleApproach = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Orville_Sound_Pack/Orville_02_Approach.mp3");
            if (orvilleSirenWarning == null)
                orvilleSirenWarning = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Orville_Sound_Pack/Orville_03_Siren_Warning.mp3");
            if (orvilleNormalJumpscare == null)
                orvilleNormalJumpscare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Orville_Sound_Pack/Orville_04_Normal_Jumpscare.mp3");
            if (orvilleNightmareJumpscare == null)
                orvilleNightmareJumpscare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Orville_Sound_Pack/Orville_05_Nightmare_Jumpscare.mp3");

            if (sandyNormalJumpscare == null)
                sandyNormalJumpscare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Sandy_Robot_Jumpscares/Sandy_Normal_Jumpscare_Robot.mp3");
            if (sandyNightmareJumpscare == null)
                sandyNightmareJumpscare = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Voicelines/Sandy_Robot_Jumpscares/Sandy_Nightmare_Jumpscare_Robot.mp3");
        }

        private static bool IsEmpty(AudioClip[] arr)
        {
            if (arr == null || arr.Length == 0) return true;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] != null) return false;
            }
            return true;
        }

        private static AudioClip[] LoadClips(string folder, params string[] filenames)
        {
            var list = new List<AudioClip>(filenames.Length);
            for (int i = 0; i < filenames.Length; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{folder}/{filenames[i]}");
                if (clip != null) list.Add(clip);
            }
            return list.ToArray();
        }
#endif
    }
}
