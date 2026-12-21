using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // Breaks a block into shards, one starter fracture per cell, that are sucked down into the hole
    // and shrink into the dark, plus the impact VFX tinted to the block's colour.
    public class BlockShatter : MonoBehaviour
    {
        [SerializeField] private GameObject cellFracturePrefab;
        [SerializeField] private float cellHeight = 1f;

        [Header("Shards")]
        [Tooltip("The block holds still, cracked, for a moment before the pieces let go.")]
        [SerializeField] private float crackHold = 0.04f;
        [Tooltip("Time for a shard to be pulled from its place down into the hole.")]
        [SerializeField] private float suckDuration = 0.45f;
        [Tooltip("Time from the first shard being pulled in to the last. Until its turn a shard keeps drifting outward, so nothing hangs still.")]
        [SerializeField] private float suckStaggerMax = 0.3f;
        [Tooltip("Pull order: 0 = nearest to the hole's centre first, 1 = smallest shard first; in between mixes both.")]
        [SerializeField, Range(0f, 1f)] private float sizeOrderWeight = 0.6f;
        [Tooltip("Extra outward drift of the last shards, relative to burstDistance, for waiting their turn.")]
        [SerializeField] private float waitDrift = 0.6f;
        [SerializeField] private float suckDepth = 1.6f;
        [Tooltip("How far each shard is drawn toward the hole's centre on its way down (0 = straight down, 1 = to the centre).")]
        [SerializeField, Range(0f, 1f)] private float suckInward = 0.6f;
        [Tooltip("On the burst every shard is thrown out from the block's middle at once, so the cell cubes never show as separate pieces.")]
        [SerializeField] private float burstDistance = 0.3f;
        [SerializeField] private float burstLift = 0.25f;
        [SerializeField] private float burstDuration = 0.08f;
        [SerializeField, Range(0.7f, 1f)] private float burstScale = 0.87f;
        [Tooltip("How far inside the board frame the shards stay when the hole sits at the edge.")]
        [SerializeField] private float frameMargin = 0.3f;
        [SerializeField] private float suckSpinDegrees = 300f;
        // Seen from almost straight above, a fall barely moves on screen; shrinking is what reads as depth.
        [SerializeField, Range(0f, 1f)] private float shrinkStart = 0.35f;

        [Tooltip("Shiver while cracked, building up to the burst.")]
        [SerializeField] private float crackJitter = 0.05f;

        [Header("VFX on impact")]
        [SerializeField] private ParticleSystem ringVfx;

        [Header("VFX on burst (tinted to the block)")]
        [Tooltip("Square chips: a burst drawn with the block's own material, so they always match its colour.")]
        [SerializeField] private ParticleSystem chipsVfx;
        [SerializeField] private int chipsPerCell = 7;
        [SerializeField] private Vector2 chipSpeed = new Vector2(1.5f, 3.5f);
        [SerializeField, Range(0f, 1f)] private float chipBounce = 0.3f;
        [SerializeField] private ParticleSystem dustVfx;
        [SerializeField] private ParticleSystem sparkVfx;
        [Tooltip("How far the tint of dust and sparks is lifted toward white, so additive particles stay readable on the light board.")]
        [SerializeField, Range(0f, 1f)] private float tintLighten = 0.35f;
        [SerializeField] private float vfxHeight = 0.3f;

        [Header("Swallow: each shard going under the hole mouth")]
        [Tooltip("Point of the pull (0..1) at which a shard counts as swallowed.")]
        [SerializeField, Range(0f, 1f)] private float swallowAt = 0.75f;
        [Tooltip("Shortest gap between two swallow hits, so a crowd of shards reads as a rhythm, not a buzz.")]
        [SerializeField] private float swallowInterval = 0.06f;
        [SerializeField] private float swallowRingScale = 0.55f;
        [SerializeField, Range(0f, 1f)] private float swallowRingAlpha = 0.8f;

        private float _lastSwallow = -1f;
        private int _swallows;
        private static Transform[] _framePlanes;

        private Material _blockMaterial;
        private Color _tint;

        private void Awake()
        {
            _blockMaterial = GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var baseColor = _blockMaterial.HasProperty("_BaseColor") ? _blockMaterial.GetColor("_BaseColor") : Color.white;
            _tint = Color.Lerp(baseColor, Color.white, tintLighten);
        }

        // The whole block shivers as one piece while cracked; only at the burst is it swapped for shards,
        // which would otherwise show every cell as its own cube with seams between them.
        public void Play(IReadOnlyList<Vector3> cells, Vector3 holeCenter, Transform block)
        {
            var at = holeCenter + Vector3.up * vfxHeight;
            Spawn(ringVfx, at);
            block.DOShakePosition(crackHold, crackJitter, 40, 90f, false, false).SetLink(block.gameObject);

            DOVirtual.DelayedCall(crackHold, () =>
            {
                block.DOKill();
                block.gameObject.SetActive(false);
                BlockHoleSfx.Instance?.Shatter();
                BlockHoleSfx.Instance?.SuckIn();
                var bodies = new List<Rigidbody>();
                foreach (var cell in cells) SpawnShards(cell, bodies);
                SuckIn(bodies, holeCenter);
                foreach (var cell in cells) SpawnChips(cell + Vector3.up * vfxHeight);
                Tint(Spawn(dustVfx, at), 0.65f);
                Tint(Spawn(sparkVfx, at), 1f);
            }, false).SetLink(block.gameObject);
        }

        private void SpawnShards(Vector3 cell, List<Rigidbody> bodies)
        {
            var root = Instantiate(cellFracturePrefab);
            root.transform.position = cell;
            FitToCell(root.transform, cell);

            foreach (var body in root.GetComponentsInChildren<Rigidbody>())
            {
                body.GetComponent<MeshRenderer>().sharedMaterial = _blockMaterial;
                body.isKinematic = true;
                bodies.Add(body);
            }

            Destroy(root, burstDuration + suckStaggerMax + suckDuration + 0.2f);
        }

        private void SpawnChips(Vector3 at)
        {
            if (chipsVfx == null) return;
            var fx = Instantiate(chipsVfx, at, chipsVfx.transform.rotation);
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = _blockMaterial;
            var main = fx.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(chipSpeed.x, chipSpeed.y);
            main.startColor = Color.white;
            fx.emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)chipsPerCell));
            if (BlockDragInput.BoardArea.width > 0f)
            {
                // Chips bounce off the inside of the frame instead of flying out over it.
                var collision = fx.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.Planes;
                foreach (var plane in FramePlanes()) collision.AddPlane(plane);
                collision.bounce = chipBounce;
                collision.lifetimeLoss = 0f;
            }
            fx.Play(true);
            Destroy(fx.gameObject, main.duration + main.startLifetime.constantMax + 0.5f);
        }

        // One inward-facing plane per side of the board, shared by every shatter in the scene.
        private static Transform[] FramePlanes()
        {
            if (_framePlanes != null && _framePlanes[0] != null) return _framePlanes;
            var area = BlockDragInput.BoardArea;
            var inward = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            var at = new[]
            {
                new Vector3(area.xMin, 0f, area.center.y), new Vector3(area.xMax, 0f, area.center.y),
                new Vector3(area.center.x, 0f, area.yMin), new Vector3(area.center.x, 0f, area.yMax)
            };
            _framePlanes = new Transform[at.Length];
            for (var i = 0; i < at.Length; i++)
            {
                _framePlanes[i] = new GameObject("FramePlane").transform;
                _framePlanes[i].position = at[i];
                _framePlanes[i].up = inward[i];
            }
            return _framePlanes;
        }

        private void Tint(ParticleSystem fx, float alpha)
        {
            if (fx == null) return;
            var color = new Color(_tint.r, _tint.g, _tint.b, alpha);
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.startColor = color * new Color(1f, 1f, 1f, main.startColor.color.a);
            }
        }

        // Shards stay kinematic and are tweened: a suction path reads the same every time, physics would scatter them.
        private void SuckIn(List<Rigidbody> bodies, Vector3 holeCenter)
        {
            var count = bodies.Count;
            var sizes = new float[count];
            var distances = new float[count];
            for (var i = 0; i < count; i++)
            {
                sizes[i] = bodies[i].GetComponent<Renderer>().bounds.size.sqrMagnitude;
                distances[i] = Flat(bodies[i].transform.position - holeCenter).magnitude;
            }
            var sizeRank = Ranks(sizes);
            var distanceRank = Ranks(distances);

            for (var i = 0; i < count; i++)
            {
                var body = bodies[i];
                var shard = body.transform;
                // Small and near pieces are pulled first, big and far ones last.
                var order = Mathf.Lerp(distanceRank[i], sizeRank[i], sizeOrderWeight);
                var delay = suckStaggerMax * order;
                var start = shard.position;
                var centre = new Vector3(holeCenter.x, start.y, holeCenter.z);
                var outward = Flat(start - holeCenter);
                var burst = start + (outward.normalized + Random.insideUnitSphere * 0.5f) * (burstDistance * Random.Range(0.6f, 1f) * (1f + waitDrift * order))
                            + Vector3.up * (burstLift * Random.Range(0.5f, 1f));
                burst.y = Mathf.Max(burst.y, start.y);
                var area = BlockDragInput.BoardArea;
                if (area.width > 0f)
                {
                    burst.x = Mathf.Clamp(burst.x, area.xMin + frameMargin, area.xMax - frameMargin);
                    burst.z = Mathf.Clamp(burst.z, area.yMin + frameMargin, area.yMax - frameMargin);
                }
                var end = Vector3.Lerp(burst, new Vector3(centre.x, burst.y, centre.z), suckInward) + Vector3.down * suckDepth;
                var drift = burstDuration + delay;

                var sequence = DOTween.Sequence().SetLink(shard.gameObject)
                    // Burst: all at once, out from the middle, easing off until this shard's turn comes.
                    .Append(shard.DOMove(burst, drift).SetEase(Ease.OutCubic))
                    .Join(shard.DORotate(Random.onUnitSphere * suckSpinDegrees * 0.3f, drift, RotateMode.LocalAxisAdd))
                    .Join(shard.DOScale(shard.localScale * burstScale, burstDuration).SetEase(Ease.OutQuad))
                    // Pull: yanked down into the hole.
                    .Append(shard.DOMove(end, suckDuration).SetEase(Ease.InQuad))
                    .Join(shard.DORotate(Random.onUnitSphere * suckSpinDegrees, suckDuration, RotateMode.LocalAxisAdd).SetEase(Ease.InQuad))
                    .Insert(drift + suckDuration * shrinkStart, shard.DOScale(0f, suckDuration * (1f - shrinkStart)).SetEase(Ease.InQuad))
                    .InsertCallback(drift + suckDuration * swallowAt, () => Swallow(holeCenter));
                // Already a little way into the burst on the first rendered frame, so the intact cell cubes never show.
                sequence.Goto(burstDuration * 0.35f, true);
            }
        }

        // The fracture asset has its own size and offset; stretch it so it fills exactly one block cell.
        private void FitToCell(Transform root, Vector3 cell)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            var scale = new Vector3(1f / bounds.size.x, cellHeight / bounds.size.y, 1f / bounds.size.z);
            root.localScale = Vector3.Scale(root.localScale, scale);
            var bottomCenter = Vector3.Scale(bounds.center - root.position, scale) - Vector3.up * (cellHeight * 0.5f);
            root.position = cell - bottomCenter;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Each value's place in ascending order, 0 for the smallest to 1 for the largest.
        private static float[] Ranks(float[] values)
        {
            var order = new int[values.Length];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(order, (a, b) => values[a].CompareTo(values[b]));
            var ranks = new float[values.Length];
            var last = Mathf.Max(1, values.Length - 1);
            for (var i = 0; i < order.Length; i++) ranks[order[i]] = (float)i / last;
            return ranks;
        }

        // A small tinted ring pulse and a gulp at the hole mouth: the pieces visibly go in, one after another.
        private void Swallow(Vector3 holeCenter)
        {
            if (Time.time - _lastSwallow < swallowInterval) return;
            _lastSwallow = Time.time;
            var ring = Spawn(ringVfx, holeCenter + Vector3.up * vfxHeight);
            if (ring != null) ring.transform.localScale *= swallowRingScale;
            Tint(ring, swallowRingAlpha);
            BlockHoleSfx.Instance?.Swallow(_swallows++);
        }

        private static ParticleSystem Spawn(ParticleSystem prefab, Vector3 at)
        {
            if (prefab == null) return null;
            var fx = Instantiate(prefab, at, prefab.transform.rotation);
            fx.Play(true);
            Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax + 0.5f);
            return fx;
        }
    }
}
