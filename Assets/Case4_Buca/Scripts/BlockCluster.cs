using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.Buca
{
    // The green blocks. They stand still until the puck hits, then fly apart with real physics;
    // any that tumble back over the open hole fall into it.
    public class BlockCluster : MonoBehaviour
    {
        private const float DestroyBelow = -5f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Collider floor;

        [Header("Scatter (impact)")]
        [Tooltip("Sideways launch speed; blocks near the impact get the most.")]
        [SerializeField] private Vector2 outwardSpeed = new Vector2(6f, 11f);
        [SerializeField] private Vector2 upwardSpeed = new Vector2(7f, 12f);
        [Tooltip("0 = straight away from the middle of the cluster, 1 = straight along the puck's direction.")]
        [SerializeField, Range(0f, 1f)] private float alongPuck = 0.25f;
        [Tooltip("Distance from the impact at which a block only gets the weakest push.")]
        [SerializeField] private float falloffDistance = 3.5f;
        [SerializeField] private float spin = 14f;
        [Tooltip("On top of normal gravity, so the blocks feel heavy instead of floating.")]
        [SerializeField] private float extraGravity = 14f;

        [Tooltip("No collisions for this long after the hit: packed this tight they would jam against each other and the wall.")]
        [SerializeField] private float launchGrace = 0.16f;

        [Header("Shoved by the puck afterwards")]
        [SerializeField] private float blockRadius = 0.35f;
        [SerializeField] private float shoveMinSpeed = 3f;
        [SerializeField] private float shoveLift = 4f;

        [Header("Blown by the gust from the hole (each pair: weakest and strongest)")]
        [SerializeField] private Vector2 gustRadius = new Vector2(4f, 10f);
        [SerializeField] private Vector2 gustPush = new Vector2(5f, 18f);
        [SerializeField] private Vector2 gustLift = new Vector2(3f, 9f);
        [Tooltip("Sideways swirl and drift along the puck's entry direction, next to the straight outward push of 1.")]
        [SerializeField] private float gustSwirl = 0.6f;
        [SerializeField] private float gustDrift = 0.7f;
        [Tooltip("The hole draws no blocks in for this long after the gust.")]
        [SerializeField] private float gustCalm = 1.2f;

        [Header("Hit colour")]
        [SerializeField] private Color[] hitColors =
        {
            new Color(1f, 0.12f, 0.55f), new Color(1f, 0.15f, 0.12f), new Color(1f, 0.3f, 0.75f)
        };
        [SerializeField] private float colorDelay = 0.05f;
        [SerializeField] private float colorDuration = 0.18f;

        [Header("Falling into the hole")]
        [SerializeField] private float swallowRadius = 0.95f;
        [SerializeField] private float swallowHeight = 0.75f;
        [SerializeField] private float swallowPull = 3f;
        [Tooltip("Blocks that land this close to the hole are drawn in, so none is left lying in front of it.")]
        [SerializeField] private float drainRadius = 2.2f;
        [SerializeField] private float drainForce = 45f;
        [SerializeField] private float drainDelay = 0.35f;

        private readonly List<Rigidbody> _blocks = new List<Rigidbody>();
        private readonly HashSet<Rigidbody> _falling = new HashSet<Rigidbody>();
        private Vector3 _hole;
        private bool _scattered;
        private float _drainFrom;

        public Bounds Bounds { get; private set; }

        private void Awake()
        {
            GetComponentsInChildren(_blocks);
            var bounds = _blocks[0].GetComponent<Renderer>().bounds;
            foreach (var body in _blocks) bounds.Encapsulate(body.GetComponent<Renderer>().bounds);
            Bounds = bounds;
        }

        public void Scatter(Vector3 impact, Vector3 puckDirection, Vector3 hole)
        {
            _hole = hole;
            _scattered = true;
            _drainFrom = Time.time + drainDelay;
            foreach (var body in _blocks)
            {
                var away = Vector3.ProjectOnPlane(body.position - Bounds.center, Vector3.up).normalized;
                var heading = Vector3.Lerp(away, puckDirection, alongPuck).normalized;
                var distance = Vector3.ProjectOnPlane(body.position - impact, Vector3.up).magnitude;
                var strength = (1f - Mathf.Clamp01(distance / falloffDistance) * 0.7f) * Random.Range(0.7f, 1f);

                body.isKinematic = false;
                body.linearVelocity = heading * Mathf.Lerp(outwardSpeed.x, outwardSpeed.y, strength)
                                      + Vector3.up * Random.Range(upwardSpeed.x, upwardSpeed.y);
                var hull = body.GetComponent<Collider>();
                hull.enabled = false;
                DOVirtual.DelayedCall(launchGrace, () => hull.enabled = true, false).SetLink(body.gameObject);
                body.maxAngularVelocity = spin;
                body.angularVelocity = Random.insideUnitSphere * spin;

                var material = body.GetComponent<Renderer>().material;
                material.SetColor(BaseColor, Color.white);
                material.DOColor(hitColors[Random.Range(0, hitColors.Length)], BaseColor, colorDuration)
                    .SetDelay(colorDelay).SetLink(body.gameObject);
            }
        }

        // The puck is not a physics body; it kicks any block lying in its way aside.
        public void Shove(Vector3 puck, float radius, Vector3 velocity)
        {
            foreach (var body in _blocks)
            {
                var away = body.position - puck;
                if (away.y > radius || !body.GetComponent<Collider>().enabled) continue;
                away.y = 0f;
                if (away.magnitude > radius + blockRadius) continue;
                var kick = away.normalized * Mathf.Max(velocity.magnitude * 0.5f, shoveMinSpeed) + velocity * 0.5f;
                // Already on its way: don't kick it again every frame.
                if (Vector3.Dot(body.linearVelocity, kick.normalized) >= kick.magnitude * 0.5f) continue;
                body.linearVelocity = kick + Vector3.up * shoveLift;
                body.angularVelocity = Random.insideUnitSphere * spin;
            }
        }

        public void Blow(Vector3 from, Vector3 direction, float turn, float strength)
        {
            _drainFrom = Time.time + gustCalm;
            var radius = Mathf.Lerp(gustRadius.x, gustRadius.y, strength);
            foreach (var body in _blocks)
            {
                var offset = Vector3.ProjectOnPlane(body.position - from, Vector3.up);
                if (offset.magnitude > radius || _falling.Contains(body)) continue;
                var outward = offset.normalized;
                var heading = (outward + Vector3.Cross(Vector3.up, outward) * (turn * gustSwirl) + direction * gustDrift).normalized;
                var near = 1f - offset.magnitude / radius;
                body.linearVelocity = heading * (Mathf.Lerp(gustPush.x, gustPush.y, strength) * near)
                                      + Vector3.up * (Mathf.Lerp(gustLift.x, gustLift.y, strength) * near);
                body.angularVelocity = Random.insideUnitSphere * (spin * near);
            }
        }

        private void FixedUpdate()
        {
            if (!_scattered) return;
            for (var i = _blocks.Count - 1; i >= 0; i--)
            {
                var body = _blocks[i];
                if (body.position.y < DestroyBelow)
                {
                    _blocks.RemoveAt(i);
                    Destroy(body.gameObject);
                    continue;
                }

                var offset = Vector3.ProjectOnPlane(body.position - _hole, Vector3.up);
                if (body.position.y < swallowHeight && offset.magnitude < swallowRadius && _falling.Add(body))
                {
                    // The ground has no real hole, so a block over the mouth simply stops touching it.
                    Physics.IgnoreCollision(body.GetComponent<Collider>(), floor);
                    body.WakeUp();
                    body.linearVelocity = -offset * swallowPull + Vector3.up * Mathf.Min(body.linearVelocity.y, 0f);
                }

                if (Time.time >= _drainFrom && body.position.y < swallowHeight && offset.magnitude < drainRadius)
                    body.AddForce(-offset.normalized * drainForce, ForceMode.Acceleration);

                // Adding force wakes a body, so let the settled ones sleep.
                if (!body.IsSleeping()) body.AddForce(Vector3.down * extraGravity, ForceMode.Acceleration);
            }
        }
    }
}
