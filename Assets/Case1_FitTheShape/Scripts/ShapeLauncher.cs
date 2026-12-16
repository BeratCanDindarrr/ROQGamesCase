using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoqCase.FitTheShape
{
    // Tap a shape on the deck: it pops toward the viewer like a cartoon, flies straight to its hole on the drum spinning into
    // line, stops right above it, slides straight in like a snug fit while the hole gives a little, then the hole closes.
    // Shapes and holes are paired by mesh name (Star ↔ Star-Hole) and material.
    public class ShapeLauncher : MonoBehaviour
    {
        private const string HoleSuffix = "-Hole";

        [SerializeField] private Transform deck;
        [SerializeField] private Transform drum;
        [SerializeField] private DrumFeedback feedback;

        [Header("Jelly squash before the jump (anticipation)")]
        [Tooltip("Squashed size relative to rest: x = width (both ways across), y = height. Keep x·x·y ≈ 1.")]
        [SerializeField] private Vector2 squash = new Vector2(1.2f, 0.7f);
        [SerializeField] private float squashDuration = 0.16f;
        [Tooltip("Hold at full squash, so the crouch reads before the jump.")]
        [SerializeField] private float squashHold = 0.07f;

        [Header("Trampoline (model units of SM_Trampoline)")]
        [Tooltip("How far the top plate sinks under the shape during the crouch; past ~0.075 the plate meets the axles.")]
        [SerializeField] private float trampolineCompress = 0.07f;
        [Tooltip("How far the top plate shoots up when it throws the shape.")]
        [SerializeField] private float trampolineLaunchLift = 0.32f;
        [SerializeField] private float trampolineLaunchDuration = 0.13f;

        [Header("Jelly stretch off the plate")]
        [Tooltip("Size as the plate lets go of it, fully stretched by the push: x = width, y = height. Keep x·x·y ≈ 1.")]
        [SerializeField] private Vector2 stretch = new Vector2(0.82f, 1.45f);
        [Tooltip("Part of the flight time over which the stretch wobbles back to rest.")]
        [SerializeField, Range(0.1f, 0.9f)] private float relaxBy = 0.4f;
        [Tooltip("Half-swings of that wobble: 1.5 overshoots once into a small squash before settling.")]
        [SerializeField] private float relaxWobble = 1.5f;

        [Header("Flight (action)")]
        [SerializeField] private float flightDuration = 0.72f;
        [SerializeField] private Ease flightEase = Ease.OutQuad;
        [Tooltip("How far the path bows toward the camera (straight on screen, it just grows), so it clears the front of the drum.")]
        [SerializeField] private float flightLift = 4f;
        [Tooltip("Part of the flight by which it has shrunk to the hole's size, so it reads as fitting before it arrives.")]
        [SerializeField, Range(0.1f, 1f)] private float fitBy = 0.85f;
        [Tooltip("Part of the flight by which the spin has finished and it is lined up with the hole.")]
        [SerializeField, Range(0.1f, 1f)] private float spinBy = 1f;
        [Tooltip("Whole turns around its own axis during the flight, ending lined up with the hole.")]
        [SerializeField] private int spinTurns = 1;
        [Tooltip("Height over the hole where the shape stops before sliding in.")]
        [SerializeField] private float hoverHeight = 1.1f;
        [SerializeField] private float hoverHold = 0.06f;
        [Tooltip("Size while hovering, relative to the seated size: the camera looks almost straight down the hole, so the slide-in reads by shrinking into it.")]
        [SerializeField] private float hoverScale = 1.12f;

        [Header("Slide in (impact)")]
        [SerializeField] private float slideDuration = 0.13f;
        [SerializeField] private Ease slideEase = Ease.InCubic;
        [Tooltip("Size seated in the hole, relative to the deck size; reached during the flight so it already fits.")]
        [SerializeField] private float seatScale = 0.87f;
        [Tooltip("How deep the shape slides under the hole, along the face normal: deep enough that the cap closes over it.")]
        [SerializeField] private float seatDepth = 0.3f;
        [Tooltip("The hole's local height after it gives under the shape; it waits raised (about 1.53) and sinks with the slide.")]
        [SerializeField] private float holeSunkY = 1.483f;

        [Header("Close (settle)")]
        [SerializeField] private float closeDelay = 0.1f;
        [SerializeField] private float closeDuration = 0.2f;

        private readonly Dictionary<Transform, Transform> _targets = new Dictionary<Transform, Transform>();
        private readonly Dictionary<Transform, Trampoline> _trampolines = new Dictionary<Transform, Trampoline>();
        private Camera _camera;

        private void Awake()
        {
            _camera = Camera.main;
            var trampolines = deck.GetComponentsInChildren<Trampoline>();
            foreach (Transform shape in deck)
            {
                if (!shape.name.StartsWith("Shape_")) continue;
                var hole = FindHole(shape);
                if (hole == null)
                {
                    Debug.LogWarning($"[ShapeLauncher] No open hole matches {shape.name}.", shape);
                    continue;
                }
                _targets[shape] = hole;
                var under = FindTrampolineUnder(shape, trampolines);
                if (under != null) _trampolines[shape] = under;
                else Debug.LogWarning($"[ShapeLauncher] No trampoline under {shape.name}.", shape);
                // The deck shapes come without colliders; the tap ray needs one.
                if (shape.GetComponent<Collider>() == null) shape.gameObject.AddComponent<BoxCollider>();
            }
        }

        private static Trampoline FindTrampolineUnder(Transform shape, Trampoline[] trampolines)
        {
            Trampoline best = null;
            var bestDistance = float.MaxValue;
            foreach (var trampoline in trampolines)
            {
                var distance = Mathf.Abs(trampoline.transform.position.x - shape.position.x);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = trampoline;
            }
            return best;
        }

        private Transform FindHole(Transform shape)
        {
            var mesh = shape.GetComponent<MeshFilter>().sharedMesh.name;
            var colour = shape.GetComponent<Renderer>().sharedMaterial.name;
            foreach (Transform segment in drum)
            {
                var hole = segment.Find("Hole");
                if (hole == null) continue;
                var holeMesh = hole.GetComponent<MeshFilter>().sharedMesh;
                if (holeMesh == null || holeMesh.name != mesh + HoleSuffix) continue;
                if (segment.GetComponent<Renderer>().sharedMaterial.name != colour) continue;
                return hole;
            }
            return null;
        }

        private void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            var ray = _camera.ScreenPointToRay(pointer.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 500f)) return;
            if (_targets.TryGetValue(hit.transform, out var hole)) Launch(hit.transform, hole);
        }

        public void Launch(Transform shape, Transform hole)
        {
            _targets.Remove(shape);
            shape.GetComponent<Collider>().enabled = false;
            shape.DOKill();

            var segment = hole.parent;
            var normal = segment.up;
            var rest = shape.localScale;
            var start = shape.position;
            _trampolines.TryGetValue(shape, out var trampoline);
            var startRot = shape.rotation;
            var seatRot = hole.rotation;
            var sunkHole = new Vector3(hole.localPosition.x, holeSunkY, hole.localPosition.z);
            var seat = segment.TransformPoint(sunkHole) - normal * seatDepth;
            var over = seat + normal * hoverHeight;
            var control = Vector3.Lerp(start, over, 0.5f) - _camera.transform.forward * flightLift;
            var fit = rest * seatScale;

            var sequence = DOTween.Sequence().SetLink(shape.gameObject);
            var squashed = Shape(rest, squash);
            var stretched = Shape(rest, stretch);
            var hovering = fit * hoverScale;
            // Anticipation: a jelly crouch, riding the trampoline's top plate down, held a beat.
            sequence.Append(shape.DOScale(squashed, squashDuration).SetEase(Ease.OutQuad));
            if (trampoline != null)
            {
                var topRest = trampoline.Top.position;
                sequence.Join(trampoline.DOLift(-trampolineCompress, squashDuration, Ease.OutQuad)
                    .OnUpdate(() => shape.position = start + (trampoline.Top.position - topRest)));
            }
            sequence.AppendInterval(squashHold);
            // Action, push: the trampoline snaps open and the shape rides the plate up, squash turning into stretch.
            // The plate's spring-back (follow-through) runs on its own so its long settle does not hold back the shape.
            var pushFrom = start;
            var plateFrom = Vector3.zero;
            sequence.AppendCallback(() =>
            {
                pushFrom = shape.position;
                if (trampoline == null) return;
                plateFrom = trampoline.Top.position;
                DOTween.Sequence().SetLink(trampoline.gameObject)
                    .Append(trampoline.DOLift(trampolineLaunchLift, trampolineLaunchDuration, Ease.OutQuad))
                    .Append(trampoline.DOSpringToRest(trampolineLaunchLift));
            });
            sequence.Append(DOVirtual.Float(0f, 1f, trampolineLaunchDuration, t =>
            {
                if (trampoline != null) shape.position = pushFrom + (trampoline.Top.position - plateFrom);
                shape.localScale = Vector3.LerpUnclamped(squashed, stretched, t);
            }).SetEase(Ease.OutQuad));
            // Action, flight: let go at full stretch, straight to the hole spinning into line, wobbling back to rest
            // and shrinking to the hole's size on the way.
            var launchFrom = start;
            sequence.AppendCallback(() => launchFrom = shape.position);
            sequence.Append(DOVirtual.Float(0f, 1f, flightDuration, t =>
            {
                var travel = DOVirtual.EasedValue(0f, 1f, t, flightEase);
                shape.position = Bezier(launchFrom, control, over, travel);
                shape.localScale = JellyScale(t, travel, rest, stretched, hovering);
                var spin = Mathf.Clamp01(travel / spinBy);
                shape.rotation = Quaternion.Slerp(startRot, seatRot, spin) * Quaternion.AngleAxis(360f * spinTurns * spin, Vector3.up);
            }).SetEase(Ease.Linear));
            // Stop right above the hole.
            sequence.AppendInterval(hoverHold);
            // Impact: slide straight in, the hole giving a little under it.
            sequence.Append(shape.DOMove(seat, slideDuration).SetEase(slideEase));
            sequence.Join(shape.DOScale(fit, slideDuration).SetEase(slideEase));
            sequence.Join(hole.DOLocalMoveY(holeSunkY, slideDuration).SetEase(slideEase).SetLink(hole.gameObject));
            sequence.AppendCallback(() =>
            {
                // Seated for good: ride along with the drum's wave.
                shape.SetParent(segment, true);
                feedback.Play(segment, shape);
            });
            // Settle: the hole closes over the seated shape.
            sequence.AppendInterval(closeDelay);
            sequence.AppendCallback(() => CloseHole(segment, hole, shape));
        }

        // The cap grows over the seated shape; once it is shut, the shape and the hole under it are switched off.
        private void CloseHole(Transform segment, Transform hole, Transform shape)
        {
            var cap = segment.Find("Hole-Cap");
            if (cap == null) return;
            cap.localPosition = hole.localPosition;
            cap.localRotation = hole.localRotation;
            cap.GetComponent<Renderer>().sharedMaterial = segment.GetComponent<Renderer>().sharedMaterial;
            var full = hole.localScale;
            cap.localScale = new Vector3(0f, full.y, 0f);
            cap.gameObject.SetActive(true);
            cap.DOScale(full, closeDuration).SetEase(Ease.OutBack).SetLink(cap.gameObject).OnComplete(() =>
            {
                shape.gameObject.SetActive(false);
                hole.gameObject.SetActive(false);
            });
        }

        // Base size goes rest -> hole size by fitBy (along the eased travel); on top, the launch stretch wobbles out
        // over relaxBy of real time, so the wobble is not crushed into the fast start of the eased flight.
        private Vector3 JellyScale(float time, float travel, Vector3 rest, Vector3 stretched, Vector3 hovering)
        {
            var size = Vector3.Lerp(rest, hovering, Mathf.SmoothStep(0f, 1f, travel / fitBy));
            if (time >= relaxBy) return size;
            var x = time / relaxBy;
            var wobble = Mathf.Cos(Mathf.PI * relaxWobble * x) * (1f - x) * (1f - x);
            return size + (stretched - rest) * wobble;
        }

        // Local y is the shape's height; x and z are its width.
        private static Vector3 Shape(Vector3 rest, Vector2 size) => new Vector3(rest.x * size.x, rest.y * size.y, rest.z * size.x);

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            var u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

    }
}
