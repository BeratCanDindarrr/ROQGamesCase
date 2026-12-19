using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoqCase.FitTheShape
{
    // Tap a front shape of the queue. If the drum's front row has a hole for it, it jumps straight from the queue: it
    // flies to the hole spinning into line, stops right above it, slides straight in like a snug fit, then the hole
    // closes. If not, it hops onto a free trampoline with a half front flip and waits there until the drum turns to a
    // row it fits; the trampoline then throws it the same way.
    public class ShapeLauncher : MonoBehaviour
    {
        private const int NoTrampoline = -1;

        [SerializeField] private Transform deck;
        [SerializeField] private ShapeQueue queue;
        [SerializeField] private DrumRows rows;
        [SerializeField] private DrumFeedback feedback;

        [Header("Hop onto a trampoline")]
        [Tooltip("Squash in the queue right before the hop.")]
        [SerializeField] private float hopCrouchDuration = 0.09f;
        [SerializeField] private float hopDuration = 0.46f;
        [SerializeField] private float hopHeight = 1.6f;
        [Tooltip("Part of the hop the base leaves after the top: more stretches and leans it more; 0 moves it as a rigid block.")]
        [SerializeField, Range(0f, 0.9f)] private float slinkySpread = 0.12f;
        [Tooltip("Where a shape rests, from the trampoline's pivot.")]
        [SerializeField] private Vector3 restOffset = new Vector3(0f, 0.54f, 0.09f);
        [Tooltip("Time for the jelly to settle when the shape stays on the trampoline.")]
        [SerializeField] private float settleDuration = 0.7f;
        [Tooltip("Delay between waiting shapes when a new row lets several of them jump.")]
        [SerializeField] private float waitingStagger = 0.18f;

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
        [SerializeField] private float flightDuration = 0.58f;
        [SerializeField] private Ease flightEase = Ease.OutSine;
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

        [Header("Trail (travel)")]
        [Tooltip("Drops fading ghosts along the way; it gets the shape's own mesh and colour.")]
        [SerializeField] private ParticleSystem trailPrefab;
        [Tooltip("Ghost size relative to the shape at rest.")]
        [SerializeField] private float trailScale = 1f;

        [Header("Spin lines (travel)")]
        [Tooltip("Cartoon speed arcs around the shape, so the spin reads even on a round one. They take its colour.")]
        [SerializeField] private LineRenderer spinStreakPrefab;
        [SerializeField] private int spinStreaks = 3;
        [Tooltip("Distance from the shape's axis, relative to its half width.")]
        [SerializeField] private float spinStreakRadius = 1.35f;
        [Tooltip("How much of the circle each arc covers, in degrees; it tapers toward its tail.")]
        [SerializeField, Range(10f, 180f)] private float spinStreakArc = 95f;
        [Tooltip("Extra turns the arcs make around the shape during the flight, on top of the shape's own spin.")]
        [SerializeField] private float spinStreakExtraTurns = 0.75f;
        [Tooltip("How far the arc colour is pulled toward white, so it stands off the shape.")]
        [SerializeField, Range(0f, 1f)] private float spinStreakLighten = 0.6f;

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

        private readonly List<Trampoline> _trampolines = new List<Trampoline>();
        // Which shape has claimed each trampoline (same index), from the tap until it is thrown off.
        private Transform[] _occupants;
        private readonly HashSet<Transform> _waiting = new HashSet<Transform>();
        private Camera _camera;

        private void Awake()
        {
            _camera = Camera.main;
            _trampolines.AddRange(deck.GetComponentsInChildren<Trampoline>());
            _trampolines.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            _occupants = new Transform[_trampolines.Count];
        }

        private void OnEnable() => rows.RowReady += LaunchWaiting;

        private void OnDisable() => rows.RowReady -= LaunchWaiting;

        private void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            var ray = _camera.ScreenPointToRay(pointer.position.ReadValue());
            if (Physics.Raycast(ray, out var hit, 500f)) Tap(hit.transform);
        }

        public void Tap(Transform shape)
        {
            if (!queue.IsFront(shape)) return;
            // Still stepping forward: let it reach its place first, fast, and take the tap then.
            if (queue.Hurry(shape, () => Tap(shape))) return;
            var hole = rows.TakeHole(shape);
            var free = hole != null ? NoTrampoline : System.Array.FindIndex(_occupants, o => o == null);
            if (hole == null && free < 0) return;
            if (free >= 0) _occupants[free] = shape;
            var rest = queue.Take(shape);
            shape.GetComponent<Collider>().enabled = false;
            FitTheShapeSfx.Instance?.Hop();
            AddTrail(shape, rest);
            if (hole == null)
            {
                Hop(shape, free, rest);
                return;
            }
            shape.SetParent(transform, true);
            foreach (Transform child in shape) child.gameObject.SetActive(true);
            Launch(shape, NoTrampoline, hole, 0, rest);
        }

        // Travel: the trail emits per distance moved, so it runs through the hop and the flight and rests while the
        // shape waits on a trampoline.
        private void AddTrail(Transform shape, Vector3 rest)
        {
            var trail = Instantiate(trailPrefab, shape);
            trail.GetComponent<ParticleSystemRenderer>().mesh = shape.GetComponent<MeshFilter>().sharedMesh;
            var main = trail.main;
            main.startColor = shape.GetComponent<Renderer>().sharedMaterial.color;
            main.startSizeXMultiplier = rest.x * trailScale;
            main.startSizeYMultiplier = rest.y * trailScale;
            main.startSizeZMultiplier = rest.z * trailScale;
        }

        // Anticipation: a quick crouch. Action: it tips over onto the trampoline like a slinky toy.
        private void Hop(Transform shape, int index, Vector3 rest)
        {
            shape.SetParent(transform, true);
            DOTween.Sequence().SetLink(shape.gameObject)
                .Append(shape.DOScale(Shape(shape.localScale, squash), hopCrouchDuration).SetEase(Ease.OutQuad))
                .Append(Slinky.Hop(shape, () => RestPosition(index), rest, hopHeight, hopDuration, slinkySpread, true))
                .OnComplete(() => Land(shape, index));
        }

        private void Land(Transform shape, int index)
        {
            // The contact shadow is off until now: in the flip it would sit on top of the shape.
            foreach (Transform child in shape) child.gameObject.SetActive(true);
            var hole = rows.TakeHole(shape);
            if (hole != null) Launch(shape, index, hole);
            else Settle(shape, index);
        }

        // No hole for it: the landing squashes it into the plate, then both wobble to rest together.
        private void Settle(Transform shape, int index)
        {
            _waiting.Add(shape);
            FitTheShapeSfx.Instance?.Park();
            var trampoline = _trampolines[index];
            var rest = shape.localScale;
            DOTween.Kill(trampoline);
            DOTween.Sequence().SetLink(trampoline.gameObject).SetTarget(trampoline)
                .Append(trampoline.DOLift(-trampolineCompress, squashDuration, Ease.OutQuad))
                .Append(trampoline.DOSpringToRest(-trampolineCompress))
                .OnUpdate(() => shape.position = RestPosition(index));
            DOTween.Sequence().SetLink(shape.gameObject).SetTarget(shape)
                .Append(shape.DOScale(Shape(rest, squash), squashDuration).SetEase(Ease.OutQuad))
                .Append(shape.DOScale(rest, settleDuration).SetEase(Ease.OutElastic));
        }

        // A new row is up: the waiting shapes that fit it jump one after another, left to right.
        private void LaunchWaiting()
        {
            var launched = 0;
            for (var i = 0; i < _occupants.Length; i++)
            {
                var shape = _occupants[i];
                if (shape == null || !_waiting.Contains(shape)) continue;
                var hole = rows.TakeHole(shape);
                if (hole == null) continue;
                _waiting.Remove(shape);
                var index = i;
                var order = launched;
                DOVirtual.DelayedCall(order * waitingStagger, () => Launch(shape, index, hole, order), false).SetLink(shape.gameObject);
                launched++;
            }
        }

        private Vector3 RestPosition(int index) =>
            _trampolines[index].transform.position + restOffset + _trampolines[index].TopOffset;

        // index: the trampoline that throws it, or NoTrampoline when it jumps from where it stands in the queue.
        // order: how many waiting shapes jumped right before this one.
        // restSize: its size at rest on a trampoline, when it is not standing on one; in the queue it is drawn larger.
        private void Launch(Transform shape, int index, Transform hole, int order = 0, Vector3? restSize = null)
        {
            var trampoline = index == NoTrampoline ? null : _trampolines[index];
            // Finish a landing wobble that is still running, so the jump starts from the true size.
            shape.DOKill(true);
            if (trampoline != null) DOTween.Kill(trampoline);

            var segment = hole.parent;
            var normal = segment.up;
            var rest = restSize ?? shape.localScale;
            var start = trampoline != null ? RestPosition(index) : shape.position;
            var startRot = shape.rotation;
            var seatRot = hole.rotation;
            var sunkHole = new Vector3(hole.localPosition.x, holeSunkY, hole.localPosition.z);
            var seat = segment.TransformPoint(sunkHole) - normal * seatDepth;
            var over = seat + normal * hoverHeight;
            var control = Vector3.Lerp(start, over, 0.5f) - _camera.transform.forward * flightLift;
            var fit = rest * seatScale;

            var sequence = DOTween.Sequence().SetLink(shape.gameObject);
            var squashed = Shape(shape.localScale, squash);
            var stretched = Shape(rest, stretch);
            var hovering = fit * hoverScale;
            if (trampoline != null)
            {
                // Anticipation: a jelly crouch, riding the trampoline's top plate down, held a beat.
                sequence.Append(shape.DOScale(squashed, squashDuration).SetEase(Ease.OutQuad));
                sequence.Join(trampoline.DOLift(-trampolineCompress, squashDuration, Ease.OutQuad)
                    .OnUpdate(() => shape.position = RestPosition(index)));
                sequence.AppendInterval(squashHold);
            }
            else
            {
                // From the queue: the same quick crouch as the hop onto a trampoline, and off with no hold.
                sequence.Append(shape.DOScale(squashed, hopCrouchDuration).SetEase(Ease.OutQuad));
            }
            // Action: the trampoline snaps open and the shape leaves it in the same frame, so the push flows straight
            // into the flight with no stop at the top. The plate's spring-back (follow-through) runs on its own.
            var launchFrom = start;
            sequence.AppendCallback(() =>
            {
                launchFrom = shape.position;
                AddSpinStreaks(shape);
                if (trampoline == null) return;
                _occupants[index] = null;
                FitTheShapeSfx.Instance?.Boing(order);
                DOTween.Sequence().SetLink(trampoline.gameObject).SetTarget(trampoline)
                    .Append(trampoline.DOLift(trampolineLaunchLift, trampolineLaunchDuration, Ease.OutQuad))
                    .Append(trampoline.DOSpringToRest(trampolineLaunchLift));
            });
            // Flight: straight to the hole spinning into line; squash turns into stretch during the push, then wobbles
            // back to rest while shrinking to the hole's size.
            var pushShare = Mathf.Clamp01(trampolineLaunchDuration / flightDuration);
            sequence.Append(DOVirtual.Float(0f, 1f, flightDuration, t =>
            {
                var travel = DOVirtual.EasedValue(0f, 1f, t, flightEase);
                shape.position = Bezier(launchFrom, control, over, travel);
                if (trampoline == null)
                    // From the queue nothing pushes it: the crouch eases back out at the hop's pace, with no stretch.
                    shape.localScale = Vector3.Lerp(squashed, JellyScale(relaxBy, travel, rest, stretched, hovering),
                        Mathf.Clamp01(t * flightDuration / hopDuration));
                else
                    shape.localScale = t < pushShare
                        ? Vector3.LerpUnclamped(squashed, stretched, DOVirtual.EasedValue(0f, 1f, t / pushShare, Ease.OutQuad))
                        : JellyScale(t - pushShare, travel, rest, stretched, hovering);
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
                // Seated for good: ride along with the drum's wave, leaving no more trail.
                shape.GetComponentInChildren<ParticleSystem>().Stop();
                shape.SetParent(segment, true);
                feedback.Play(segment, shape);
                FitTheShapeSfx.Instance?.Seat();
                rows.HoleFilled();
            });
            // Settle: the hole closes over the seated shape.
            sequence.AppendInterval(closeDelay);
            sequence.AppendCallback(() => CloseHole(segment, hole, shape));
        }

        // Travel: arcs around the shape's rim, thick at the head and thin at the tail, turning with it and a bit
        // faster. They fade in with the launch and are gone by the time the spin ends.
        private void AddSpinStreaks(Transform shape)
        {
            if (spinStreakPrefab == null) return;
            var bounds = shape.GetComponent<MeshFilter>().sharedMesh.bounds;
            var color = Color.Lerp(shape.GetComponent<Renderer>().sharedMaterial.color, Color.white, spinStreakLighten);
            for (var i = 0; i < spinStreaks; i++)
            {
                var streak = Instantiate(spinStreakPrefab, shape);
                // Alternate heights, so the arcs read as separate rings and not one disc.
                var centre = bounds.center + Vector3.up * (bounds.extents.y * (i % 2 == 0 ? 0.5f : -0.5f));
                var head = 360f * i / spinStreaks;
                for (var k = 0; k < streak.positionCount; k++)
                {
                    var angle = head - spinStreakArc * k / (streak.positionCount - 1);
                    var arm = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.right;
                    streak.SetPosition(k, centre + arm * (bounds.extents.x * spinStreakRadius));
                }
                DOVirtual.Float(0f, 1f, flightDuration * spinBy, t =>
                {
                    var faded = new Color(color.r, color.g, color.b, Mathf.Sin(Mathf.PI * t));
                    streak.startColor = faded;
                    streak.endColor = faded;
                    streak.transform.localRotation = Quaternion.AngleAxis(360f * spinStreakExtraTurns * t, Vector3.up);
                }).SetEase(Ease.Linear).SetLink(streak.gameObject).OnComplete(() => Destroy(streak.gameObject));
            }
        }

        // The cap grows over the seated shape; once it is shut, the shape is gone and the hole under it switched off.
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
                Destroy(shape.gameObject);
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
