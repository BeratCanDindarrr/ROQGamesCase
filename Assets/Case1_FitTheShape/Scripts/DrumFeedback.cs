using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.FitTheShape
{
    // Impact and follow-through on the drum when a shape seats: burst at the hole, then a wave runs out of the hit
    // cube over the drum, each cube swelling out from the drum axis a little later and weaker than the last.
    public class DrumFeedback : MonoBehaviour
    {
        private const string ColumnTag = "_c";
        private const string RowTag = "_r";

        [SerializeField] private Transform drum;

        [Header("Burst (impact)")]
        [SerializeField, Range(0f, 0.08f)] private float seatStop = 0.045f;
        [SerializeField] private ParticleSystem flash;
        [SerializeField] private ParticleSystem sparkles;
        [Tooltip("How far the shape's colour is pulled toward white in the burst.")]
        [SerializeField, Range(0f, 1f)] private float tintLighten = 0.35f;
        [SerializeField, Range(0f, 1f)] private float flashOpacity = 0.38f;
        [SerializeField, Range(0f, 1f)] private float sparkleOpacity = 0.62f;
        [SerializeField] private float effectLifetime = 2f;

        [Header("Swell per cube (follow-through)")]
        [SerializeField] private float popScale = 0.18f;
        [Tooltip("How far the hit cube moves out from the drum axis at the pop's peak.")]
        [SerializeField] private float popDistance = 0.2f;
        [Tooltip("Keep it only a few wave steps long, or the rings overlap and the wave reads as one pulse.")]
        [SerializeField] private float popDuration = 0.34f;
        [SerializeField] private float popElasticity = 0.5f;

        [Header("Wave (follow-through)")]
        [Tooltip("Delay per cube of distance from the hit cube: how fast the wave runs over the drum.")]
        [SerializeField] private float waveStep = 0.1f;
        [Tooltip("Each ring further from the hit cube swells this much weaker than the previous one.")]
        [SerializeField, Range(0f, 1f)] private float waveFalloff = 0.72f;
        [Tooltip("How much the hit cube itself is pressed in, relative to the swell (it shrinks instead of growing).")]
        [SerializeField] private float hitPress = 0.6f;
        [Tooltip("Cubes further than this (in cubes) from the hit cube stay still.")]
        [SerializeField] private float waveReach = 4f;

        private readonly List<(Transform cube, int column, int row)> _cubes = new List<(Transform, int, int)>();
        private int _rowCount;
        private readonly Dictionary<Transform, Vector3> _restScale = new Dictionary<Transform, Vector3>();

        private void Awake()
        {
            foreach (Transform segment in drum)
            {
                var column = IndexOf(segment, ColumnTag);
                var row = IndexOf(segment, RowTag);
                if (column < 0 || row < 0) continue;
                _cubes.Add((segment, column, row));
                _rowCount = Mathf.Max(_rowCount, row + 1);
            }
            CaptureRest();
        }

        // The rest sizes move along the drum when it turns to the next row.
        public void CaptureRest()
        {
            foreach (var (cube, _, _) in _cubes) _restScale[cube] = cube.localScale;
        }

        public void Play(Transform segment, Transform shape)
        {
            if (seatStop > 0f) RoqCase.Common.HitStop.Play(seatStop);
            var anchor = segment.Find("VfxAnchor") ?? segment;
            var tint = shape.GetComponent<Renderer>().sharedMaterial.color;
            Spawn(flash, anchor, tint, flashOpacity);
            Spawn(sparkles, anchor, tint, sparkleOpacity);

            // A ring wave out of the hit cube: across columns and around the drum's rows at once.
            var hitColumn = IndexOf(segment, ColumnTag);
            var hitRow = IndexOf(segment, RowTag);
            foreach (var (cube, column, row) in _cubes)
            {
                var columns = column - hitColumn;
                var rows = Mathf.Abs(row - hitRow);
                rows = Mathf.Min(rows, _rowCount - rows);
                var distance = Mathf.Sqrt(columns * columns + rows * rows);
                if (distance > waveReach) continue;
                // The hit cube is pressed in by the impact; the swell starts at the first ring and fades outward.
                var strength = distance < 0.5f ? -hitPress : Mathf.Pow(waveFalloff, distance - 1f);
                Pop(cube, strength, distance * waveStep);
            }
        }

        private void Pop(Transform cube, float strength, float delay)
        {
            // Out from the drum axis (local X), so the ring swells instead of the cubes sliding.
            var outward = cube.localRotation * Vector3.up;
            // Insert at the delay: SetDelay on a Sequence only prepends an interval, and Join ignores it (all start at 0).
            DOTween.Sequence().SetLink(cube.gameObject).SetTarget(cube)
                .Insert(delay, AdditivePunch(d => cube.localPosition += d, outward * popDistance * strength))
                .Insert(delay, AdditivePunch(d => cube.localScale += d, FaceOnly(_restScale[cube]) * popScale * strength));
        }

        // Applies the punch as deltas so waves from shapes seated close together stack on a cube instead of
        // killing each other; each punch ends back at zero, so the cube settles at rest once all waves pass.
        private Tween AdditivePunch(System.Action<Vector3> applyDelta, Vector3 punch)
        {
            var current = Vector3.zero;
            return DOTween.Punch(() => current, v => { applyDelta(v - current); current = v; },
                punch, popDuration, 1, popElasticity);
        }

        // The cube's pivot sits on the drum axis: growing its height would shove the face at the camera, where it
        // barely shows. Growing only across the face (local X and Z) makes it swell in place on screen.
        private static Vector3 FaceOnly(Vector3 scale) => new Vector3(scale.x, 0f, scale.z);

        private void Spawn(ParticleSystem prefab, Transform anchor, Color tint, float opacity)
        {
            if (prefab == null || opacity <= 0f) return;
            var effect = Instantiate(prefab, anchor.position, anchor.rotation);
            var main = effect.main;
            var edge = Color.Lerp(tint, Color.white, tintLighten);
            var core = Color.Lerp(edge, Color.white, 0.55f);
            edge.a = core.a = opacity;
            main.startColor = new ParticleSystem.MinMaxGradient(core, edge);
            effect.Play(true);
            Destroy(effect.gameObject, effectLifetime);
        }

        // Segment names carry their grid cell: Segment_c<column>_r<row>.
        private static int IndexOf(Transform segment, string tag)
        {
            var name = segment.name;
            var start = name.IndexOf(tag);
            if (start < 0) return -1;
            start += tag.Length;
            var end = name.IndexOf('_', start);
            return int.TryParse(name.Substring(start, (end < 0 ? name.Length : end) - start), out var column) ? column : -1;
        }
    }
}
