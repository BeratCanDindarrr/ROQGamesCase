using DG.Tweening;
using RoqCase.Common;
using UnityEngine;

namespace RoqCase.Buca
{
    // The hole where the puck started, shut by a lid. Once the blocks are scattered the lid rattles and is blown off;
    // as the puck starts round the lip a whirlwind shaped by how it came in spins up, and once it drops the hole celebrates.
    public class GoalHole : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PillarColor = Shader.PropertyToID("_Color");

        [SerializeField] private Renderer rim;
        [SerializeField] private Transform lid;
        [SerializeField] private CameraFeedback cameraFeedback;
        [SerializeField] private ParticleSystem ringVfx;
        [SerializeField] private ParticleSystem lidBurstVfx;
        [SerializeField] private ParticleSystem windVfx;
        [SerializeField] private SpriteRenderer[] hearts;
        [Tooltip("Streaks shot out round the rim as the puck is swallowed.")]
        [SerializeField] private ParticleSystem goalBurst;
        [Tooltip("Cylinder of light standing on the hole.")]
        [SerializeField] private Renderer pillar;

        [Header("Lid rattles (anticipation)")]
        [SerializeField] private float openDelay = 0.12f;
        [SerializeField] private float rattleDuration = 0.28f;
        [SerializeField] private float rattleAngle = 7f;
        [SerializeField] private float rattleLift = 0.12f;

        [Header("Lid blown off (impact)")]
        [Tooltip("Where the lid lands, from the hole: outside the arena, so it never covers anything.")]
        [SerializeField] private Vector3 lidLanding = new Vector3(1.2f, 0f, -4.6f);
        [SerializeField] private float lidHeight = 4f;
        [SerializeField] private float lidFlight = 0.75f;
        [SerializeField] private Vector3 lidSpin = new Vector3(-720f, 90f, 0f);
        [SerializeField] private float lidBounce = 0.5f;
        [SerializeField] private float lidBounceDuration = 0.22f;
        [SerializeField] private float lidShake = 0.09f;
        [SerializeField] private float lidShakeDuration = 0.2f;

        [Header("Puck swallowed (satisfaction)")]
        [SerializeField] private float gulp = 0.22f;
        [SerializeField] private float gulpDuration = 0.45f;
        [SerializeField] private Color rimFlash = Color.white;
        [SerializeField] private float rimFlashDuration = 0.35f;
        [SerializeField] private float pillarRise = 0.12f;
        [SerializeField] private float pillarFade = 0.35f;
        [SerializeField] private float heartRise = 2.6f;
        [SerializeField] private float heartSpread = 1.1f;
        [SerializeField] private float heartDuration = 1f;
        [SerializeField] private float heartStagger = 0.07f;

        [Header("Whirlwind (each pair: weakest and strongest entry)")]
        [Tooltip("Streaks per pulse.")]
        [SerializeField] private Vector2 windStreaks = new Vector2(3f, 6f);
        [Tooltip("How far from the hole the spirals have widened by the time they fade.")]
        [SerializeField] private Vector2 windRadius = new Vector2(1.9f, 4f);
        [Tooltip("Spin round the hole, the way the puck is turning (radians per second).")]
        [SerializeField] private Vector2 windSpin = new Vector2(5f, 8f);
        [Tooltip("Drift of the whole whirl along the puck's entry direction. Small keeps it round.")]
        [SerializeField] private Vector2 windDrift = new Vector2(0f, 1f);
        [Tooltip("Where the streaks start, inside the mouth of the hole.")]
        [SerializeField] private float windStartRadius = 0.6f;
        [Tooltip("The pulses together cover the puck's trip round the lip.")]
        [SerializeField] private int windPulses = 7;
        [SerializeField] private float windPulseInterval = 0.12f;

        private void Awake()
        {
            foreach (var heart in hearts) heart.enabled = false;
            pillar.enabled = false;
        }

