using System;
using System.Collections;
using UnityEngine;
using Tylerland.Core;
using Tylerland.Config;

namespace Tylerland.Office
{
    public enum PhoneCallState
    {
        Idle,
        Ringing,
        Active,
        Muted,
        Completed
    }

    /// <summary>
    /// Section 4.5: Phone System.
    /// Manages the introductory and lore telephone calls at the start of each night.
    /// Features auto-answer after 4s, audio playback with ducking, mute option (from Night 2),
    /// subtitles, and lore flag unlock triggers.
    /// </summary>
    public class PhoneSystem : Singleton<PhoneSystem>
    {
        protected override bool PersistAcrossScenes => false;
        [Header("Audio Source")]
        [SerializeField] private AudioSource _audioSource;

        [Header("Timings (Roadmap 4.5)")]
        [Tooltip("Ringing duration before auto-answering the phone")]
        [SerializeField] private float _ringDuration = 4.0f;

        [Tooltip("Delay in seconds after 12:00 AM shift start before phone starts ringing")]
        [SerializeField] private float _startDelay = 2.0f;

        [Header("Runtime State (Read Only)")]
        [SerializeField] private PhoneCallState _callState = PhoneCallState.Idle;
        [SerializeField] private bool _muteAllowed = false;
        [SerializeField] private string _currentSubtitle = "";
        private string _currentSpeaker = "ELLIOT MERCER";

        private Coroutine _callRoutine;

        public PhoneCallState CallState => _callState;
        public bool IsCallActive => _callState == PhoneCallState.Active;
        public string CurrentSubtitle => _currentSubtitle;
        public string CurrentSpeaker => _currentSpeaker;
        public bool MuteAllowed => _muteAllowed;

        private readonly struct TimedSubtitleCue
        {
            public readonly float StartSeconds;
            public readonly string Text;

            public TimedSubtitleCue(float startSeconds, string text)
            {
                StartSeconds = startSeconds;
                Text = text;
            }
        }

        // Exact audio-synced subtitle timelines matched directly to Assets/Resources/Audio/PhoneCalls/PhoneCall_Night1.wav (99.16s)
        private static readonly TimedSubtitleCue[] Night1Cues =
        {
            new TimedSubtitleCue( 0.00f, "Hello? Can you hear me? Ah, wonderful! My name is Elliot Mercer, one of the founders of Grail Robotics. First of all, welcome to Tylerland: Animal Kingdom!"),
            new TimedSubtitleCue(10.50f, "I'm genuinely glad to have you here. After all these years, we're finally on the verge of restoring this place to its former glory, and you're going to play a very important part in that."),
            new TimedSubtitleCue(21.50f, "Personally responsible for the safety of the legendary Tyler and his wonderful crew! Believe me, ten years ago, people would have killed to be in your position."),
            new TimedSubtitleCue(31.00f, "Now, as you probably know, Tylerland was one of the finest creations of Grail Robotics, one of the biggest names in the region. And if you've ever tried one of our legendary steaks, I imagine the memories alone were enough to bring you back here, huh?"),
            new TimedSubtitleCue(44.80f, "Anyway, we're glad you chose us, kid."),
            new TimedSubtitleCue(47.20f, "The room you're sitting in right now used to be where Tyler and his friends would rise up to the main stage. Nowadays, it serves as a makeshift security office. The only way back upstairs is that ladder, but that's entirely up to you. Not that you'd want to leave this lovely little room anyway! Hahaha!"),
            new TimedSubtitleCue(64.20f, "Oh, and if you're looking for somewhere to spend that hard-earned paycheck of yours, you might want to check out the arcade machines upstairs."),
            new TimedSubtitleCue(70.80f, "Before I go, keep an eye on Sandy, our little snake. She's always been quite the hardworking little mechanic. You might catch her wandering around tonight."),
            new TimedSubtitleCue(79.00f, "She's a sneaky little snake, after all. That's our Sandy!"),
            new TimedSubtitleCue(83.00f, "If she ever gets a little too close, put that mask on. She might just mistake you for one of her mechanical friends."),
            new TimedSubtitleCue(90.00f, "Oh, and one more thing..."),
            new TimedSubtitleCue(91.80f, "<i>(Quietly)</i> Whatever you do, don't let her fix you."),
            new TimedSubtitleCue(95.00f, "<i>(Cheerfully)</i> Well, good luck, kid! I'll see you tomorrow night, on the next tape!")
        };

