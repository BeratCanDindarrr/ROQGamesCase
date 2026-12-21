using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // A hole on the board: hints while its block is held, lights up while hovered,
    // reacts when the block breaks into it, then closes over with floor tiles.
    public class HoleTarget : MonoBehaviour
    {
        // The starter hole prefabs mark each cell with a "VacumTile" child under the hover effect.
        private const string CellMarkerPrefix = "VacumTile";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        [Header("Depth shading")]
        [Tooltip("How far down the wall gradient one cell goes, counted down the screen from the hole's far edge, so the cells of one row share a shade.")]
        [SerializeField, Range(0f, 0.5f)] private float shadePerCell = 0.2f;
        [SerializeField, Range(0f, 0.5f)] private float innerShade = 0.24f;

        [Header("Effects (children of the hole prefab)")]
        [SerializeField] private GameObject hintFx;
        [SerializeField] private GameObject hoverFx;

        [Header("Vacuum (hover): per outer edge of the hole, a light band, a curtain of streaks and sparkles")]
        [Tooltip("Soft-glow material for the streaks and sparkles (the starter particle textures are rocks).")]
        [SerializeField] private Material beamMaterial;
        [Tooltip("Streak trail material: soft across, constant along, so the whole trail stays lit.")]
        [SerializeField] private Material trailMaterial;
        [Tooltip("Flat quad material with an alpha gradient (opaque at the edge, clear outward) for the light band.")]
        [SerializeField] private Material bandMaterial;
        [Tooltip("Flat quad material with a radial alpha gradient from one corner, filling the band's gap at convex corners.")]
        [SerializeField] private Material cornerMaterial;
        [Tooltip("Cell side (a cell is 1): edges meet at the cell corners, so the outline has no gaps.")]
        [SerializeField] private float vacuumEdgeSize = 1f;
        [SerializeField] private float vacuumBeamHeight = 0.08f;
        [Tooltip("Streaks are born this far out of the edge and are pulled straight in to it.")]
        [SerializeField] private float vacuumReach = 0.4f;
        [Tooltip("Speed range of the pull toward the edge.")]
        [SerializeField] private Vector2 vacuumSpeed = new Vector2(1.1f, 1.6f);
        [Tooltip("How far streaks fan away from straight out (0 = parallel, 1 = any direction).")]
        [SerializeField, Range(0f, 1f)] private float vacuumSpread = 0.1f;
        [Tooltip("Head travel time plus how long the streak holds at the edge before its back end retracts toward it.")]
        [SerializeField] private Vector2 vacuumLifetime = new Vector2(0.85f, 1.1f);
        [Tooltip("Streaks per second per cell length of outer edge.")]
        [SerializeField] private float vacuumRate = 4f;
        [Tooltip("How far past the edge into the hole a streak head may go before it stops.")]
        [SerializeField] private float vacuumSinkDepth = 0.35f;
        [Tooltip("Downward speed the head picks up late in its travel, so it dips over the edge into the hole.")]
        [SerializeField] private float vacuumSinkSpeed = 1.2f;
        [SerializeField] private Vector2 vacuumBeamWidth = new Vector2(0.06f, 0.15f);
        [Tooltip("Share of the streak's lifetime its back end stays put. 1 = it holds at the birth point until the head has reached the edge and waited there.")]
        [SerializeField, Range(0f, 1f)] private float vacuumTrailRatio = 1f;
        [Tooltip("Blend of the streak colour from the hole colour (0) toward white (1).")]
        [SerializeField, Range(0f, 1f)] private float vacuumLighten = 0.55f;
        [Tooltip("Each streak's alpha is random between this and 1, so the curtain varies in brightness.")]
        [SerializeField, Range(0f, 1f)] private float vacuumAlphaMin = 0.6f;
        [Tooltip("The hovering block hides most of the top edge's streaks, so that edge emits this many times more.")]
        [SerializeField] private float topEdgeBoost = 1.5f;
        [Tooltip("Sideways sway of the streaks: the trail draws the head's wavy path, so they curl like wisps in a breeze.")]
        [SerializeField] private float vacuumWindStrength = 0.3f;
        [Tooltip("Curls per unit: higher gives tighter waves.")]
        [SerializeField] private float vacuumWindFrequency = 1.4f;
        [Tooltip("How fast the wind field drifts, so the curls keep moving.")]
        [SerializeField] private float vacuumWindScroll = 0.15f;
        [Tooltip("Top-edge streaks start this much further out, past the hovering block's overhang.")]
        [SerializeField] private float topEdgeOffset = 0f;

        [Tooltip("Crisp material for the sparkles, so they read as pinpoints.")]
        [SerializeField] private Material sparkleMaterial;
        [SerializeField] private float sparkleRate = 7f;
        [SerializeField] private Vector2 sparkleSize = new Vector2(0.025f, 0.06f);
        [SerializeField] private Vector2 sparkleSpeed = new Vector2(0.4f, 1.4f);
        [SerializeField] private Vector2 sparkleLifetime = new Vector2(0.25f, 0.5f);
        [SerializeField, Range(0f, 1f)] private float sparkleLighten = 0.75f;
        [SerializeField, Range(0f, 1f)] private float sparkleAlpha = 0.8f;
        [SerializeField] private float sparkleReach = 0.5f;

        [Tooltip("How far the light band reaches out of the edge.")]
        [SerializeField] private float bandDepth = 0.68f;
        [SerializeField] private float bandHeight = 0.02f;
        [SerializeField, Range(0f, 1f)] private float bandAlpha = 0.5f;
        [SerializeField, Range(0f, 1f)] private float bandLighten = 0.05f;
        [Tooltip("While hovered the hole pulses between its colour and this much toward white.")]
        [SerializeField, Range(0f, 1f)] private float vacuumGlow = 0.3f;
        [SerializeField] private float vacuumGlowPeriod = 0.45f;

        [Header("Consume reaction")]
        [SerializeField] private float punchScale = 0.08f;
        [SerializeField] private float punchDuration = 0.22f;
        [SerializeField] private float flashDuration = 0.08f;
        [SerializeField, Range(0f, 1f)] private float flashLighten = 0.7f;

        [Header("Close over")]
        [SerializeField] private Transform evenTileTemplate;
        [SerializeField] private Transform oddTileTemplate;
        [SerializeField] private float closeDelay = 0.5f;
        [SerializeField] private float tilePopDuration = 0.45f;
        [Tooltip("OutBack overshoot; 1.70 is DOTween's default, higher pops past full size further before settling.")]
        [SerializeField] private float tileOvershoot = 1f;
        [Tooltip("How a tile comes down into place; an Out ease slows into the floor instead of hitting it.")]
        [SerializeField] private Ease tileDropEase = Ease.OutCubic;
        [SerializeField] private float tileStagger = 0.08f;
        [Tooltip("When a tile's sound plays, as a share of its pop. The tile slows into place, so it looks landed well before the tween ends.")]
        [SerializeField, Range(0f, 1f)] private float tileSoundAt = 0.4f;
        [SerializeField] private float tileDropHeight = 0.6f;
        [SerializeField] private float sinkDepth = 0.6f;
        [Tooltip("Must not rise first (no Back/Elastic): the hole's rim is level with the tiles and would poke through them.")]
        [SerializeField] private Ease sinkEase = Ease.InQuad;

        private readonly List<Vector3> _cells = new List<Vector3>();
        private Sequence _sequence;
        private bool _hovered;
        private Material _material;
        private Mesh _shadedMesh;
        private Color _color;
        private Tween _glow;

        public Vector3 Center { get; private set; }
        public bool IsOpen { get; private set; } = true;
        public IReadOnlyList<Vector3> Cells => _cells;

        // The mesh's own UVs shade by wall depth, which leaves the long arm of a cross darker than its short arms.
        private void ShadeByScreenRow()
        {
            var filter = GetComponent<MeshFilter>();
            var cam = Camera.main;
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable || cam == null) return;

            var mesh = _shadedMesh = filter.mesh;
            var bounds = GetComponent<MeshRenderer>().bounds;
            var forward = cam.transform.forward;
            var slant = forward.z / Mathf.Max(0.01f, -forward.y); // how far a deeper point slides down the screen
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = mesh.uv;
            var top = 0f;
            foreach (var u in uv) top = Mathf.Max(top, u.y);
            for (var i = 0; i < uv.Length; i++)
            {
                if (Mathf.Abs(transform.TransformDirection(normals[i]).y) > 0.5f) continue; // the rim keeps its colour
                var point = transform.TransformPoint(vertices[i]);
                var row = bounds.max.z - point.z + (bounds.max.y - point.y) * slant;
                if (transform.TransformDirection(normals[i]).y < 0.5f)
                    uv[i].y = Mathf.Max(0.02f, top - innerShade - shadePerCell * row);
            }
            mesh.uv = uv;
        }

        private void Awake()
        {
            var sum = Vector3.zero;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(CellMarkerPrefix)) continue;
                _cells.Add(t.position);
                sum += t.position;
            }
            Center = _cells.Count > 0 ? sum / _cells.Count : transform.position;

            _material = GetComponent<MeshRenderer>().material;
            _color = _material.GetColor(BaseColor);
            ShadeByScreenRow();
            if (hoverFx != null) TuneVacuum(hoverFx.transform);

            SetActive(hintFx, false);
            SetActive(hoverFx, false);
        }

        private void OnDestroy()
        {
            Destroy(_shadedMesh);
            Destroy(_material);
        }

        public void SetHint(bool on) => SetActive(hintFx, on);

        public void SetHover(bool on)
        {
            if (_hovered == on) return;
            _hovered = on;
            SetActive(hoverFx, on);
            BlockHoleSfx.Instance?.SetVacuum(on);
            SetGlow(on);
            if (!on) return;
            _sequence?.Kill(true);
            _sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(transform.DOPunchScale(Vector3.one * punchScale * 0.5f, punchDuration * 0.6f, 6, 0.5f));
        }

        public void Consume()
        {
            IsOpen = false;
            SetHint(false);
            _hovered = false;
            _sequence?.Kill(true);
            SetGlow(false);
            SetActive(hoverFx, false);
            // Impact flash: the hole lights up toward white for a moment.
            _material.SetColor(BaseColor, Color.Lerp(_color, Color.white, flashLighten));
            _sequence = DOTween.Sequence().SetLink(gameObject)
                .Insert(0f, _material.DOColor(_color, BaseColor, flashDuration * 2f).SetEase(Ease.InQuad))
                .Append(transform.DOPunchScale(new Vector3(punchScale, 0f, punchScale), punchDuration, 5, 0.6f))
                .AppendInterval(closeDelay)
                .AppendCallback(CloseOver);
        }

        private void CloseOver()
        {
            var restY = transform.position.y;
            for (var i = 0; i < _cells.Count; i++)
            {
                var template = PickTemplate(_cells[i]);
                if (template == null) continue;

                var tile = Instantiate(template, template.parent);
                tile.name = "Tile_Closed_" + i;
                var target = new Vector3(_cells[i].x, template.position.y, _cells[i].z);
                tile.position = target + Vector3.up * tileDropHeight;
                tile.localScale = Vector3.zero;

                var delay = i * tileStagger;
                tile.DOScale(template.localScale, tilePopDuration).SetDelay(delay).SetEase(Ease.OutBack, tileOvershoot).SetLink(tile.gameObject);
                var index = i;
                tile.DOMove(target, tilePopDuration).SetDelay(delay).SetEase(tileDropEase).SetLink(tile.gameObject);
                DOVirtual.DelayedCall(delay + tilePopDuration * tileSoundAt, () => BlockHoleSfx.Instance?.TilePop(index), false)
                    .SetLink(tile.gameObject);
            }

            var total = (_cells.Count - 1) * tileStagger + tilePopDuration;
            transform.DOMoveY(restY - sinkDepth, total).SetEase(sinkEase).SetLink(gameObject)
                .OnComplete(() => gameObject.SetActive(false));
        }

        // The hole breathes light while it pulls, like the gate glowing in the reference.
        private void SetGlow(bool on)
        {
            _glow?.Kill();
            _material.SetColor(BaseColor, _color);
            if (!on) return;
            _glow = _material.DOColor(Color.Lerp(_color, Color.white, vacuumGlow), BaseColor, vacuumGlowPeriod * 0.5f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
        }

        // The starter vacuum drops white streaks straight down, which reads as dots from the top-down camera.
        // Instead, like a lit gate: every outer edge of the hole gets a soft light band reaching out of it, a curtain of
        // thin streaks pulled in to the edge and a few sparkles drawn in with them. Edges shared by two cells of the hole get nothing.
        private void TuneVacuum(Transform root)
        {
            // The starter prefabs don't hold one system per cell, so walk the cells and copy the first system.
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            if (systems.Length == 0) return;
            var template = systems[0].gameObject;
            foreach (var cell in _cells)
            {
                foreach (var side in Sides)
                {
                    if (HasCell(cell + side)) continue;
                    var next = new Vector3(side.z, 0f, -side.x);
                    // Collinear outer edges of neighbouring cells form one straight run, built once from its first cell,
                    // so a 1x2 hole gets one long edge instead of two 1x1 ones.
                    if (!IsOuterEdge(cell - next, side)) BuildEdgeRun(root, template, cell, side, next);

                    // A convex corner: this edge and the next one round are both outer, and the bands leave a wedge between them.
                    if (HasCell(cell + next)) continue;
                    AddCorner(root, cell, side, next);
                    TuneCornerStreaks(Copy(template, root), cell, side, next);
                }
            }
            foreach (var ps in systems) ps.gameObject.SetActive(false);

            // The starter ActiveFX mesh has no material and renders as Unity's error magenta.
            var rim = root.Find("ActiveFX");
            if (rim != null) rim.gameObject.SetActive(false);
        }

        private bool IsOuterEdge(Vector3 cell, Vector3 side) => HasCell(cell) && !HasCell(cell + side);

        private void BuildEdgeRun(Transform root, GameObject template, Vector3 first, Vector3 side, Vector3 along)
        {
            var count = 1;
            while (IsOuterEdge(first + along * count, side)) count++;
            var middle = first + along * ((count - 1) * 0.5f);
            var length = count * vacuumEdgeSize;
            AddBand(root, middle, side, length);
            TuneStreaks(Copy(template, root), middle, side, length);
            TuneSparkles(Copy(template, root), middle, side, length);
        }

        private static ParticleSystem Copy(GameObject template, Transform root)
        {
            var copy = Instantiate(template, root);
            copy.SetActive(true);
            return copy.GetComponent<ParticleSystem>();
        }

        private bool HasCell(Vector3 at)
        {
            foreach (var c in _cells)
                if (Mathf.Abs(c.x - at.x) < 0.25f && Mathf.Abs(c.z - at.z) < 0.25f) return true;
            return false;
        }

        // A flat quad lying on the board just outside the edge; its texture's v runs outward, so the gradient fades away from the hole.
        private void AddBand(Transform root, Vector3 cell, Vector3 side, float length)
        {
            if (bandMaterial == null) return;
            var quad = AddFlatQuad(root, "EdgeBand",
                cell + side * (vacuumEdgeSize + bandDepth) * 0.5f, Quaternion.LookRotation(Vector3.down, side),
                new Vector3(length, bandDepth, 1f), bandMaterial);
            Tint(quad, bandLighten, bandAlpha);
        }

        // A quad lying flat on the board (Unity's quad faces -Z, so Z points down); its texture's v runs along local Y.
        private MeshRenderer AddFlatQuad(Transform root, string name, Vector3 at, Quaternion rotation, Vector3 scale, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root, false);
            quad.transform.SetPositionAndRotation(at + Vector3.up * bandHeight, rotation);
            quad.transform.localScale = scale;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        private void Tint(Renderer renderer, float lighten, float alpha)
        {
            var tint = Color.Lerp(_color, Color.white, lighten);
            tint.a = alpha;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, tint);
            renderer.SetPropertyBlock(block);
        }

        private void AddCorner(Transform root, Vector3 cell, Vector3 a, Vector3 b)
        {
            if (cornerMaterial == null) return;
            var half = vacuumEdgeSize * 0.5f;
            var corner = cell + (a + b) * half;
            // The quad's local X runs along a and Y along b, so its uv (0,0) corner sits on the hole's corner.
            var rotation = Quaternion.LookRotation(Vector3.down, b);
            var mirror = Vector3.Dot(rotation * Vector3.right, a) < 0f ? -1f : 1f;
            var quad = AddFlatQuad(root, "EdgeCorner", corner + (a + b) * (bandDepth * 0.5f), rotation,
                new Vector3(bandDepth * mirror, bandDepth, 1f), cornerMaterial);
            Tint(quad, bandLighten, bandAlpha);
        }

        // An Edge shape emits along its local Y, so the system stands on the edge with Y pointing out of the hole.
        private void PlaceOnEdge(ParticleSystem ps, Vector3 cell, Vector3 side, float height, float length)
        {
            ps.name = "Edge" + ps.name;
            ps.transform.SetPositionAndRotation(cell + side * (vacuumEdgeSize * 0.5f) + Vector3.up * height,
                Quaternion.LookRotation(Vector3.up, side));
            ps.transform.localScale = Vector3.one;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.SingleSidedEdge;
            shape.radius = length * 0.5f;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = Vector3.one;
            shape.randomDirectionAmount = vacuumSpread;
            shape.randomPositionAmount = 0.15f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = false;
            KillOnEdge(ps);
        }

        // An invisible plane on the edge line (the system's own transform: Y points out of the hole) that kills
        // whatever reaches it, so the inward pull never carries a particle into the hole.
        private static void KillOnEdge(ParticleSystem ps)
        {
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, ps.transform);
            collision.lifetimeLoss = 1f;
            collision.bounce = 0f;
            collision.dampen = 1f;
            collision.radiusScale = 0.01f;
        }

        // Born out at the given distance and pulled toward the edge (negative speed along the edge's outward Y).
        private static void PullInFrom(ParticleSystem ps, float reach, Vector2 speed)
        {
            var shape = ps.shape;
            shape.position = new Vector3(0f, reach, 0f);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(-speed.y, -speed.x);
        }

        private void TuneStreaks(ParticleSystem ps, Vector3 cell, Vector3 side, float length)
        {
            ps.name = "Streaks";
            PlaceOnEdge(ps, cell, side, vacuumBeamHeight, length);
            // The head stops on the edge instead of dying there, and holds while the trail behind it is drawn in.
            var collision = ps.collision;
            collision.lifetimeLoss = 0f;
            // The stop plane sits a little inside the hole (local -Y), so heads cross the edge before they halt.
            var stop = new GameObject("StopPlane").transform;
            stop.SetParent(ps.transform, false);
            stop.localPosition = new Vector3(0f, -vacuumSinkDepth, 0f);
            collision.SetPlane(0, stop);
            // Late in the travel the head dips down (local -Z), falling over the edge into the hole.
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // Zero as curves, not constants: Unity wants x, y and z in the same mode, and z below is a curve.
            var still = AnimationCurve.Constant(0f, 1f, 0f);
            velocity.x = new ParticleSystem.MinMaxCurve(1f, still);
            velocity.y = new ParticleSystem.MinMaxCurve(1f, still);
            // The starter vacuum prefab pulls radially to the system's centre: that would gather every streak to the edge's middle.
            velocity.radial = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            velocity.speedModifier = new ParticleSystem.MinMaxCurve(1f);
            velocity.z = new ParticleSystem.MinMaxCurve(vacuumSinkSpeed, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.28f, 0f), new Keyframe(0.45f, -1f), new Keyframe(1f, -1f)));
            var main = ps.main;
            main.startLifetime = Range(vacuumLifetime);
            main.startSize = Range(vacuumBeamWidth);
            var streak = Color.Lerp(_color, Color.white, vacuumLighten);
            var faint = streak;
            faint.a = vacuumAlphaMin;
            main.startColor = new ParticleSystem.MinMaxGradient(faint, streak);

            var emission = ps.emission;
            var top = side == Vector3.forward;
            emission.rateOverTime = vacuumRate * (length / vacuumEdgeSize) * (top ? topEdgeBoost : 1f);
            PullInFrom(ps, vacuumReach + (top ? topEdgeOffset : 0f), vacuumSpeed);

            var size = ps.sizeOverLifetime;
            size.enabled = false;

            // Local X runs along the edge, Y out of it, Z up: no Z, or the curl would sink into the floor.
            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = vacuumWindStrength;
            noise.strengthY = vacuumWindStrength * 0.3f; // along the streak: mostly sideways sway, little push back toward the hole
            noise.strengthZ = 0f;
            noise.frequency = vacuumWindFrequency;
            noise.scrollSpeed = vacuumWindScroll;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            // No fade over life: the trail inherits the head's colour, and it disappears by retracting, not by fading.
            var color = ps.colorOverLifetime;
            color.enabled = false;
            SetRenderer(ps, ParticleSystemRenderMode.Billboard, 1f, beamMaterial);

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = vacuumTrailRatio;
            trails.minVertexDistance = 0.02f;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.sizeAffectsWidth = true;
            trails.inheritParticleColor = true;
            // The head dies on the edge; the trail then expires oldest point first, so it retracts from the back into the edge.
            trails.dieWithParticles = false;
            trails.worldSpace = false;
            // Like a lit gate: thick and bright at the head (the end nearest the edge), a fading needle behind it.
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var glow = new Gradient();
            glow.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trails.colorOverTrail = glow;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.trailMaterial = trailMaterial;
            // Trails only: the particle's own quad would be a blob on the head.
            renderer.maxParticleSize = 0f;
        }

        // Streaks drawn in over the 90° arc of a convex corner, so the curtain wraps it like the band does.
        private void TuneCornerStreaks(ParticleSystem ps, Vector3 cell, Vector3 a, Vector3 b)
        {
            TuneStreaks(ps, cell, a, vacuumEdgeSize);
            ps.name = "CornerStreaks";
            // Local X along a, Y along b: a Circle arc of 90° from +X sweeps exactly from a round to b.
            ps.transform.SetPositionAndRotation(cell + (a + b) * (vacuumEdgeSize * 0.5f) + Vector3.up * vacuumBeamHeight,
                Quaternion.LookRotation(Vector3.Cross(a, b), b));
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = vacuumReach;
            shape.radiusThickness = 0f;
            shape.arc = 90f;
            shape.position = Vector3.zero;
            shape.randomDirectionAmount = 0f;
            shape.randomPositionAmount = 0f;
            // Inward from the arc to the corner; the kill plane (normal b) sits on the corner.
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(-vacuumSpeed.y, -vacuumSpeed.x);
            var emission = ps.emission;
            emission.rateOverTime = vacuumRate * 0.3f;
        }

        private void TuneSparkles(ParticleSystem ps, Vector3 cell, Vector3 side, float length)
        {
            ps.name = "Sparkles";
            PlaceOnEdge(ps, cell, side, bandHeight * 2f, length);
            var main = ps.main;
            main.startLifetime = Range(sparkleLifetime);
            main.startSize = Range(sparkleSize);
            PullInFrom(ps, sparkleReach, sparkleSpeed);
            main.startColor = Color.Lerp(_color, Color.white, sparkleLighten);

            var emission = ps.emission;
            emission.rateOverTime = sparkleRate * (length / vacuumEdgeSize);

            // Twinkle: pop in, shrink away.
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));

            SetFade(ps, 0.2f, sparkleAlpha);
            SetRenderer(ps, ParticleSystemRenderMode.Billboard, 1f, sparkleMaterial);
        }

        private static ParticleSystem.MinMaxCurve Range(Vector2 r) => new ParticleSystem.MinMaxCurve(r.x, r.y);

        private static void SetFade(ParticleSystem ps, float peakAt, float peakAlpha)
        {
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, peakAt), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
        }

        private static void SetRenderer(ParticleSystem ps, ParticleSystemRenderMode mode, float lengthScale, Material material)
        {
            var trails = ps.trails;
            trails.enabled = false;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.lengthScale = lengthScale;
            renderer.velocityScale = 0f;
            if (material != null) renderer.sharedMaterial = material;
        }

        // Floor tiles alternate two materials in a checkerboard; match the cell's parity.
        private Transform PickTemplate(Vector3 cell)
        {
            if (evenTileTemplate == null || oddTileTemplate == null) return evenTileTemplate != null ? evenTileTemplate : oddTileTemplate;
            var even = ParityOf(evenTileTemplate.position);
            return ParityOf(cell) == even ? evenTileTemplate : oddTileTemplate;
        }

        // Tile centres sit on x = n + 0.5, z = n. Rounded, not floored: a cell read from a transform can be 4.9999.
        private static int ParityOf(Vector3 p) => (Mathf.RoundToInt(p.x - 0.5f) + Mathf.RoundToInt(p.z)) & 1;

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