        public void Open()
        {
            var ground = lid.position;
            DOTween.Sequence().SetLink(lid.gameObject)
                .AppendInterval(openDelay)
                .Append(lid.DOShakeRotation(rattleDuration, new Vector3(rattleAngle, 0f, rattleAngle), 30, 90f, false))
                .Join(lid.DOMoveY(ground.y + rattleLift, rattleDuration).SetEase(Ease.InQuad))
                .AppendCallback(BlowLid)
                .Append(lid.DOJump(ground + lidLanding, lidHeight, 1, lidFlight).SetEase(Ease.Linear))
                .Join(lid.DORotate(lidSpin, lidFlight, RotateMode.FastBeyond360).SetEase(Ease.Linear))
                .Append(lid.DOJump(ground + lidLanding * 1.1f, lidBounce, 1, lidBounceDuration).SetEase(Ease.Linear));
        }

        private void BlowLid()
        {
            lidBurstVfx.Play();
            ringVfx.Play();
            BucaSfx.Instance.Lid();
            cameraFeedback.Shake(lidShake, lidShakeDuration);
            Punch();
        }

        public void Celebrate()
        {
            Punch();
            foreach (var material in rim.materials)
                material.DOColor(rimFlash, BaseColor, rimFlashDuration).From().SetEase(Ease.InQuad).SetLink(gameObject);
            ringVfx.Play();
            goalBurst.Play();
            RaisePillar();
            BucaSfx.Instance.Goal();

            for (var i = 0; i < hearts.Length; i++) PopHeart(hearts[i], i);
        }

        // direction: the way the puck was going as it reached the hole; turn: +1 clockwise seen from above, -1 the other
        // way; strength: 0 slowest to 1 fastest.
        public void Whirl(Vector3 direction, float turn, float strength)
        {
            var shape = windVfx.shape;
            shape.radius = windStartRadius;

            var emission = windVfx.emission;
            var count = (short)Mathf.RoundToInt(Mathf.Lerp(windStreaks.x, windStreaks.y, strength));
            emission.SetBurst(0, new ParticleSystem.Burst(0f, count, count, windPulses, windPulseInterval));

            var drift = direction * Mathf.Lerp(windDrift.x, windDrift.y, strength);
            var velocity = windVfx.velocityOverLifetime;
            velocity.x = drift.x;
            velocity.z = drift.z;
            velocity.radial = (Mathf.Lerp(windRadius.x, windRadius.y, strength) - windStartRadius)
                              / windVfx.main.startLifetime.constantMax;
            velocity.orbitalY = turn * Mathf.Lerp(windSpin.x, windSpin.y, strength);
            windVfx.Play();
        }

        private void Punch()
        {
            transform.DOKill(true);
            transform.DOPunchScale(new Vector3(gulp, 0f, gulp), gulpDuration, 6, 0.6f).SetLink(gameObject);
        }

        private void RaisePillar()
        {
            var body = pillar.transform;
            var foot = body.position.y - body.localScale.y;
            var height = body.localScale.y;
            // The cylinder grows from its middle, so it is moved up along with its height to stay on its foot.
            void Grow(float t)
            {
                body.localScale = new Vector3(body.localScale.x, height * t, body.localScale.z);
                body.position = new Vector3(body.position.x, foot + height * t, body.position.z);
            }

            Grow(0.1f);
            pillar.enabled = true;
            DOTween.Sequence().SetLink(pillar.gameObject)
                .Append(DOVirtual.Float(0.1f, 1f, pillarRise, Grow).SetEase(Ease.OutCubic))
                .Append(pillar.material.DOFade(0f, PillarColor, pillarFade).SetEase(Ease.OutQuad))
                .AppendCallback(() => pillar.enabled = false);
        }

        private void PopHeart(SpriteRenderer heart, int index)
        {
            var body = heart.transform;
            var scale = body.localScale;
            var side = hearts.Length > 1 ? Mathf.Lerp(-1f, 1f, index / (hearts.Length - 1f)) : 0f;
            var target = body.position + body.up * heartRise + body.right * (side * heartSpread);
            heart.enabled = true;
            body.localScale = Vector3.zero;
            DOTween.Sequence().SetLink(heart.gameObject).SetDelay(index * heartStagger)
                .Append(body.DOScale(scale, heartDuration * 0.3f).SetEase(Ease.OutBack, 3f))
                .Insert(0f, body.DOMove(target, heartDuration).SetEase(Ease.OutCubic))
                .Insert(heartDuration * 0.65f, heart.DOFade(0f, heartDuration * 0.35f));
        }
    }
}
