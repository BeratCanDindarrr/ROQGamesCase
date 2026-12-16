using UnityEngine;

namespace RoqCase.BlockHole
{
    // Plays the Block Hole one-shots. One per scene; the beats reach it through Instance.
    public class BlockHoleSfx : MonoBehaviour
    {
        [SerializeField] private AudioClip pick;
        [SerializeField, Range(0f, 1f)] private float pickVolume = 0.5f;
        [SerializeField] private float pickPitch = 1.12f;
        [SerializeField] private AudioClip cellTick;
        [SerializeField, Range(0f, 1f)] private float cellTickVolume = 0.2f;
        [SerializeField] private AudioClip bump;
        [SerializeField, Range(0f, 1f)] private float bumpVolume = 0.6f;
        [SerializeField] private AudioClip slam;
        [SerializeField, Range(0f, 1f)] private float slamVolume = 1f;
        [SerializeField] private AudioClip shatter;
        [SerializeField, Range(0f, 1f)] private float shatterVolume = 0.85f;
        [SerializeField] private AudioClip tilePop;
        [SerializeField, Range(0f, 1f)] private float tilePopVolume = 0.5f;
        [Tooltip("Shards being sucked down into the hole.")]
        [SerializeField] private AudioClip suckIn;
        [SerializeField, Range(0f, 1f)] private float suckInVolume = 0.5f;
        [Tooltip("Gulp as each shard goes under; each one a little higher, up to the cap.")]
        [SerializeField] private AudioClip swallow;
        [SerializeField, Range(0f, 1f)] private float swallowVolume = 0.45f;
        [SerializeField] private float swallowStepSemitones = 0.7f;
        [SerializeField] private float swallowMaxSemitones = 7f;
        [Tooltip("Wrong drop: the block refuses and flies home.")]
        [SerializeField] private AudioClip reject;
        [SerializeField, Range(0f, 1f)] private float rejectVolume = 0.5f;
        [Tooltip("One-shot when a block first hovers its hole (the loop below proved too distracting).")]
        [SerializeField] private AudioClip hoverCue;
        [SerializeField, Range(0f, 1f)] private float hoverCueVolume = 0.35f;
        [Tooltip("The hole has closed over completely.")]
        [SerializeField] private AudioClip closeDone;
        [SerializeField, Range(0f, 1f)] private float closeDoneVolume = 0.45f;
        [Tooltip("Each closing tile plays this many semitones higher than the one before.")]
        [SerializeField] private float tilePopStepSemitones = 2f;
        [Tooltip("Soft suction bed that loops while a block hovers over its hole.")]
        [SerializeField] private AudioClip vacuumLoop;
        [SerializeField, Range(0f, 1f)] private float vacuumVolume = 0.3f;
        [SerializeField] private float vacuumFadeIn = 0.15f;
        [SerializeField] private float vacuumFadeOut = 0.1f;
        [Tooltip("Random pitch spread on repeated sounds, so they don't sound like a machine gun.")]
        [SerializeField, Range(0f, 0.2f)] private float pitchJitter = 0.05f;

        [Tooltip("Voices that can sound at once; each keeps its own pitch.")]
        [SerializeField] private int voices = 6;

        private AudioSource[] _sources;
        private int _next;
        private AudioSource _vacuum;
        private bool _vacuumOn;

        public static BlockHoleSfx Instance { get; private set; }

        // Lets the editor capture tool rebuild the soundtrack of a recorded take (clip, volume, pitch).
        public static event System.Action<AudioClip, float, float> Played;

        private void Awake()
        {
            Instance = this;
            _sources = new AudioSource[Mathf.Max(1, voices)];
            for (var i = 0; i < _sources.Length; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
                _sources[i].spatialBlend = 0f;
            }

            _vacuum = gameObject.AddComponent<AudioSource>();
            _vacuum.clip = vacuumLoop;
            _vacuum.loop = true;
            _vacuum.playOnAwake = false;
            _vacuum.spatialBlend = 0f;
            _vacuum.volume = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetVacuum(bool on)
        {
            if (on && !_vacuumOn) Play(hoverCue, hoverCueVolume, 1f);
            _vacuumOn = on;
            if (!on || vacuumLoop == null || _vacuum.isPlaying) return;
            // Start somewhere random in the loop so repeated hovers don't all begin with the same swell.
            _vacuum.time = Random.Range(0f, vacuumLoop.length);
            _vacuum.Play();
        }

        // Unscaled: the fade must keep going through hit-stop.
        private void Update()
        {
            var target = _vacuumOn ? vacuumVolume : 0f;
            var fade = _vacuumOn ? vacuumFadeIn : vacuumFadeOut;
            _vacuum.volume = Mathf.MoveTowards(_vacuum.volume, target, vacuumVolume / Mathf.Max(fade, 0.001f) * Time.unscaledDeltaTime);
            if (!_vacuumOn && _vacuum.isPlaying && _vacuum.volume <= 0f) _vacuum.Stop();
        }

        public void Pick() => Play(pick, pickVolume, pickPitch);
        public void Reject() => Play(reject, rejectVolume, 1f);
        public void SuckIn() => Play(suckIn, suckInVolume, 1f);
        public void Swallow(int index) =>
            Play(swallow, swallowVolume, Mathf.Pow(2f, Mathf.Min(index * swallowStepSemitones, swallowMaxSemitones) / 12f) * Jitter());
        public void CloseDone() => Play(closeDone, closeDoneVolume, 1f);
        public void CellTick() => Play(cellTick, cellTickVolume, Jitter());
        public void Bump() => Play(bump, bumpVolume, Jitter());
        public void Slam() => Play(slam, slamVolume, 1f);
        public void Shatter() => Play(shatter, shatterVolume, Jitter());
        public void TilePop(int index) => Play(tilePop, tilePopVolume, Mathf.Pow(2f, index * tilePopStepSemitones / 12f));

        private float Jitter() => 1f + Random.Range(-pitchJitter, pitchJitter);

        // Round-robin voices: pitch is per AudioSource, so overlapping pitched shots need their own source.
        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
            Played?.Invoke(clip, volume, pitch);
        }
    }
}