        private static readonly TimedSubtitleCue[] Night2Cues =
        {
            new TimedSubtitleCue( 0.00f, "Hey, kid! Welcome back! I guess our little Sandy didn't give you too much trouble last night, huh? Hahaha!"),
            new TimedSubtitleCue( 6.80f, "Ah, Tylerland... So far from your glory days, yet so close to getting them back."),
            new TimedSubtitleCue(13.00f, "Anyway, anyway! Tonight, you'll be joined by our very own doctor, Orville the Orca!"),
            new TimedSubtitleCue(18.80f, "He can detect injuries from quite a distance. How, you ask? Thanks to the little sensors on his nose! He'll scan you, figure out what's wrong, and take care of the problem."),
            new TimedSubtitleCue(29.00f, "Keep an eye on him through the cameras, and if he comes looking for you, shine that flashlight at him. That should interrupt his little examination."),
            new TimedSubtitleCue(36.50f, "<i>(Quietly)</i> Don't bleed around him... He'll find the wound in no time."),
            new TimedSubtitleCue(40.00f, "<i>(Cheerfully)</i> And he'll have you feeling as good as new!"),
            new TimedSubtitleCue(42.80f, "<i>(Quietly)</i> Minus a little piece of your head, perhaps..."),
            new TimedSubtitleCue(45.50f, "Ahem... Hahaha! Good joke, right?"),
            new TimedSubtitleCue(48.20f, "See you tomorrow night, little Tyler!"),
            new TimedSubtitleCue(50.20f, "You know, like calling you a little lion, but with Tyler instead... Get it? Yeah, you get it.")
        };

        private static readonly TimedSubtitleCue[] Night3Cues =
        {
            new TimedSubtitleCue( 0.00f, "Dun, dun, duuun!"),
            new TimedSubtitleCue( 2.00f, "You little criminal! I heard you set a new high score on one of our arcade machines last night! Sheriff Erle is coming to arrest you for your crimes!"),
            new TimedSubtitleCue(10.50f, "Hahaha! Just kidding, kid."),
            new TimedSubtitleCue(13.20f, "You know, back in the day, we even gave out little sheriff badges to the children who visited Tylerland. For a whole afternoon, they could become deputies and help Erle catch imaginary criminals. The kids absolutely loved it!"),
            new TimedSubtitleCue(26.50f, "Ah... Those were the days."),
            new TimedSubtitleCue(29.20f, "Anyway, our beloved Sheriff Erle was responsible for keeping Tylerland safe. Nothing could escape those sharp eagle eyes of his!"),
            new TimedSubtitleCue(37.00f, "He's quite serious about identifying people, though. If he comes looking for you, make sure he gets a good look at your face. A little light should do the trick."),
            new TimedSubtitleCue(45.50f, "And whatever you do, don't try to hide your face from him."),
            new TimedSubtitleCue(48.80f, "You wouldn't want to be mistaken for a criminal, would you?"),
            new TimedSubtitleCue(51.80f, "<i>(Quietly)</i> He's not particularly good at admitting his mistakes...")
        };

        private static readonly TimedSubtitleCue[] Night4Cues =
        {
            new TimedSubtitleCue( 0.00f, "Ladies and gentlemen, boys and girls! Please welcome the one, the only, the king of the Animal Kingdom... Tyler the Lion!"),
            new TimedSubtitleCue(10.50f, "Hahaha! Sorry, kid. Old habits die hard. I used to hear that introduction every single day, and somehow, I never got tired of it."),
            new TimedSubtitleCue(19.20f, "Tyler wasn't just the face of our restaurant. He was the face of everything we had worked for. Without him, there would be no Tylerland."),
            new TimedSubtitleCue(26.50f, "You should've seen this place back then. Every table was full, children were singing along, and their parents were probably wishing we'd turn the music down! Hahaha!"),
            new TimedSubtitleCue(35.50f, "Ahh, Tyler... The legendary Tyler."),
            new TimedSubtitleCue(38.80f, "If you happen to meet him tonight, introduce yourself first. Keep that flashlight on him for a good five seconds. Every king deserves his spotlight, after all!"),
            new TimedSubtitleCue(46.80f, "Then run back to your desk and hide behind that mask like a little coward!"),
            new TimedSubtitleCue(50.80f, "It takes courage to face the king twice with the same face, you know."),
            new TimedSubtitleCue(54.20f, "And Tyler is a king, so don't make any mistakes..."),
            new TimedSubtitleCue(57.50f, "Respect the king, kid."),
            new TimedSubtitleCue(59.50f, "<i>(With exaggerated enthusiasm)</i> LONG LIVE TYLER!")
        };

