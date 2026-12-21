using System.Collections.Generic;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // What a held block may not pass through: the cells of other blocks, holes that are not its own and the
    // board's edge. Moves are swept in small steps and slide along a wall instead of stopping dead.
    public sealed class CellWalls
    {
        // A touch under one cell, so blocks can slide past each other edge to edge.
        private const float Overlap = 0.96f;
        // Small enough that a blocked block ends up visibly flush against the wall.
        private const float StepLength = 0.04f;

        private readonly List<Vector3> _walls;
        private readonly Rect _area;

        public CellWalls(List<Vector3> wallCells, Rect boardArea)
        {
            _walls = wallCells;
            _area = boardArea;
        }

        public Vector3 Slide(Vector3 from, Vector3 to, IReadOnlyList<Vector3> cellOffsets)
        {
            var delta = to - from;
            delta.y = 0f;
            var steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / StepLength));
            var step = delta / steps;
            var position = from;

            for (var i = 0; i < steps; i++)
            {
                if (IsFree(position + step, cellOffsets)) position += step;
                else if (IsFree(position + new Vector3(step.x, 0f, 0f), cellOffsets)) position.x += step.x;
                else if (IsFree(position + new Vector3(0f, 0f, step.z), cellOffsets)) position.z += step.z;
                else break;
            }

            return new Vector3(position.x, to.y, position.z);
        }

        public bool IsFree(Vector3 pivot, IReadOnlyList<Vector3> cellOffsets)
        {
            if (!InsideBoard(pivot, cellOffsets)) return false;
            for (var i = 0; i < cellOffsets.Count; i++)
            {
                var cell = pivot + cellOffsets[i];
                foreach (var wall in _walls)
                    if (Mathf.Abs(cell.x - wall.x) < Overlap && Mathf.Abs(cell.z - wall.z) < Overlap) return false;
            }

            return true;
        }

        public bool InsideBoard(Vector3 pivot, IReadOnlyList<Vector3> cellOffsets)
        {
            var half = Overlap * 0.5f;
            for (var i = 0; i < cellOffsets.Count; i++)
            {
                var cell = pivot + cellOffsets[i];
                if (cell.x - half < _area.xMin || cell.x + half > _area.xMax) return false;
                if (cell.z - half < _area.yMin || cell.z + half > _area.yMax) return false;
            }

            return true;
        }
    }
}
