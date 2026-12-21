using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.Buca
{
    // The green blocks, lined up along the puck's way. Each one the puck touches is kicked aside with real physics and
    // changes colour, and passes that mark on to every block it knocks into; once the hole is open, any that tumble
    // over it fall in.
    public class BlockCluster : MonoBehaviour
    {
        private const float DestroyBelow = -5f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Collider floor;
        [SerializeField] private Sprite contactShadow;
        [SerializeField, Range(0f, 1f)] private float shadowOpacity = 0.58f;

        [Header("Knocked about")]
        [SerializeField] private float spin = 14f;
        [Tooltip("On top of normal gravity, so the blocks feel heavy instead of floating.")]
        [SerializeField] private float extraGravity = 14f;

        [Header("Shoved by the puck (impact)")]
        [SerializeField] private float blockRadius = 0.35f;
        [SerializeField] private float shoveMinSpeed = 3f;
        [SerializeField, Range(0f, 1f)] private float forwardBias = 0.62f;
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

        private readonly List<(Rigidbody body, Collider hull)> _blocks = new List<(Rigidbody, Collider)>();
        private readonly HashSet<Rigidbody> _falling = new HashSet<Rigidbody>();
        private readonly HashSet<Rigidbody> _tinted = new HashSet<Rigidbody>();
        private Vector3 _hole;
        private bool _holeOpen;
        private float _drainFrom;

        // Every block has changed colour: the puck has touched them all.
        public bool AllHit => _tinted.Count == _blocks.Count;

        private void Awake()
        {
            foreach (var body in GetComponentsInChildren<Rigidbody>())
            {
                _blocks.Add((body, body.GetComponent<Collider>()));
                // Loose from the start, so a flying block can knock a standing one over.
                body.isKinematic = false;
                body.maxAngularVelocity = spin;
                body.gameObject.AddComponent<Contact>().Cluster = this;
            }
        }

        // Collision messages only reach the block itself, so each one carries this to report them.
        private class Contact : MonoBehaviour
        {
            public BlockCluster Cluster;
            private Rigidbody _body;
            private Collider _hull;
            private SpriteRenderer _shadow;

            private void Awake() => _body = GetComponent<Rigidbody>();

            private void Start()
            {
                _hull = GetComponent<Collider>();
                _shadow = new GameObject("Block Shadow").AddComponent<SpriteRenderer>();
                _shadow.transform.SetParent(Cluster.transform, false);
                _shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                _shadow.sprite = Cluster.contactShadow;
            }

            private void LateUpdate()
            {
                var bounds = _hull.bounds;
                var ground = Cluster.floor.bounds.max.y;
                var fade = Mathf.Clamp01(1f - Mathf.Abs(bounds.min.y - ground));
                _shadow.enabled = fade > 0f && !Cluster._falling.Contains(_body);
                if (!_shadow.enabled) return;
                _shadow.transform.position = new Vector3(bounds.center.x, ground + 0.02f, bounds.center.z);
                var size = _shadow.sprite.bounds.size;
                _shadow.transform.localScale = new Vector3((bounds.size.x + 0.65f) / size.x,
                    (bounds.size.z + 0.65f) / size.y, 1f);
                _shadow.color = new Color(0.035f, 0.11f, 0.31f, Cluster.shadowOpacity * fade);
            }

            private void OnDestroy()
            {
                if (_shadow) Destroy(_shadow.gameObject);
            }

            // Stay, not Enter: two blocks may already be leaning on each other when one of them gets hit.
            private void OnCollisionStay(Collision collision)
            {
                var other = collision.rigidbody;
                if (other != null && Cluster._tinted.Contains(other)) Cluster.Tint(_body);
            }
        }

        // White flash, then its hit colour: marks the blocks the puck has touched, directly or through another block.
        private bool Tint(Rigidbody body)
        {
            if (!_tinted.Add(body)) return false;
            var material = body.GetComponent<Renderer>().material;
            material.SetColor(BaseColor, Color.white);
            material.DOColor(hitColors[Random.Range(0, hitColors.Length)], BaseColor, colorDuration)
                .SetDelay(colorDelay).SetLink(body.gameObject);
            return true;
        }

        // From now on blocks that tumble over the hole fall in.
        public void OpenHole(Vector3 hole)
        {
            _hole = hole;
            _holeOpen = true;
            _drainFrom = Time.time + drainDelay;
        }

        // The puck is not a physics body; it kicks any block in its way aside. Returns how many it touched for the
        // first time.
        public int Shove(Vector3 puck, float radius, Vector3 velocity)
        {
            var fresh = 0;
            foreach (var (body, hull) in _blocks)
            {
                var away = body.position - puck;
                away.y = 0f;
                var reach = radius + blockRadius;
                if (away.sqrMagnitude > reach * reach) continue;
                // From its underside: a standing block's centre is higher than the puck reaches.
                if (hull.bounds.min.y - puck.y > radius) continue;
                var kick = away.normalized * Mathf.Max(velocity.magnitude * (1f - forwardBias), shoveMinSpeed)
                           + velocity * forwardBias;
                // Already on its way: don't kick it again every frame.
                if (Vector3.Dot(body.linearVelocity, kick.normalized) >= kick.magnitude * 0.5f) continue;
                body.linearVelocity = kick + Vector3.up * shoveLift;
                body.angularVelocity = Random.insideUnitSphere * spin;
                if (Tint(body)) fresh++;
            }
            return fresh;
        }

        public void Blow(Vector3 from, Vector3 direction, float turn, float strength)
        {
            _drainFrom = Time.time + gustCalm;
            var radius = Mathf.Lerp(gustRadius.x, gustRadius.y, strength);
            foreach (var (body, _) in _blocks)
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
            for (var i = _blocks.Count - 1; i >= 0; i--)
            {
                var (body, hull) = _blocks[i];
                if (body.position.y < DestroyBelow)
                {
                    _blocks.RemoveAt(i);
                    _tinted.Remove(body);
                    _falling.Remove(body);
                    Destroy(body.gameObject);
                    continue;
                }

                // Adding force wakes a body, so let the settled ones sleep.
                if (!body.IsSleeping()) body.AddForce(Vector3.down * extraGravity, ForceMode.Acceleration);
                if (!_holeOpen) continue;

                var offset = Vector3.ProjectOnPlane(body.position - _hole, Vector3.up);
                if (body.position.y < swallowHeight && offset.magnitude < swallowRadius && _falling.Add(body))
                {
                    // The ground has no real hole, so a block over the mouth simply stops touching it.
                    Physics.IgnoreCollision(hull, floor);
                    body.WakeUp();
                    body.linearVelocity = -offset * swallowPull + Vector3.up * Mathf.Min(body.linearVelocity.y, 0f);
                }

                if (Time.time >= _drainFrom && body.position.y < swallowHeight && offset.magnitude < drainRadius)
                    body.AddForce(-offset.normalized * drainForce, ForceMode.Acceleration);
            }
        }
    }
}