        private static readonly TimedSubtitleCue[] Night5Cues =
        {
            new TimedSubtitleCue( 0.00f, "Well, well, well... Five nights already, huh, kid?"),
            new TimedSubtitleCue( 4.10f, "I must admit, you've done a wonderful job."),
            new TimedSubtitleCue( 7.00f, "You know, when my old friend Percival and I opened this place back in 1978, we had no idea how much it would mean to so many people."),
            new TimedSubtitleCue(15.50f, "Percy used to say that machines could bring people happiness. And for a while, he was absolutely right."),
            new TimedSubtitleCue(21.75f, "I wish you could've met him, kid. He would've loved seeing someone take care of his creations again."),
            new TimedSubtitleCue(26.50f, "<i>(Brief silence)</i>"),
            new TimedSubtitleCue(27.50f, "Perhaps things would've been different if he were still here."),
            new TimedSubtitleCue(30.75f, "Ah... Listen to me, getting sentimental in my old age."),
            new TimedSubtitleCue(34.75f, "Anyway, all four members of our wonderful family will be keeping you company tonight. Just remember everything I've told you, and be careful with those old machines."),
            new TimedSubtitleCue(43.75f, "They're not exactly as forgiving as they used to be."),
            new TimedSubtitleCue(46.75f, "Well, kid... One last night."),
            new TimedSubtitleCue(49.25f, "Let's bring Tylerland back to life.")
        };

        private static TimedSubtitleCue[] GetTimedCuesForNight(int nightNumber)
        {
            switch (nightNumber)
            {
                case 1: return Night1Cues;
                case 2: return Night2Cues;
                case 3: return Night3Cues;
                case 4: return Night4Cues;
                case 5: return Night5Cues;
                default: return null;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
            }
        }

        private void Start()
        {
            GameEvents.OnNightStarted += HandleNightStarted;
            GameEvents.OnNightCompleted += HandleNightEndedOrDied;
            GameEvents.OnPlayerDied += HandlePlayerDied;
            GameEvents.OnJumpscare += HandlePlayerDied;
            GameEvents.OnRunReset += HandleRunReset;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            GameEvents.OnNightStarted -= HandleNightStarted;
            GameEvents.OnNightCompleted -= HandleNightEndedOrDied;
            GameEvents.OnPlayerDied -= HandlePlayerDied;
            GameEvents.OnJumpscare -= HandlePlayerDied;
            GameEvents.OnRunReset -= HandleRunReset;
        }

        private void HandleNightEndedOrDied(int night) => StopCallImmediate();
        private void HandlePlayerDied(string killer) => StopCallImmediate();

        private void HandleNightStarted(int nightNumber)
        {
            // Fetch night config
            NightConfig config = null;
            if (TylerlandBootstrap.HasInstance)
            {
                config = TylerlandBootstrap.Instance.GetConfigForNight(nightNumber);
            }

            if (config != null)
            {
                TriggerNightCall(config);
            }
        }

        public void TriggerNightCall(NightConfig config)
        {
            if (_callRoutine != null) StopCoroutine(_callRoutine);
            _callRoutine = StartCoroutine(NightCallRoutine(config));
        }

        private IEnumerator NightCallRoutine(NightConfig config)
        {
            _callState = PhoneCallState.Idle;
            _muteAllowed = config.muteAllowed;
            _currentSubtitle = "";

            // Wait after shift begins
            yield return new WaitForSeconds(_startDelay);

            // Ringing state with vintage office phone ringtone
            _callState = PhoneCallState.Ringing;
            Debug.Log("[PhoneSystem] *RING* *RING* Phone is ringing...");
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.loop = false;
                _audioSource.clip = ProceduralAudioFactory.GetPhoneRingClip();
                _audioSource.volume = AudioSettingsManager.SfxVolume;
                _audioSource.Play();
            }

