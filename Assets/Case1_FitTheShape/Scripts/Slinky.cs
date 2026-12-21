using System;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.FitTheShape
{
    // Moves a shape with a touch of slinky toy: its top tips over first and its base follows while the top is still on
    // its way, so the body stretches from the middle and leans into the arc, as one solid piece. The shapes look the
    // same from both sides, so it starts the half flip upside down, unnoticed, and lands upright. Every shape is its
    // own mirror image across its local z axis; that is what makes the upside-down start match what was standing there.
    public static class Slinky
    {
        private const string StarMesh = "Star";
        // Height of a five-pointed star over its outer radius: 1 + cos 36°.
        private const float StarHeightPerRadius = 1.809f;

        // to: where the shape's base ends up, read every frame (a trampoline can still be moving).
        // spread: part of the time the base leaves after the top; 0 moves it as one rigid block.
        // carryShape: the hidden shape itself rides the arc (for a trail on it) instead of sliding along the ground
        // (for a ground shadow on it).
        // The mesh has no edge loops along its height, so the bend is a lean between its two ends; it needs
        // Read/Write enabled on the model.
        public static Tween Hop(Transform shape, Func<Vector3> to, Vector3 toScale, float height, float duration,
            float spread, bool carryShape)
        {
            var renderer = shape.GetComponent<Renderer>();
            var mesh = shape.GetComponent<MeshFilter>().sharedMesh;
            var centre = mesh.bounds.center;
            // The star's true centre is not the middle of its bounds.
            if (mesh.name == StarMesh) centre.z = mesh.bounds.max.z - mesh.bounds.size.z / StarHeightPerRadius;

            spread = Mathf.Clamp(spread, 0f, 0.9f);
            var bounds = mesh.bounds;
            var offCentre = new Vector3(centre.x, 0f, centre.z);
            GameObject body = null;
            Mesh bent = null;
            Vector3[] source = null, sourceNormals = null, vertices = null, normals = null;
            var from = Vector3.zero;
            var fromScale = Vector3.one;
            // The mesh is written in world space, so the parent's scale has to be put back on top of the local one.
            var parentScale = Vector3.one;
            var baseRotation = Quaternion.identity;
            // How the shape stands once it has landed: its start pose tipped over the axis of this hop. Whichever way
            // the hop goes, that is a turn on the spot, so a pointed shape lands turned and stays so.
            var landed = Quaternion.identity;
            var axis = Vector3.right;

            void Begin()
            {
                from = shape.position;
                fromScale = shape.localScale;
                if (shape.parent != null) parentScale = shape.parent.lossyScale;
                baseRotation = shape.rotation;
                var way = Vector3.ProjectOnPlane(to() - from, Vector3.up);
                if (way.sqrMagnitude > 0.0001f) axis = Vector3.Cross(Vector3.up, way.normalized);
                landed = Quaternion.AngleAxis(180f, axis) * baseRotation * Quaternion.AngleAxis(180f, Vector3.forward);
                source = mesh.vertices;
                sourceNormals = mesh.normals;
                vertices = new Vector3[source.Length];
                normals = new Vector3[source.Length];
                bent = UnityEngine.Object.Instantiate(mesh);
                bent.MarkDynamic();
                // Vertices are written in world space, around the body's own position.
                body = new GameObject("SlinkyBody");
                body.AddComponent<MeshFilter>().sharedMesh = bent;
                body.AddComponent<MeshRenderer>().sharedMaterial = renderer.sharedMaterial;
                renderer.enabled = false;
            }

            void End()
            {
                if (bent == null) return;
                if (body != null) UnityEngine.Object.Destroy(body);
                UnityEngine.Object.Destroy(bent);
                bent = null;
                body = null;
                if (renderer == null) return;
                renderer.enabled = true;
                shape.rotation = landed;
            }

            return DOVirtual.Float(0f, 1f, duration, t =>
            {
                if (body == null) Begin();
                var target = to();
                var scale = Vector3.Lerp(fromScale, toScale, t);
                var size = Vector3.Scale(scale, parentScale);
                var fromSize = Vector3.Scale(fromScale, parentScale);
                // The mesh's base leads: flipped at the start it is the top of the shape, and it lands as the base.
                var lead = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(t / (1f - spread)), Ease.InOutSine);
                var tail = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01((t - spread) / (1f - spread)), Ease.InOutSine);
                var fromCentre = from + baseRotation * Vector3.Scale(fromSize, offCentre);
                // Where the centre of the real shape is once it has landed.
                var toCentre = target + landed * Vector3.Scale(size, offCentre);
                var leadAt = Vector3.Lerp(fromCentre + Vector3.up * (bounds.size.y * fromSize.y), toCentre, lead)
                    + Vector3.up * (4f * height * lead * (1f - lead));
                var tailAt = Vector3.Lerp(fromCentre, toCentre + Vector3.up * (bounds.size.y * size.y), tail)
                    + Vector3.up * (4f * height * tail * (1f - tail));
                var leadTurn = Turn(1f - lead);
                var tailTurn = Turn(1f - tail);
                // The toon shader lights the top face around the object's origin, so the body sits in the shape.
                var pivot = (leadAt + tailAt) * 0.5f;
                body.transform.position = pivot;
                for (var i = 0; i < source.Length; i++)
                {
                    var along = Mathf.InverseLerp(bounds.min.y, bounds.max.y, source[i].y);
                    var flat = Vector3.Scale(new Vector3(source[i].x - centre.x, 0f, source[i].z - centre.z), size);
                    vertices[i] = Vector3.Lerp(leadAt + leadTurn * flat, tailAt + tailTurn * flat, along) - pivot;
                    normals[i] = Quaternion.Slerp(leadTurn, tailTurn, along) * sourceNormals[i];
                }
                bent.vertices = vertices;
                bent.normals = normals;
                bent.RecalculateBounds();
                shape.localScale = scale;
                shape.position = Vector3.Lerp(from, target, t) + (carryShape ? Vector3.up * (4f * height * t * (1f - t)) : Vector3.zero);
            }).SetEase(Ease.Linear).SetTarget(shape).SetLink(shape.gameObject).OnComplete(End).OnKill(End);

            Quaternion Turn(float left) =>
                Quaternion.AngleAxis(-180f * left, axis) * landed;
        }
    }
}
