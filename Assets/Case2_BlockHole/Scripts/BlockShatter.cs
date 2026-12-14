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
        [Tooltip("Shards near the hole's centre go first and the wave runs out to the far end, so the whole block collapses as one.")]
        [SerializeField] private float suckStaggerMax = 0.03f;
        [SerializeField] private float suckDepth = 1.6f;
        [Tooltip("How far each shard is drawn toward the hole's centre on its way down (0 = straight down, 1 = to the centre).")]
        [SerializeField, Range(0f, 1f)] private float suckInward = 0.6f;
        [Tooltip("On the burst every shard is thrown out from the block's middle at once, so the cell cubes never show as separate pieces.")]
        [SerializeField] private float burstDistance = 0.3f;
        [SerializeField] private float burstLift = 0.25f;
        [SerializeField] private float burstDuration = 0.08f;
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
        [SerializeField] private ParticleSystem dustVfx;
        [SerializeField] private ParticleSystem sparkVfx;
        [Tooltip("How far the tint of dust and sparks is lifted toward white, so additive particles stay readable on the light board.")]
        [SerializeField, Range(0f, 1f)] private float tintLighten = 0.35f;
        [SerializeField] private float vfxHeight = 0.3f;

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
                var bodies = new List<Rigidbody>();
                foreach (var cell in cells) bodies.AddRange(SpawnShards(cell).GetComponentsInChildren<Rigidbody>());
                SuckIn(bodies, holeCenter);
                foreach (var cell in cells) SpawnChips(cell + Vector3.up * vfxHeight);
                Tint(Spawn(dustVfx, at), 0.65f);
                Tint(Spawn(sparkVfx, at), 1f);
            });
        }

        private GameObject SpawnShards(Vector3 cell)
        {
            var root = Instantiate(cellFracturePrefab);
            root.transform.position = cell;
            FitToCell(root.transform, cell);

            foreach (var body in root.GetComponentsInChildren<Rigidbody>())
            {
                body.GetComponent<MeshRenderer>().sharedMaterial = _blockMaterial;
                body.isKinematic = true;
            }

            Destroy(root, burstDuration + suckStaggerMax + suckDuration + 0.2f);
            return root;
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
            fx.Play(true);
            Destroy(fx.gameObject, main.duration + main.startLifetime.constantMax + 0.5f);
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
            var farthest = 0.01f;
            foreach (var body in bodies) farthest = Mathf.Max(farthest, Flat(body.transform.position - holeCenter).magnitude);
            foreach (var body in bodies)
            {
                var shard = body.transform;
                var start = shard.position;
                var centre = new Vector3(holeCenter.x, start.y, holeCenter.z);
                var outward = Flat(start - holeCenter);
                var burst = start + (outward.normalized + Random.insideUnitSphere * 0.5f) * (burstDistance * Random.Range(0.6f, 1f))
                            + Vector3.up * (burstLift * Random.Range(0.5f, 1f));
                burst.y = Mathf.Max(burst.y, start.y);
                var end = Vector3.Lerp(burst, new Vector3(centre.x, burst.y, centre.z), suckInward) + Vector3.down * suckDepth;
                var wave = outward.magnitude / farthest;
                var delay = suckStaggerMax * Mathf.Clamp01(wave * 0.8f + Random.Range(0f, 0.2f));

                var sequence = DOTween.Sequence().SetLink(shard.gameObject)
                    // Burst: all at once, out from the middle, tumbling.
                    .Append(shard.DOMove(burst, burstDuration).SetEase(Ease.OutQuad))
                    .Join(shard.DORotate(Random.onUnitSphere * suckSpinDegrees * 0.3f, burstDuration, RotateMode.LocalAxisAdd))
                    // Pull: middle first, the wave running out to the far end, yanked down into the hole.
                    .AppendInterval(delay)
                    .Append(shard.DOMove(end, suckDuration).SetEase(Ease.InQuad))
                    .Join(shard.DORotate(Random.onUnitSphere * suckSpinDegrees, suckDuration, RotateMode.LocalAxisAdd).SetEase(Ease.InQuad))
                    .Insert(burstDuration + delay + suckDuration * shrinkStart, shard.DOScale(0f, suckDuration * (1f - shrinkStart)).SetEase(Ease.InQuad));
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
