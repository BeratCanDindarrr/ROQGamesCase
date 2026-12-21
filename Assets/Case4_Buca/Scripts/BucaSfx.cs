using UnityEngine;

namespace RoqCase.Buca
{
    // One per scene; the beats reach it through Instance.
    public class BucaSfx : MonoBehaviour
    {
        [SerializeField] private AudioClip flick;
        [SerializeField] private AudioClip glide;
        [SerializeField, Range(0f, 1f)] private float glideVolume = 0.42f;
        [SerializeField] private Vector2 glidePitch = new Vector2(0.68f, 1.38f);
        [SerializeField, Range(0f, 1f)] private float flickVolume = 0.7f;
        [SerializeField] private AudioClip bounce;
        [Tooltip("Volume of a wall bounce at a crawl and at full speed.")]
        [SerializeField] private Vector2 bounceVolume = new Vector2(0.15f, 0.6f);
        [Tooltip("The spinning arm uses the bounce clip, lower.")]
        [SerializeField] private float armPitch = 0.75f;
        [SerializeField] private AudioClip smash;
        [SerializeField, Range(0f, 1f)] private float smashVolume = 1f;
        [SerializeField] private AudioClip lid;
        [SerializeField, Range(0f, 1f)] private float lidVolume = 0.7f;
        [SerializeField] private AudioClip drop;
        [SerializeField, Range(0f, 1f)] private float dropVolume = 0.9f;
        [SerializeField] private AudioClip goal;
        [SerializeField, Range(0f, 1f)] private float goalVolume = 0.7f;
        [Tooltip("Camera falling into the hole, then softer and higher as the new round opens.")]
        [SerializeField] private AudioClip dive;
        [SerializeField, Range(0f, 1f)] private float diveVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float arriveVolume = 0.25f;
        [SerializeField] private float arrivePitch = 1.2f;
        [Tooltip("Random pitch spread on repeated sounds, so they don't sound like a machine gun.")]
        [SerializeField, Range(0f, 0.2f)] private float pitchJitter = 0.05f;
        [Tooltip("Voices that can sound at once; each keeps its own pitch.")]
        [SerializeField] private int voices = 8;

        private AudioSource[] _sources;
        private AudioSource _glide;
        private int _next;

        public static BucaSfx Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _glide = gameObject.AddComponent<AudioSource>();
            _glide.clip = glide;
            _glide.loop = true;
            _glide.volume = 0f;
            _sources = new AudioSource[Mathf.Max(1, voices)];
            for (var i = 0; i < _sources.Length; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
                _sources[i].spatialBlend = 0f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Glide(float strength)
        {
            _glide.pitch = Mathf.Lerp(glidePitch.x, glidePitch.y, strength);
            _glide.volume = Mathf.MoveTowards(_glide.volume, strength * glideVolume, 5f * Time.unscaledDeltaTime);
            if (_glide.volume > 0f && !_glide.isPlaying) _glide.Play();
            else if (_glide.volume == 0f && _glide.isPlaying) _glide.Stop();
        }

        public void Flick() => Play(flick, flickVolume, Jitter());
        // strength: 0 slowest to 1 fastest.
        public void Bounce(float strength) => Play(bounce, Mathf.Lerp(bounceVolume.x, bounceVolume.y, strength), Jitter());
        public void ArmHit() => Play(bounce, bounceVolume.y, armPitch * Jitter());
        public void Smash() => Play(smash, smashVolume, 1f);
        public void Lid() => Play(lid, lidVolume, 1f);
        public void Drop() => Play(drop, dropVolume, 1f);
        public void Goal() => Play(goal, goalVolume, 1f);
        public void Dive() => Play(dive, diveVolume, 1f);
        public void Arrive() => Play(dive, arriveVolume, arrivePitch);

        private float Jitter() => 1f + Random.Range(-pitchJitter, pitchJitter);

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
