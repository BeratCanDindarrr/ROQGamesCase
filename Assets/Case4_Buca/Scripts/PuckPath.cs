using System.Collections.Generic;
using UnityEngine;

namespace RoqCase.Buca
{
    // A flick worked out ahead of time: the puck slides in straight lines and mirrors off the walls until it reaches its
    // target (the blocks, later the hole) or runs out of length. The aim line and the real shot both use it, so the preview never lies.
    public class PuckPath
    {
        private const float Skin = 0.01f;
        private const int MaxBounces = 12;
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        public struct Corner
        {
            public Vector3 Point;
            public Vector3 Normal;
            public float Distance;
        }

        // Start, every wall bounce, end. Only bounces have a normal.
        public readonly List<Corner> Corners = new List<Corner>();
        public bool ReachesTarget { get; private set; }
        public float Length => Corners[Corners.Count - 1].Distance;

        public static PuckPath Trace(Vector3 start, Vector3 direction, float maxLength, float radius, float castHeight,
            ICollection<Collider> walls, Bounds target)
        {
            var path = new PuckPath();
            // The puck touches the target when its centre enters the target's box grown by its radius.
            target.Expand(new Vector3(radius * 2f, 100f, radius * 2f));
            var position = start;
            var travelled = 0f;
            path.Add(position, Vector3.zero, travelled);

            for (var i = 0; i <= MaxBounces; i++)
            {
                var left = maxLength - travelled;
                var blocked = CastWalls(position + Vector3.up * castHeight, direction, left, radius, walls, out var wall);
                var reach = blocked ? wall.distance : left;

                if (target.IntersectRay(new Ray(position, direction), out var toTarget) && toTarget <= reach)
                {
                    path.Add(position + direction * toTarget, Vector3.zero, travelled + toTarget);
                    path.ReachesTarget = true;
                    return path;
                }

                position += direction * reach;
                travelled += reach;
                var normal = blocked ? Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized : Vector3.zero;
                path.Add(position, normal, travelled);
                if (!blocked) return path;

                direction = Vector3.ProjectOnPlane(Vector3.Reflect(direction, normal), Vector3.up).normalized;
                position += normal * Skin;
            }

            return path;
        }

        public Vector3 PointAt(float distance, out Vector3 direction)
        {
            var i = 1;
            while (i < Corners.Count - 1 && Corners[i].Distance < distance) i++;
            var from = Corners[i - 1];
            var to = Corners[i];
            direction = (to.Point - from.Point).normalized;
            return Vector3.Lerp(from.Point, to.Point, Mathf.InverseLerp(from.Distance, to.Distance, distance));
        }

        private void Add(Vector3 point, Vector3 normal, float distance) =>
            Corners.Add(new Corner { Point = point, Normal = normal, Distance = distance });

        private static bool CastWalls(Vector3 origin, Vector3 direction, float length, float radius,
            ICollection<Collider> walls, out RaycastHit nearest)
        {
            nearest = default;
            var found = false;
            var count = Physics.SphereCastNonAlloc(origin, radius, direction, Hits, length);
            for (var i = 0; i < count; i++)
            {
                // distance 0 = already overlapping at the start, which carries no usable normal.
                if (Hits[i].distance <= 0f || !walls.Contains(Hits[i].collider)) continue;
                if (found && Hits[i].distance >= nearest.distance) continue;
                nearest = Hits[i];
                found = true;
            }
            return found;
        }
    }
}
