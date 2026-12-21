using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoqCase.BlockHole
{
    // Turns pointer input into pick / drag / release calls on the block under the finger.
    [DefaultExecutionOrder(-100)] // Frame the board before CameraFeedback caches its resting zoom.
    public class BlockDragInput : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private LayerMask blockMask = ~0;
        [Tooltip("Inside of the board frame on the ground plane: x = world x, y = world z.")]
        [SerializeField] private Rect boardArea = new Rect(0f, 0.5f, 7f, 8f);

        // Read by the shatter, which keeps its shards inside the frame.
        public static Rect BoardArea { get; private set; }

        private DraggableBlock _held;
        private Pointer _dragPointer;

        private void Awake()
        {
            BoardArea = boardArea;
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera.orthographic)
                viewCamera.orthographicSize *= Mathf.Max(1f, (9f / 16f) / viewCamera.aspect);
        }

        private void Update()
        {
            var pointer = _held != null ? _dragPointer : Pointer.current;
            if (pointer == null || !pointer.added)
            {
                if (_held != null) _held.CancelDrag();
                _held = null;
                _dragPointer = null;
                return;
            }
            var screen = pointer.position.ReadValue();

            if (_held == null && pointer.press.wasPressedThisFrame) TryPick(pointer, screen);
            if (_held == null) return;

            if (pointer.press.isPressed)
            {
                if (TryProject(screen, _held.LiftY, out var point)) _held.Drag(point, Time.deltaTime);
                return;
            }

            _held.Release();
            _held = null;
            _dragPointer = null;
        }

        private void TryPick(Pointer pointer, Vector2 screen)
        {
            var ray = viewCamera.ScreenPointToRay(screen);
            if (!Physics.Raycast(ray, out var hit, 100f, blockMask)) return;

            var block = hit.collider.GetComponentInParent<DraggableBlock>();
            if (block == null || block.IsDone) return;
            if (!TryProject(screen, block.LiftY, out var point)) return;

            _held = block;
            _dragPointer = pointer;
            _held.Pick(point, BuildWalls(block));
        }

        private CellWalls BuildWalls(DraggableBlock held)
        {
            var cells = new List<Vector3>();
            foreach (var block in FindObjectsByType<DraggableBlock>(FindObjectsSortMode.None))
                if (block != held && !block.IsDone) block.CollectCells(cells);

            foreach (var hole in FindObjectsByType<HoleTarget>(FindObjectsSortMode.None))
                if (hole != held.TargetHole && hole.IsOpen) cells.AddRange(hole.Cells);

            return new CellWalls(cells, boardArea);
        }

        private bool TryProject(Vector2 screen, float height, out Vector3 point)
        {
            var ray = viewCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0f, height, 0f));
            var hit = plane.Raycast(ray, out var distance);
            point = hit ? ray.GetPoint(distance) : Vector3.zero;
            return hit;
        }
    }
}
