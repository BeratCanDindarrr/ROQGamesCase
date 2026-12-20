using DG.Tweening;
using UnityEngine;

namespace RoqCase.FitTheShape
{
    // Plays the Fit The Shape sounds. One per scene; the beats reach it through Instance.
    public class FitTheShapeSfx : MonoBehaviour
    {
        // Major pentatonic, in semitones: quick successive hits climb it and always sound in tune.
        private static readonly int[] Scale = { 0, 2, 4, 7, 9, 12 };

        [SerializeField] private AudioClip hop;
        [SerializeField, Range(0f, 1f)] private float hopVolume = 0.62f;
        [Tooltip("Trampoline throwing a shape.")]
        [SerializeField] private AudioClip boing;
        [SerializeField, Range(0f, 1f)] private float boingVolume = 0.41f;
        [Tooltip("Waiting shapes thrown one after another: semitones up per shape.")]
        [SerializeField] private float boingStepSemitones = 2f;
        [Tooltip("Landing on a trampoline to wait there.")]
        [SerializeField] private AudioClip park;
        [SerializeField, Range(0f, 1f)] private float parkVolume = 0.42f;
        [Tooltip("Snapping into the hole.")]
        [SerializeField] private AudioClip seat;
        [SerializeField, Range(0f, 1f)] private float seatVolume = 0.87f;
        [Tooltip("Hits closer together than this climb the scale; a longer pause starts it over.")]
        [SerializeField] private float seatComboWindow = 1.2f;
        [Tooltip("One drum column turning to the next row.")]
        [SerializeField] private AudioClip tick;
        [SerializeField, Range(0f, 1f)] private float tickVolume = 0.58f;
        [Tooltip("Starts with a short lift, so it plays from the last seat and its first note lands as the reels start.")]
        [SerializeField] private AudioClip win;
        [SerializeField, Range(0f, 1f)] private float winVolume = 0.86f;
        [Tooltip("Reels spinning at the end; fades out so the endless spin doesn't tire the ear.")]
        [SerializeField] private AudioClip spinLoop;
        [SerializeField, Range(0f, 1f)] private float spinVolume = 0.31f;
        [SerializeField] private float spinHold = 1.5f;
        [SerializeField] private float spinFade = 2.5f;
        [Tooltip("Random pitch spread on repeated sounds, so they don't sound like a machine gun.")]
        [SerializeField, Range(0f, 0.2f)] private float pitchJitter = 0.05f;
        [Tooltip("Voices that can sound at once; each keeps its own pitch.")]
        [SerializeField] private int voices = 10;

        private AudioSource[] _sources;
        private AudioSource _spin;
        private int _next;
        private int _combo;
        private float _lastSeat = float.NegativeInfinity;

        public static FitTheShapeSfx Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _sources = new AudioSource[Mathf.Max(1, voices)];
            for (var i = 0; i < _sources.Length; i++) _sources[i] = AddSource();
            _spin = AddSource();
            _spin.clip = spinLoop;
            _spin.loop = true;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Hop() => Play(hop, hopVolume, Jitter());
        // order: how many waiting shapes were thrown right before this one.
        public void Boing(int order) => Play(boing, boingVolume, Semitones(order * boingStepSemitones) * Jitter());
        public void Park() => Play(park, parkVolume, Jitter());
        // The columns climb the same scale as the seats, so a turn sounds like part of the tune.
        public void Tick(int column) => Play(tick, tickVolume, Semitones(Scale[column % Scale.Length]));

        public void Seat()
        {
            _combo = Time.time - _lastSeat <= seatComboWindow ? Mathf.Min(_combo + 1, Scale.Length - 1) : 0;
            _lastSeat = Time.time;
            Play(seat, seatVolume, Semitones(Scale[_combo]));
        }

        // spinDelay: how long after the last seat the reels start turning.
        public void Finale(float spinDelay)
        {
            Play(win, winVolume, 1f);
            if (spinLoop == null) return;
            _spin.volume = spinVolume;
            _spin.PlayDelayed(spinDelay);
            DOTween.To(() => _spin.volume, v => _spin.volume = v, 0f, spinFade).SetDelay(spinDelay + spinHold)
                // For now the scene starts over once the finale sounds have died away.
                .SetLink(gameObject).OnComplete(RoqCase.Common.SceneReplay.Replay);
        }

        private float Jitter() => 1f + Random.Range(-pitchJitter, pitchJitter);

        private static float Semitones(float steps) => Mathf.Pow(2f, steps / 12f);

        private AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        // Round-robin voices: pitch is per AudioSource, so overlapping pitched shots need their own source.
        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }
    }
}
