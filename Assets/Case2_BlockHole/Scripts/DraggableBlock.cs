using System.Collections.Generic;
using DG.Tweening;
using RoqCase.Common;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // A block the player drags. Beats: pick (lift + stretch) → drag (follow, tilt, magnet to its hole)
    // → release: drop into the matching hole and shatter, settle on the grid cell under it,
    // or return to its last cell when it cannot rest there.
    public class DraggableBlock : MonoBehaviour
    {
        // The starter block prefabs mark each cell with an "IceExplosion" child.
        private const string CellMarkerPrefix = "IceExplosion";
        private static readonly int OutlineWidthId = Shader.PropertyToID("_Width");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        [SerializeField] private HoleTarget targetHole;
        [SerializeField] private BlockShatter shatter;
        [SerializeField] private Material contactShadow;
        [SerializeField] private float shadowSize = 1.32f;
        [SerializeField] private Vector3 shadowOffset = new Vector3(0.045f, 0.012f, -0.065f);

        [Header("Pick")]
        [SerializeField] private float liftHeight = 0.7f;
        [SerializeField] private float liftDuration = 0.18f;
        [SerializeField] private Vector3 pickStretch = new Vector3(0.92f, 1.15f, 0.92f);

        [Header("Outline while held")]
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private float outlineWidth = 0.06f;
        [SerializeField] private float outlineOpenDuration = 0.18f;
        [SerializeField] private float outlineCloseDuration = 0.1f;

        [Header("Drag")]
        [SerializeField] private float followSharpness = 25f;
        [Tooltip("Degrees of lean per board unit a second.")]
        [SerializeField] private float tiltPerSpeed = 1.5f;
        [SerializeField] private float maxTilt = 12f;
        [Tooltip("Lean spring: stiffness pulls toward the target lean, damping below 2*sqrt(stiffness) lets it swing past like a hanging weight.")]
        [SerializeField] private float tiltStiffness = 220f;
        [SerializeField] private float tiltDamping = 16f;
        [SerializeField] private float snapRadius = 1.1f;
        [SerializeField, Range(0f, 1f)] private float magnetStrength = 0.6f;
        [Tooltip("How much of a frame's move a wall must eat before it counts as a bump.")]
        [SerializeField] private float bumpThreshold = 0.03f;

        [Header("Drop into hole")]
        [SerializeField] private float alignDuration = 0.08f;
        [SerializeField] private float hangHeight = 0.35f;
        [SerializeField] private Vector3 hangSquash = new Vector3(1.08f, 0.88f, 1.08f);
        [SerializeField] private float slamDuration = 0.07f;
        [SerializeField] private float sinkDepth = 0.35f;
        [SerializeField] private Vector3 slamStretch = new Vector3(0.9f, 1.18f, 0.9f);
        [SerializeField] private float hitStopDuration = 0.055f;
        [SerializeField] private float shakeStrength = 0.15f;
        [SerializeField] private float zoomPunch = 0.02f;
        [SerializeField] private float shakeDuration = 0.25f;

        [Header("Settle on the grid / return to the last cell")]
        [SerializeField] private float returnDuration = 0.28f;
        [SerializeField] private float landDuration = 0.1f;
        [SerializeField] private float landPunch = 0.12f;
        [SerializeField] private float landPunchDuration = 0.2f;
        [SerializeField] private float noShakeDegrees = 6f;
        [SerializeField] private float noShakeDuration = 0.3f;
        [Tooltip("Quick sideways shiver on a wrong drop, before it flies home.")]
        [SerializeField] private float rejectShake = 0.08f;
        [SerializeField] private float rejectShakeDuration = 0.08f;

        [Header("Drop in at the start of a level")]
        [SerializeField] private float dropInDuration = 0.22f;
        [Tooltip("Puffs of smoke each open side of the block's outline blows out as it lands.")]
        [SerializeField] private int dustPerEdge = 2;
        [Tooltip("How fast the smoke spreads out from under the block, in board units a second.")]
        [SerializeField] private float dustSpeed = 1.1f;
        [Tooltip("How far a puff may veer from straight out of its side, against its speed.")]
        [SerializeField] private float dustFan = 0.4f;

        private readonly List<Vector3> _cellOffsets = new List<Vector3>();
        private Transform _pivot;
        private Transform _shadow;
        // Where the block rests; moves to the new cell each time it is put down.
        private Vector3 _home;
        // From the pivot (bounds centre) to the mean of the cells; non-zero for uneven shapes like the L.
        private Vector3 _cellCentroid;
        private Vector3 _grabOffset;
        private Vector3 _tilt;
        private Vector3 _tiltVelocity;
        private Sequence _sequence;
        private Material _outline;
        private Tween _outlineTween;
        private CameraFeedback _cameraFeedback;

        private CellWalls _walls;
        private bool _againstWall;
        private Vector2Int _lastCell;
        // The slot whose cells were last checked for the trail.
        private Vector3 _trailSlot;
        private Color _color;

        public bool IsDone { get; private set; }
        public float LiftY => _home.y + liftHeight;
        public HoleTarget TargetHole => targetHole;

        public void CollectCells(List<Vector3> into)
        {
            foreach (var offset in _cellOffsets) into.Add(_home + offset);
        }

        private void Awake()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>();
            var body = renderers[0].sharedMaterial;
            _color = body.HasProperty(BaseColorId) ? body.GetColor(BaseColorId) : Color.white;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            // Animate around the bottom centre so squash, stretch and tilt stay centred for every shape.
            _pivot = new GameObject(name + "_Pivot").transform;
            _pivot.SetParent(transform.parent, false);
            _pivot.position = new Vector3(bounds.center.x, transform.position.y, bounds.center.z);
            transform.SetParent(_pivot, true);
            _home = _pivot.position;

            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(CellMarkerPrefix)) _cellOffsets.Add(t.position - _home);
            foreach (var offset in _cellOffsets) _cellCentroid += Flat(offset) / _cellOffsets.Count;

            foreach (var r in renderers)
                if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>();

            if (contactShadow != null)
            {
                _shadow = new GameObject("Contact Shadow").transform;
                _shadow.SetParent(_pivot.parent, false);
                foreach (var offset in _cellOffsets)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(quad.GetComponent<Collider>());
                    quad.transform.SetParent(_shadow, false);
                    quad.transform.localPosition = Flat(offset);
                    quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    quad.transform.localScale = Vector3.one * shadowSize;
                    var renderer = quad.GetComponent<MeshRenderer>();
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.sharedMaterial = contactShadow;
                }
            }

            _cameraFeedback = Camera.main != null ? Camera.main.GetComponent<CameraFeedback>() : null;

            if (outlineMaterial == null) return;
            // Own copy, so each block opens its border on its own; closed (width 0) the shader draws nothing.
            _outline = new Material(outlineMaterial);
            _outline.SetFloat(OutlineWidthId, 0f);
            foreach (var r in renderers)
            {
                var materials = new List<Material>(r.sharedMaterials) { _outline };
                r.sharedMaterials = materials.ToArray();
            }
        }

        private void OnEnable()
        {
            if (_shadow) _shadow.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (!_shadow || IsDone) return;
            // Keep the footprint on the board while the held block tilts.
            var p = _pivot.position;
            _shadow.position = new Vector3(p.x, _home.y, p.z) + shadowOffset;
        }

        private void OnDisable()
        {
            if (_shadow) _shadow.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_outline != null) Destroy(_outline);
        }

        private void SetOutline(bool open)
        {
            if (_outline == null) return;
            _outlineTween?.Kill();
            _outlineTween = open
                ? _outline.DOFloat(outlineWidth, OutlineWidthId, outlineOpenDuration).SetEase(Ease.OutBack)
                : _outline.DOFloat(0f, OutlineWidthId, outlineCloseDuration).SetEase(Ease.InQuad);
            _outlineTween.SetLink(gameObject);
        }

        // Entry: stays away until its turn, then drops from above onto its cell, lands with the put-down punch
        // and blows smoke out from under its outline.
        public void DropIn(float height, float delay, ParticleSystem dust)
        {
            _sequence?.Kill();
            _pivot.position = _home + Vector3.up * height;
            _pivot.gameObject.SetActive(false);
            _sequence = DOTween.Sequence().SetLink(gameObject)
                .AppendInterval(delay)
                .AppendCallback(() => _pivot.gameObject.SetActive(true))
                .Append(_pivot.DOMove(_home, dropInDuration).SetEase(Ease.InQuad))
                .AppendCallback(() =>
                {
                    BlockHoleSfx.Instance?.Bump();
                    LandDust(dust);
                })
                .Append(_pivot.DOPunchScale(new Vector3(landPunch, -landPunch, landPunch), landPunchDuration, 6, 0.5f));
        }

        // Out of every side of a cell that has no other cell of the block against it, anywhere along that side,
        // blown out across the floor.
        private void LandDust(ParticleSystem dust)
        {
            if (dust == null) return;
            var puff = new ParticleSystem.EmitParams();
            foreach (var offset in _cellOffsets)
                foreach (var way in Sides)
                {
                    if (Covers(_home, _home + offset + way)) continue;
                    var along = Vector3.Cross(Vector3.up, way);
                    for (var n = 0; n < dustPerEdge; n++)
                    {
                        // A little over the floor, so it does not cut the puff in half.
                        puff.position = _home + offset + way * 0.5f + along * Random.Range(-0.5f, 0.5f) + Vector3.up * 0.25f;
                        puff.velocity = (way + along * Random.Range(-dustFan, dustFan)).normalized * dustSpeed;
                        dust.Emit(puff, 1);
                    }
                }
        }

        public void Pick(Vector3 pointerOnLiftPlane, CellWalls walls)
        {
            _walls = walls;
            _sequence?.Kill();
            _grabOffset = new Vector3(_pivot.position.x - pointerOnLiftPlane.x, 0f, _pivot.position.z - pointerOnLiftPlane.z);
            _tilt = _tiltVelocity = Vector3.zero;
            _againstWall = false;
            _lastCell = CellOf(_pivot.position);
            _trailSlot = _home;
            targetHole.SetHint(true);
            BlockHoleSfx.Instance?.Pick();
            SetOutline(true);

            _sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(_pivot.DOMoveY(LiftY, liftDuration).SetEase(Ease.OutBack))
                .Join(_pivot.DOScale(pickStretch, liftDuration * 0.45f).SetEase(Ease.OutQuad))
                .Insert(liftDuration * 0.45f, _pivot.DOScale(Vector3.one, liftDuration).SetEase(Ease.OutBack));
        }

        public void Drag(Vector3 pointerOnLiftPlane, float deltaTime)
        {
            var desired = pointerOnLiftPlane + _grabOffset;
            desired.y = _pivot.position.y;

            var toHole = Flat(targetHole.Center - (desired + _cellCentroid));
            var distance = toHole.magnitude;
            var inRange = distance < snapRadius;
            if (inRange) desired += toHole * (magnetStrength * (1f - distance / snapRadius));

            var current = _pivot.position;
            var t = 1f - Mathf.Exp(-followSharpness * deltaTime);
            var next = new Vector3(Mathf.Lerp(current.x, desired.x, t), current.y, Mathf.Lerp(current.z, desired.z, t));
            var wanted = next;
            if (_walls != null) next = _walls.Slide(current, next, _cellOffsets);
            _pivot.position = next;
            var slot = NearestSlot();
            targetHole.SetHover(FallsIntoHole(slot));
            PlayDragSounds(wanted, next);
            LeaveTrail(slot);
            if (deltaTime <= 0f) return;

            // Lean into the motion like something carried; the spring overshoots when the finger stops,
            // so the block swings back once and reads as heavy.
            var speed = (next - current) / deltaTime;
            var targetTilt = Vector3.ClampMagnitude(new Vector3(speed.z, 0f, -speed.x) * tiltPerSpeed, maxTilt);
            _tiltVelocity += (targetTilt - _tilt) * (tiltStiffness * deltaTime);
            _tiltVelocity *= Mathf.Exp(-tiltDamping * deltaTime);
            _tilt = Vector3.ClampMagnitude(_tilt + _tiltVelocity * deltaTime, maxTilt * 1.5f);
            _pivot.rotation = Quaternion.Euler(_tilt);
        }

        // Bump once when the board's edge first stops the block (holes and other blocks stop it silently),
        // tick each time it crosses into a new cell.
        private void PlayDragSounds(Vector3 wanted, Vector3 actual)
        {
            var blocked = Flat(wanted - actual).magnitude > bumpThreshold
                && _walls != null && !_walls.InsideBoard(wanted, _cellOffsets);
            if (blocked && !_againstWall) BlockHoleSfx.Instance?.Bump();
            _againstWall = blocked;

            var cell = CellOf(actual);
            if (cell == _lastCell) return;
            _lastCell = cell;
            BlockHoleSfx.Instance?.CellTick();
        }

        // Lights the cells the block has just moved off; the ones it still covers stay dark until it leaves them too.
        private void LeaveTrail(Vector3 slot)
        {
            if (slot == _trailSlot) return;
            foreach (var offset in _cellOffsets)
            {
                var left = _trailSlot + offset;
                if (!Covers(slot, left) && !OverOpenHole(left)) CellTrail.Instance?.Light(left, _color);
            }
            _trailSlot = slot;
        }

        private bool Covers(Vector3 slot, Vector3 cell)
        {
            foreach (var offset in _cellOffsets)
                if (CellDistance(slot + offset, cell) < 0.5f) return true;
            return false;
        }

        // Other holes are walls to this block, so its own hole is the only one it can be over.
        private bool OverOpenHole(Vector3 cell)
        {
            if (!targetHole.IsOpen) return false;
            foreach (var holeCell in targetHole.Cells)
                if (CellDistance(cell, holeCell) < 0.5f) return true;
            return false;
        }

        private static Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        public void CancelDrag()
        {
            SetOutline(false);
            SettleAt(_home);
        }

        public void Release()
        {
            SetOutline(false);
            var slot = NearestSlot();
            if (FallsIntoHole(slot)) DropIntoHole();
            else if (!OverlapsHole(slot) && _walls.IsFree(slot, _cellOffsets)) SettleAt(slot);
            else ReturnHome();
        }

        // The block always rests on the grid, so whole-cell steps from its last rest stay on it for every shape.
        private Vector3 NearestSlot()
        {
            var moved = _pivot.position - _home;
            return _home + new Vector3(Mathf.Round(moved.x), 0f, Mathf.Round(moved.z));
        }

        // Close alone is not enough: the cell right beside the hole is a valid place to put the block down.
        private bool FallsIntoHole(Vector3 slot) =>
            OverlapsHole(slot) && Flat(targetHole.Center - (_pivot.position + _cellCentroid)).magnitude < snapRadius;

        private bool OverlapsHole(Vector3 slot)
        {
            foreach (var offset in _cellOffsets)
                foreach (var cell in targetHole.Cells)
                    if (CellDistance(slot + offset, cell) < 0.5f) return true;
            return false;
        }

        private static float CellDistance(Vector3 a, Vector3 b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.z - b.z));

        private void DropIntoHole()
        {
            IsDone = true;
            if (_shadow) _shadow.gameObject.SetActive(false);
            _sequence?.Kill();
            // The hole's centre is the mean of its cells, so line the block's cell mean up with it.
            var hole = targetHole.Center - _cellCentroid;
            var hang = new Vector3(hole.x, LiftY + hangHeight, hole.z);
            var sunk = new Vector3(hole.x, _home.y - sinkDepth, hole.z);

            _sequence = DOTween.Sequence().SetLink(gameObject)
                // Anticipation: line up over the hole and draw up, squashing like a held breath.
                .Append(_pivot.DOMove(hang, alignDuration).SetEase(Ease.OutQuad))
                .Join(_pivot.DORotateQuaternion(Quaternion.identity, alignDuration))
                .Join(_pivot.DOScale(hangSquash, alignDuration).SetEase(Ease.OutQuad))
                // Action: slam down, stretched along the fall.
                .Append(_pivot.DOMove(sunk, slamDuration).SetEase(Ease.InQuad))
                .Join(_pivot.DOScale(slamStretch, slamDuration).SetEase(Ease.InQuad))
                // Impact.
                .AppendCallback(Impact);
        }

        private void Impact()
        {
            targetHole.SetHover(false);
            BlockHoleSfx.Instance?.Slam();
            HitStop.Play(hitStopDuration);
            if (_cameraFeedback != null)
            {
                _cameraFeedback.Shake(shakeStrength, shakeDuration);
                _cameraFeedback.ZoomPunch(zoomPunch, shakeDuration);
            }

            var cells = new List<Vector3>(_cellOffsets.Count);
            foreach (var offset in _cellOffsets) cells.Add(_pivot.position + offset);
            // The shatter hides the block itself once it bursts.
            shatter.Play(cells, targetHole.Center, _pivot);
            targetHole.Consume();
        }

        private void SettleAt(Vector3 slot)
        {
            targetHole.SetHint(false);
            targetHole.SetHover(false);
            _sequence?.Kill();
            _home = slot;

            _sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(_pivot.DOMoveX(slot.x, landDuration).SetEase(Ease.OutQuad))
                .Join(_pivot.DOMoveZ(slot.z, landDuration).SetEase(Ease.OutQuad))
                .Join(_pivot.DOMoveY(slot.y, landDuration).SetEase(Ease.InQuad))
                .Join(_pivot.DORotateQuaternion(Quaternion.identity, landDuration))
                .Join(_pivot.DOScale(Vector3.one, landDuration))
                .AppendCallback(() => BlockHoleSfx.Instance?.Bump())
                .Append(_pivot.DOPunchScale(new Vector3(landPunch, -landPunch, landPunch), landPunchDuration, 6, 0.5f));
        }

        private void ReturnHome()
        {
            targetHole.SetHint(false);
            targetHole.SetHover(false);
            _sequence?.Kill();
            var above = new Vector3(_home.x, LiftY, _home.z);
            BlockHoleSfx.Instance?.Reject();

            _sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(_pivot.DOShakePosition(rejectShakeDuration, new Vector3(rejectShake, 0f, 0f), 40, 0f, false, false))
                .Append(_pivot.DOMove(above, returnDuration).SetEase(Ease.OutCubic))
                .Join(_pivot.DORotateQuaternion(Quaternion.identity, returnDuration).SetEase(Ease.OutBack))
                .Join(_pivot.DOScale(Vector3.one, returnDuration))
                .Append(_pivot.DOMove(_home, landDuration).SetEase(Ease.InQuad))
                .AppendCallback(() => BlockHoleSfx.Instance?.Bump())
                .Append(_pivot.DOPunchScale(new Vector3(landPunch, -landPunch, landPunch), landPunchDuration, 6, 0.5f))
                // Side to side like a head saying no: this was not its hole.
                .Join(_pivot.DOPunchRotation(new Vector3(0f, 0f, noShakeDegrees), noShakeDuration, 12, 0.5f));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