            float ringElapsed = 0f;
            while (ringElapsed < _ringDuration)
            {
                if (_audioSource != null) _audioSource.volume = AudioSettingsManager.SfxVolume;
                ringElapsed += Time.deltaTime;
                yield return null;
            }

            // Auto-answer call with handset pickup click + spoken telephone voice audio
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: true), AudioSettingsManager.SfxVolume);
            }

            _callState = PhoneCallState.Active;
            _currentSpeaker = config.nightNumber >= 7 ? "PERCIVAL SUMMERS" : "ELLIOT MERCER";
            TimedSubtitleCue[] timedCues = GetTimedCuesForNight(config.nightNumber);
            _currentSubtitle = (timedCues != null && timedCues.Length > 0) ? timedCues[0].Text : config.phoneCallSubtitles;
            Debug.Log($"[PhoneSystem] Call answered ({_currentSpeaker}, Night {config.nightNumber})!");

            // Resolve spoken voice clip: Inspector override -> Resources/Audio/PhoneCalls/PhoneCall_Night{N} -> procedural fallback
            AudioClip voiceClip = config.phoneCallClip;
            if (voiceClip == null)
            {
                voiceClip = Resources.Load<AudioClip>($"Audio/PhoneCalls/PhoneCall_Night{config.nightNumber}");
            }
            if (voiceClip == null)
            {
                voiceClip = ProceduralAudioFactory.CreatePhoneSpeechFallbackClip(_currentSubtitle);
            }

            if (voiceClip != null && _audioSource != null)
            {
                _audioSource.clip = voiceClip;
                _audioSource.loop = false;
                _audioSource.volume = AudioSettingsManager.VoiceVolume;
                _audioSource.Play();

                // Wait for full spoken clip (tolerant of Pause where AudioListener.pause pauses isPlaying!)
                float voiceElapsed = 0f;
                float clipDur = Mathf.Max(0.5f, voiceClip.length);
                int cueIdx = 0;
                while (voiceElapsed < clipDur)
                {
                    if (_audioSource != null) _audioSource.volume = AudioSettingsManager.VoiceVolume;
                    if (!AudioListener.pause && Time.timeScale > 0f)
                    {
                        voiceElapsed += Time.deltaTime;
                        if (timedCues != null && timedCues.Length > 0)
                        {
                            while (cueIdx + 1 < timedCues.Length && voiceElapsed >= timedCues[cueIdx + 1].StartSeconds)
                            {
                                cueIdx++;
                            }
                            _currentSubtitle = timedCues[cueIdx].Text;
                        }
                    }
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(6.0f);
            }

            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: false), AudioSettingsManager.SfxVolume);
            }

            CompleteCall(config.nightNumber);
        }

        public void MuteCall()
        {
            if (!_muteAllowed || _callState != PhoneCallState.Active)
            {
                Debug.LogWarning("[PhoneSystem] Cannot mute: call not active or mute not permitted on this night.");
                return;
            }

            Debug.Log("[PhoneSystem] Call muted by player.");
            if (_callRoutine != null)
            {
                StopCoroutine(_callRoutine);
                _callRoutine = null;
            }
            _callState = PhoneCallState.Muted;
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.PlayOneShot(ProceduralAudioFactory.GetPhoneClickClip(isPickup: false), AudioSettingsManager.SfxVolume);
            }

            _currentSubtitle = "";
        }

        private void CompleteCall(int night)
        {
            _callRoutine = null;
            _callState = PhoneCallState.Completed;
            _currentSubtitle = "";

            // Unlock environmental lore flag if meta progression manager exists
            if (MetaProgressionManager.HasInstance)
            {
                MetaProgressionManager.Instance.UnlockLoreFlag($"LORE_CALL_NIGHT_{night}");
            }

            Debug.Log($"[PhoneSystem] Night {night} call completed.");
        }

        private void StopCallImmediate()
        {
            if (_callRoutine != null)
            {
                StopCoroutine(_callRoutine);
                _callRoutine = null;
            }
            if (_audioSource != null) _audioSource.Stop();
            _callState = PhoneCallState.Idle;
            _currentSubtitle = "";
        }

        private void HandleRunReset()
        {
            StopCallImmediate();
        }
    }
}
