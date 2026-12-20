using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RoqCase.FitTheShape
{
    // The drum's rows: which holes are open in the front row, and the turn to the next row once they are all filled.
    // Columns turn one after another, left to right, each snapping a step down and easing out. The rows to come each get
    // one hole of each kind the front row starts with. The last row spins and locks into a line of stars.
    public class DrumRows : MonoBehaviour
    {
        private const string HoleSuffix = "-Hole";

        [SerializeField] private Transform drum;
        [SerializeField] private DrumFeedback feedback;
        [SerializeField] private int columnCount = 5;
        [SerializeField] private int rowCount = 15;

        [Header("Turn to the next row")]
        [Tooltip("From the last shape seating to the first column turning. Keep it longer than the hole takes to close.")]
        [SerializeField] private float turnDelay = 0.35f;
        [SerializeField] private float turnDuration = 0.28f;
        [Tooltip("Fast start, slow end.")]
        [SerializeField] private Ease turnEase = Ease.OutCubic;
        [Tooltip("Delay between neighbouring columns.")]
        [SerializeField] private float columnStagger = 0.07f;
        [Tooltip("Beat between the last column settling and the waiting shapes jumping.")]
        [SerializeField] private float readyDelay = 0.06f;

        [Header("Rows to fill")]
        [Tooltip("Rows with holes in total, the front one included. Must match the number of shapes in the queue.")]
        [SerializeField] private int rowsToFill = 4;
        [Tooltip("Local height of an open hole before a shape presses it in.")]
        [SerializeField] private float openHoleY = 1.53f;

        [Header("Finale: slot-machine spin")]
        [SerializeField, Min(0.1f)] private float spinDuration = 0.9f;
        [SerializeField, Min(1)] private int finalTurns = 2;
        [SerializeField] private Ease spinEase = Ease.InOutQuad;
        [SerializeField] private Transform[] rewards = Array.Empty<Transform>();
        [SerializeField] private Transform queueRails;
        [SerializeField, Range(0f, 0.18f)] private float finaleShift = 0.16f;
        [SerializeField, Min(0.1f)] private float reframeDuration = 0.78f;
        [SerializeField] private Ease reframeEase = Ease.InOutSine;
        [SerializeField, Min(0.01f)] private float rewardDuration = 0.32f;
        [SerializeField] private Ease rewardEase = Ease.OutBack;
        [SerializeField, Min(0f)] private float rewardHold = 1.1f;
        [Tooltip("Delay between neighbouring columns, left to right.")]
        [SerializeField] private float spinStagger = 0.1f;
        [Tooltip("Degrees of the first turn over which the raised front row sinks back into the ring.")]
        [SerializeField] private float sinkAngle = 90f;

        private struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        private struct HoleKind
        {
            public Mesh Hole;
            public Mesh Cap;
            public Material HoleMaterial;
            public Material CubeMaterial;
        }

        private Transform[,] _segments;
        private Pose[,] _poses;
        private readonly List<HoleKind> _kinds = new List<HoleKind>();
        private readonly List<Transform> _openHoles = new List<Transform>();
        private int _unfilled;
        private int _frontRow;

        // A new front row has settled and its holes can be taken.
        public event Action RowReady;

        private void Awake()
        {
            _segments = new Transform[columnCount, rowCount];
            _poses = new Pose[columnCount, rowCount];
            for (var c = 0; c < columnCount; c++)
                for (var r = 0; r < rowCount; r++)
                {
                    var segment = drum.Find($"Segment_c{c}_r{r}");
                    _segments[c, r] = segment;
                    _poses[c, r] = new Pose { Position = segment.localPosition, Rotation = segment.localRotation, Scale = segment.localScale };
                }

            OpenFrontRow();
            foreach (var hole in _openHoles)
                _kinds.Add(new HoleKind
                {
                    Hole = hole.GetComponent<MeshFilter>().sharedMesh,
                    Cap = hole.parent.Find("Hole-Cap").GetComponent<MeshFilter>().sharedMesh,
                    HoleMaterial = hole.GetComponent<Renderer>().sharedMaterial,
                    CubeMaterial = hole.parent.GetComponent<Renderer>().sharedMaterial,
                });
            for (var step = 1; step < rowsToFill; step++) CutHoles(step);
        }

        // The open front-row hole this shape fits (Star ↔ Star-Hole, same colour), or null. A taken hole is reserved.
        public Transform TakeHole(Transform shape)
        {
            var holeMesh = shape.GetComponent<MeshFilter>().sharedMesh.name + HoleSuffix;
            var colour = shape.GetComponent<Renderer>().sharedMaterial.name;
            var hole = _openHoles.Find(h => h.GetComponent<MeshFilter>().sharedMesh.name == holeMesh
                                            && h.parent.GetComponent<Renderer>().sharedMaterial.name == colour);
            if (hole != null) _openHoles.Remove(hole);
            return hole;
        }

        public void HoleFilled()
        {
            _unfilled--;
            if (_unfilled > 0) return;
            if (_frontRow < rowsToFill - 1) Turn();
            else Finish();
        }

        // The reels own the replay timing even when no audio is assigned.
        private void Finish()
        {
            var duration = finalTurns * spinDuration;
            var spinTime = duration + (columnCount - 1) * spinStagger;
            FitTheShapeSfx.Instance?.Finale(turnDelay, spinTime);
            var finale = DOTween.Sequence().SetLink(gameObject);
            var camera = Camera.main;
            if (camera && queueRails)
            {
                var shift = camera.lensShift;
                var depth = camera.WorldToViewportPoint(queueRails.position).z;
                var exit = camera.ViewportToWorldPoint(new Vector3(0.5f, -0.25f, depth));
                finale.Insert(turnDelay, queueRails.DOMove(exit, reframeDuration).SetEase(reframeEase));
                finale.Insert(turnDelay, DOVirtual.Float(0f, finaleShift, reframeDuration,
                    offset => camera.lensShift = shift + Vector2.up * offset).SetEase(reframeEase));
            }
            var degrees = 360f * finalTurns;
            for (var c = 0; c < columnCount; c++)
            {
                var column = c;
                var start = turnDelay + c * spinStagger;
                finale.InsertCallback(start, () => StopWave(column));
                finale.Insert(start, DOVirtual.Float(0f, degrees, duration, angle =>
                    {
                        var sink = Mathf.Clamp01(Mathf.Min(angle, degrees - angle) / sinkAngle);
                        SpinColumn(column, angle, sink);
                    }).SetEase(spinEase));
                if (c >= rewards.Length || !rewards[c]) continue;
                var star = rewards[c];
                var size = star.localScale;
                star.localScale = Vector3.zero;
                finale.InsertCallback(start + duration, () =>
                {
                    star.gameObject.SetActive(true);
                    FitTheShapeSfx.Instance?.Tick(column);
                });
                finale.Insert(start + duration, star.DOScale(size, rewardDuration).SetEase(rewardEase));
            }
            finale.AppendInterval(rewardHold).OnComplete(RoqCase.Common.SceneReplay.Replay);
        }

        // The turns set absolute poses, so a wave still running through the column has to let go of its cubes first.
        private void StopWave(int column)
        {
            for (var step = 0; step < rowCount; step++) SegmentAt(column, step).DOKill();
        }

        // Rolls a whole column toward the viewer; sink takes its raised front cube back into the ring on the way.
        private void SpinColumn(int column, float angle, float sink)
        {
            var roll = Quaternion.AngleAxis(-angle, Vector3.right);
            var stepBack = Quaternion.AngleAxis(-360f / rowCount, Vector3.right);
            for (var step = 0; step < rowCount; step++)
            {
                var pose = _poses[column, step];
                if (step == 0)
                {
                    var next = _poses[column, 1];
                    pose.Position = Vector3.Lerp(pose.Position, stepBack * next.Position, sink);
                    pose.Scale = Vector3.Lerp(pose.Scale, next.Scale, sink);
                }
                var segment = SegmentAt(column, step);
                segment.localPosition = roll * pose.Position;
                segment.localRotation = roll * pose.Rotation;
                segment.localScale = pose.Scale;
            }
        }

        private void Turn()
        {
            var sequence = DOTween.Sequence().SetLink(gameObject);
            for (var c = 0; c < columnCount; c++)
            {
                var column = c;
                var start = turnDelay + c * columnStagger;
                sequence.InsertCallback(start, () =>
                {
                    StopWave(column);
                    FitTheShapeSfx.Instance?.Tick(column);
                });
                sequence.Insert(start, DOVirtual.Float(0f, 1f, turnDuration, t => PoseColumn(column, t)).SetEase(turnEase));
            }
            sequence.AppendCallback(() =>
            {
                _frontRow = (_frontRow + 1) % rowCount;
                feedback.CaptureRest();
            });
            sequence.AppendInterval(readyDelay);
            sequence.AppendCallback(() =>
            {
                OpenFrontRow();
                RowReady?.Invoke();
            });
        }

        // Every cube of the column goes from its place to the next one down toward the viewer.
        private void PoseColumn(int column, float t)
        {
            for (var step = 0; step < rowCount; step++)
            {
                var from = _poses[column, step];
                var to = _poses[column, (step + rowCount - 1) % rowCount];
                var segment = SegmentAt(column, step);
                segment.localPosition = Vector3.LerpUnclamped(from.Position, to.Position, t);
                segment.localRotation = Quaternion.SlerpUnclamped(from.Rotation, to.Rotation, t);
                segment.localScale = Vector3.LerpUnclamped(from.Scale, to.Scale, t);
            }
        }

        private Transform SegmentAt(int column, int step) => _segments[column, (_frontRow + step) % rowCount];

        private void OpenFrontRow()
        {
            _openHoles.Clear();
            for (var c = 0; c < columnCount; c++)
            {
                var hole = SegmentAt(c, 0).Find("Hole");
                if (hole.gameObject.activeSelf) _openHoles.Add(hole);
            }
            _unfilled = _openHoles.Count;
        }

        // One hole of each kind in random columns of the row this many steps behind the front; the other cubes stay solid.
        private void CutHoles(int step)
        {
            var freeColumns = new List<int>();
            for (var c = 0; c < columnCount; c++) freeColumns.Add(c);
            foreach (var kind in _kinds)
            {
                var pick = Random.Range(0, freeColumns.Count);
                var segment = SegmentAt(freeColumns[pick], step);
                freeColumns.RemoveAt(pick);
                segment.GetComponent<Renderer>().sharedMaterial = kind.CubeMaterial;
                segment.Find("Hole-Cap").GetComponent<MeshFilter>().sharedMesh = kind.Cap;
                var hole = segment.Find("Hole");
                hole.GetComponent<MeshFilter>().sharedMesh = kind.Hole;
                hole.GetComponent<Renderer>().sharedMaterial = kind.HoleMaterial;
                hole.localPosition = new Vector3(hole.localPosition.x, openHoleY, hole.localPosition.z);
                hole.gameObject.SetActive(true);
            }
        }
    }
}
