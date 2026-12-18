using System.Collections.Generic;
using UnityEngine;

namespace RoqCase.Buca
{
    // A flick worked out ahead of time: the puck slides in straight lines, the floor slowing it all the way, and mirrors
    // off whatever it hits (or, coming in shallow, slides on along it, which carries it round the arch) until it reaches its target (the blocks, later the hole) or stops. The aim line and the real
    // shot both use it, so the preview never lies.
    public class PuckPath
    {
        private const float Skin = 0.01f;
        // shortcut: a puck still moving after this many bounces just stops; raise it if a table ever needs more.
        // Sliding round the arch takes one for every facet of its mesh.
        private const int MaxBounces = 64;
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        public struct Corner
        {
            public Vector3 Point;
            public Vector3 Normal;
            public float Distance;
            // Speed on the way out of this corner; at the end of the path, the speed it arrives with.
            public float Speed;
            public Collider Collider;
            // The puck did not bounce here: it turned to run along the wall.
            public bool Slide;
        }

        // Start, every bounce, end. Only bounces have a normal and a collider.
        public readonly List<Corner> Corners = new List<Corner>();
        public bool ReachesTarget { get; private set; }
        public float Length => Corners[Corners.Count - 1].Distance;

        private float _friction;

        // bounce: what the puck can hit, and the part of its speed each leaves it with (above 1 speeds it up, never
        // past maxSpeed). slideAngle: meeting a wall at less than this many degrees the puck slides along it.
        public static PuckPath Trace(Vector3 start, Vector3 direction, float speed, float friction, float radius,
            float castHeight, IReadOnlyDictionary<Collider, float> bounce, float maxSpeed, float slideAngle, Bounds? target)
        {
            var path = new PuckPath { _friction = friction };
            // The puck touches the target when its centre enters the target's box grown by its radius.
            var goal = target.GetValueOrDefault();
            goal.Expand(new Vector3(radius * 2f, 100f, radius * 2f));
            var slideBelow = Mathf.Sin(slideAngle * Mathf.Deg2Rad);
            var position = start;
            var travelled = 0f;
            path.Add(position, Vector3.zero, travelled, speed, null, false);

            for (var i = 0; i <= MaxBounces; i++)
            {
                var left = speed * speed / (2f * friction);
                var blocked = CastWalls(position + Vector3.up * castHeight, direction, left, radius, bounce, out var wall);
                var reach = blocked ? wall.distance : left;

                if (target.HasValue && goal.IntersectRay(new Ray(position, direction), out var toTarget) && toTarget <= reach)
                {
                    path.Add(position + direction * toTarget, Vector3.zero, travelled + toTarget,
                        Slowed(speed, toTarget, friction), null, false);
                    path.ReachesTarget = true;
                    return path;
                }

                position += direction * reach;
                travelled += reach;
                if (!blocked)
                {
                    path.Add(position, Vector3.zero, travelled, 0f, null, false);
                    return path;
                }

                speed = Slowed(speed, reach, friction);
                var normal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
                var gain = bounce[wall.collider];
                // How squarely it meets the wall: 0 running along it, 1 head on.
                var into = -Vector3.Dot(direction, normal);
                // Whatever speeds the puck up always kicks it away.
                var slides = gain <= 1f && into < slideBelow;
                // A slide only loses the part of the speed that was heading into the wall.
                speed = slides
                    ? speed * Mathf.Sqrt(1f - into * into)
                    : Mathf.Clamp(speed * gain, 0f, Mathf.Max(speed, maxSpeed));
                path.Add(position, normal, travelled, speed, wall.collider, slides);

                direction = Vector3.ProjectOnPlane(slides ? direction + normal * into : Vector3.Reflect(direction, normal),
                    Vector3.up).normalized;
                position += normal * Skin;
            }

            return path;
        }

        public Vector3 PointAt(float distance, out Vector3 direction)
        {
            var i = Segment(distance);
            var from = Corners[i - 1];
            var to = Corners[i];
            direction = (to.Point - from.Point).normalized;
            return Vector3.Lerp(from.Point, to.Point, Mathf.InverseLerp(from.Distance, to.Distance, distance));
        }

        public float SpeedAt(float distance)
        {
            var from = Corners[Segment(distance) - 1];
            return Slowed(from.Speed, distance - from.Distance, _friction);
        }

        // Index of the corner that ends the stretch this distance falls on.
        private int Segment(float distance)
        {
            var i = 1;
            while (i < Corners.Count - 1 && Corners[i].Distance < distance) i++;
            return i;
        }

        // Steady braking: v² = v0² - 2·friction·distance.
        private static float Slowed(float speed, float distance, float friction) =>
            Mathf.Sqrt(Mathf.Max(0f, speed * speed - 2f * friction * distance));

        private void Add(Vector3 point, Vector3 normal, float distance, float speed, Collider collider, bool slide) =>
            Corners.Add(new Corner
            {
                Point = point, Normal = normal, Distance = distance, Speed = speed, Collider = collider, Slide = slide
            });

        private static bool CastWalls(Vector3 origin, Vector3 direction, float length, float radius,
            IReadOnlyDictionary<Collider, float> walls, out RaycastHit nearest)
        {
            nearest = default;
            var found = false;
            var count = Physics.SphereCastNonAlloc(origin, radius, direction, Hits, length);
            for (var i = 0; i < count; i++)
            {
                // distance 0 = already overlapping at the start, which carries no usable normal.
                if (Hits[i].distance <= 0f || !walls.ContainsKey(Hits[i].collider)) continue;
                if (found && Hits[i].distance >= nearest.distance) continue;
                nearest = Hits[i];
                found = true;
            }
            return found;
        }
    }
}
