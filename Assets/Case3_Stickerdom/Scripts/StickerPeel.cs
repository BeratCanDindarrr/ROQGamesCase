using UnityEngine;

namespace RoqCase.Stickerdom
{
    // Replaces the sticker's SpriteRenderer with a grid mesh and bends it around a moving fold line,
    // like tape peeled off a surface: the peeled part rolls around a small cylinder, then leaves at LiftAngle.
    [RequireComponent(typeof(SpriteRenderer))]
    public class StickerPeel : MonoBehaviour
    {
        [SerializeField] private Material peelMaterial;
        [SerializeField, Range(4, 64)] private int gridResolution = 32;
        [Tooltip("Radius of the roll at the fold line, in sprite (unscaled) units.")]
        [SerializeField] private float curlRadius = 0.55f;
        [Tooltip("How much darker the surface gets where it faces sideways in the roll.")]
        [SerializeField, Range(0f, 1f)] private float curlShade = 0.5f;
        [Tooltip("Strength of the reflection along the moving fold.")]
        [SerializeField, Range(0f, 0.5f)] private float ridgeHighlight = 0.3f;
        [Tooltip("How much darker the flap gets toward its free edge.")]
        [SerializeField, Range(0f, 0.5f)] private float lipFalloff = 0.12f;
        [Tooltip("Shadow the folded flap's edge casts on the surface beyond it.")]
        [SerializeField, Range(0f, 1f)] private float lipShadow = 0.5f;
        [SerializeField] private float lipShadowWidth = 0.5f;

        [Tooltip("Roll radius of the free-end flex, in sprite units: large = a soft paper bend.")]
        [SerializeField] private float tipRadius = 1.2f;

        [Header("Drop shadow")]
        [SerializeField] private Color shadowColor = new Color(0.08f, 0.08f, 0.12f, 0.35f);
        [SerializeField] private Vector2 restShadowOffset = new Vector2(0.06f, -0.08f);

        // 0 = flat on the surface, 1 = fold line has crossed the whole sticker.
        public float Progress { get => _progress; set { _progress = value; _dirty = true; } }
        // Progress at which the fold line reaches the visible outline; below it only transparent corner is peeled.
        public float VisibleStart => Mathf.InverseLerp(_sMin, _sMax, Mathf.Min(_edgeS));
        // Angle (deg) at which the peeled flap leaves the surface after the roll.
        public float LiftAngle { get => _liftAngle; set { _liftAngle = value; _dirty = true; } }
        public float CurlRadius { get => curlRadius; set { curlRadius = Mathf.Max(value, 0.01f); _dirty = true; } }
        // Free-end flex on the unpeeled side (paper swinging while carried): where it starts (0..1 along
        // the peel direction) and how far it bends (deg, either way).
        public float TipStart { get => _tipStart; set { _tipStart = value; _dirty = true; } }
        public float TipAngle { get => _tipAngle; set { _tipAngle = value; _dirty = true; } }
        // Multiplier on the flap edge's shadow over the flat part (faded out while laying down).
        public float LipShadowScale { get => _lipShadowScale; set { _lipShadowScale = value; _dirty = true; } }
        // Light band crossing the front: 0 and 1 are both off the sticker. Width and strength are on the material.
        public float ShineProgress { get => _frontMat.GetFloat(ShineProgressId); set => _frontMat.SetFloat(ShineProgressId, value); }
        // Colour of the paper's back, seen where it is folded or rolled over.
        // Multiplies the front's colour (dark = a sticker lying under another one).
        public Color Tint { get => _frontMat.GetColor("_Tint"); set => _frontMat.SetColor("_Tint", value); }
        public Color BackColor { set => _frontMat.SetColor("_BackColor", value); }
        // Fades the paper and its drop shadow together.
        public float Alpha
        {
            get => _frontMat.GetColor("_Tint").a;
            set
            {
                _frontMat.SetColor("_Tint", new Color(1f, 1f, 1f, value));
                // See-through paper must not hide its own folds behind the depth buffer (it shows as stripes).
                _frontMat.SetFloat("_ZWrite", value < 1f ? 0f : 1f);
                _shadowMat.SetColor("_Tint", new Color(shadowColor.r, shadowColor.g, shadowColor.b, shadowColor.a * value));
            }
        }
        // World-space offset of the drop shadow from the sticker.
        public Vector2 ShadowOffset { get; set; }
        public MeshRenderer Renderer { get; private set; }
        public MeshRenderer ShadowRenderer { get; private set; }

        private static readonly int ShineProgressId = Shader.PropertyToID("_ShineProgress");

        private Mesh _mesh;
        private Sprite _bakedSprite;
        private Vector3[] _rest;
        private Vector3[] _bent;
        private Color[] _colors;
        private float[] _edgeS;
        private Vector2[] _outline; // the sprite's tight mesh
        private ushort[] _outlineTris;
        private Vector2 _peelDir = Vector2.up;
        private float _sMin, _sMax;
        private float _tipStart = 1f, _tipAngle;
        private float _progress, _liftAngle;
        private float _lipShadowScale = 1f;
        private bool _dirty = true;
        private Material _frontMat, _shadowMat;
        private Transform _shadow;

        // A peelable sheet made at runtime (e.g. from a baked sprite); built inactive so Awake sees its sprite and material.
        private static StickerPeel Create(string objectName, Sprite sprite, Material material, int sortingOrder, Vector3 position, int resolution)
        {
            var go = new GameObject(objectName);
            go.SetActive(false);
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            var peel = go.AddComponent<StickerPeel>();
            peel._bakedSprite = sprite;
            peel.peelMaterial = material;
            peel.gridResolution = resolution;
            go.SetActive(true);
            return peel;
        }

        // Unused layer the parts sit on only for the one render that bakes them into a sprite.
        private const int BakeLayer = 31;

        // Renders the parts as they look right now into one sprite over area and wraps it in a peelable mesh,
        // so separate sprites and text bend as a single piece of paper. Remove it with Discard.
        public static StickerPeel Bake(string bakedName, Renderer[] parts, Bounds area, Vector2 pivot, Color edge,
            Material material, int sortingOrder, int resolution, float pixelsPerUnit)
        {
            var texture = Capture(parts, area, edge, pixelsPerUnit);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            var position = new Vector3(Mathf.Lerp(area.min.x, area.max.x, pivot.x), Mathf.Lerp(area.min.y, area.max.y, pivot.y), parts[0].transform.position.z);
            return Create(bakedName, sprite, material, sortingOrder, position, resolution);
        }

        // CPU pixels only. The caller owns the texture and uploads it only for a visible sheet.
        internal static Texture2D Capture(Renderer[] parts, Bounds area, Color edge, float pixelsPerUnit)
        {
            var width = Mathf.Max(1, Mathf.CeilToInt(area.size.x * pixelsPerUnit));
            var height = Mathf.Max(1, Mathf.CeilToInt(area.size.y * pixelsPerUnit));
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var cam = new GameObject("BakeCamera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = area.extents.y;
            cam.aspect = (float)width / height;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            cam.transform.position = new Vector3(area.center.x, area.center.y, area.center.z - 10f);
            cam.allowHDR = false; // an HDR target has no alpha channel
            cam.allowMSAA = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(edge.r, edge.g, edge.b, 0f); // soft edges blend toward their own colour, not black
            cam.cullingMask = 1 << BakeLayer;
            cam.targetTexture = rt;

            var layers = new int[parts.Length];
            var shown = new bool[parts.Length];
            var previous = RenderTexture.active;
            var changed = 0;
            Texture2D texture = null;
            try
            {
                for (var i = 0; i < parts.Length; i++)
                {
                    layers[i] = parts[i].gameObject.layer;
                    shown[i] = parts[i].enabled;
                    changed++;
                    parts[i].gameObject.layer = BakeLayer;
                    parts[i].enabled = true;
                }
                cam.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                return texture;
            }
            catch
            {
                Destroy(texture);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(cam.gameObject);
                for (var i = changed - 1; i >= 0; i--)
                {
                    if (parts[i] == null) continue;
                    parts[i].gameObject.layer = layers[i];
                    parts[i].enabled = shown[i];
                }
            }
        }

        // Destroys a baked sheet together with the sprite and texture made for it.
        public void Discard() => Destroy(gameObject);

        private void Awake()
        {
            var sprite = GetComponent<SpriteRenderer>();
            BuildMesh(sprite.sprite);
            Renderer = CreateLayer("PeelMesh", out _frontMat, sprite.sortingOrder);
            _frontMat.SetTexture("_MainTex", sprite.sprite.texture);

            ShadowRenderer = CreateLayer("PeelShadow", out _shadowMat, sprite.sortingOrder - 1);
            _shadowMat.SetTexture("_MainTex", sprite.sprite.texture);
            _shadowMat.SetColor("_Tint", shadowColor);
            _shadowMat.SetFloat("_Fill", 1f);
            _shadowMat.SetFloat("_ZWrite", 0f);
            _shadowMat.SetFloat("_StencilRef", 1f);
            _shadowMat.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            _shadowMat.SetFloat("_StencilOp", (float)UnityEngine.Rendering.StencilOp.Replace);
            _shadow = ShadowRenderer.transform;
            ShadowOffset = restShadowOffset;

            sprite.enabled = false;
        }

        private void OnDestroy()
        {
            // A replay can interrupt the sheet before Discard. Imported sticker sprites are shared.
            if (_bakedSprite != null)
            {
                Destroy(_bakedSprite.texture);
                Destroy(_bakedSprite);
            }
            Destroy(_mesh);
            Destroy(_frontMat);
            Destroy(_shadowMat);
        }

        // Direction (world) the fold line travels in; peeling starts from the opposite edge.
        public void SetPeelDirection(Vector2 worldDir)
        {
            var local = transform.InverseTransformDirection(worldDir);
            SetPeelDirectionLocal(new Vector2(local.x, local.y));
        }

        // Same, in the sticker's own space (independent of its current rotation).
        public void SetPeelDirectionLocal(Vector2 localDir)
        {
            _peelDir = localDir.normalized;
            _sMin = float.MaxValue;
            _sMax = float.MinValue;
            foreach (var v in _rest)
            {
                var s = Vector2.Dot(v, _peelDir);
                _sMin = Mathf.Min(_sMin, s);
                _sMax = Mathf.Max(_sMax, s);
            }
            FindVisibleEdge();
            _dirty = true;
        }

        private void LateUpdate()
        {
            // Shadow is offset in world space so it stays below-right however the sticker rotates.
            var offset = transform.InverseTransformVector(new Vector3(ShadowOffset.x, ShadowOffset.y, 0f));
            _shadow.localPosition = new Vector3(offset.x, offset.y, 0.01f);
            if (!_dirty) return;
            _dirty = false;
            Bend();
        }

        private void Bend()
        {
            var line = Mathf.Lerp(_sMin, _sMax, _progress);
            var alpha = _liftAngle * Mathf.Deg2Rad;
            var arc = curlRadius * Mathf.Abs(alpha);
            var flapLength = Mathf.Max(line - _sMin - arc, 0.001f);
            var tipLine = Mathf.Lerp(_sMin, _sMax, _tipStart);
            var tipAlpha = _tipAngle * Mathf.Deg2Rad;

            for (var i = 0; i < _rest.Length; i++)
            {
                Vector2 v = _rest[i];
                var s = Vector2.Dot(v, _peelDir);
                var u = line - s; // distance already peeled past this vertex
                if (u <= 0f || alpha == 0f)
                {
                    var lip = LipShade(s, line, _edgeS[i], alpha);
                    var w = s - tipLine; // how far past the tip bend line, on the unpeeled side
                    if (w > 0f && tipAlpha != 0f)
                    {
                        // Mirror of the peel fold: the free end flexes the other way, around a soft roll.
                        Fold(-tipLine, w, tipAlpha, tipRadius, out var tsp, out var tz, out var tAngle);
                        var tp = v + _peelDir * (-tsp - s);
                        _bent[i] = new Vector3(tp.x, tp.y, tz);
                        _colors[i] = Gray((1f - lip) * (1f - curlShade * 0.6f * Mathf.Abs(Mathf.Sin(tAngle))));
                        continue;
                    }
                    _bent[i] = v;
                    _colors[i] = Gray(1f - lip);
                    continue;
                }

                Fold(line, u, alpha, out var sp, out var z, out var angle);
                var p = v + _peelDir * (sp - s);
                _bent[i] = new Vector3(p.x, p.y, z);

                var a = Mathf.Abs(angle);
                var shade = 1f - curlShade * Mathf.Sin(a); // trough where the roll faces sideways
                shade *= 1f - lipFalloff * Mathf.Clamp01((u - arc) / flapLength);
                _colors[i] = Gray(shade);
                // Only the curved arc reflects light. The straight flap shares its last angle.
                if (u < arc)
                {
                    var ridge = Mathf.Sin(2f * a);
                    _colors[i].a = 1f - ridgeHighlight * ridge * ridge;
                }
            }

            _mesh.vertices = _bent;
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();
        }

        // Shadow on the flat part at s from the flap's free edge, which rested at edgeS. It weakens with the
        // edge's own angle, so it is gone by the time the paper has rolled flat.
        private float LipShade(float s, float line, float edgeS, float alpha)
        {
            if (line <= edgeS) return 0f;
            Fold(line, line - edgeS, alpha, out var lipS, out _, out var angle);
            var weight = Mathf.Clamp01((Mathf.Abs(angle) - Mathf.PI * 0.5f) / (Mathf.PI * 0.5f));
            var past = Mathf.Max(s - lipS, 0f); // under the flap stays dark, so no gap opens at its edge
            return lipShadow * _lipShadowScale * weight * Mathf.Clamp01(1f - past / Mathf.Max(lipShadowWidth, 0.001f));
        }

        // For every grid vertex: where the visible outline (not the sprite's transparent corner) starts along
        // the peel direction, on the line through that vertex.
        private void FindVisibleEdge()
        {
            var side = new Vector2(-_peelDir.y, _peelDir.x);
            for (var i = 0; i < _rest.Length; i++)
            {
                var t = Vector2.Dot(_rest[i], side);
                var edge = float.MaxValue;
                for (var k = 0; k < _outlineTris.Length; k++)
                {
                    var a = _outline[_outlineTris[k]];
                    var b = _outline[_outlineTris[k % 3 == 2 ? k - 2 : k + 1]];
                    var ta = Vector2.Dot(a, side);
                    var tb = Vector2.Dot(b, side);
                    if (t < Mathf.Min(ta, tb) || t > Mathf.Max(ta, tb)) continue;
                    edge = Mathf.Min(edge, Vector2.Dot(Vector2.Lerp(a, b, Mathf.InverseLerp(ta, tb, t)), _peelDir));
                }
                _edgeS[i] = edge;
            }
        }

        // Where a point peeled u past the fold line ends up: rolled around the cylinder, then straight at alpha.
        private void Fold(float line, float u, float alpha, out float sp, out float z, out float angle) =>
            Fold(line, u, alpha, curlRadius, out sp, out z, out angle);

        private static void Fold(float line, float u, float alpha, float r, out float sp, out float z, out float angle)
        {
            var sign = Mathf.Sign(alpha);
            var arc = r * Mathf.Abs(alpha);
            if (u < arc)
            {
                angle = u / r * sign;
                sp = line - r * Mathf.Sin(Mathf.Abs(angle));
                z = -r * (1f - Mathf.Cos(angle));
                return;
            }
            angle = alpha;
            var rest = u - arc;
            sp = line - r * Mathf.Sin(Mathf.Abs(alpha)) - rest * Mathf.Cos(alpha);
            z = -r * (1f - Mathf.Cos(alpha)) - rest * Mathf.Sin(alpha);
        }

        private static Color Gray(float v) => new Color(v, v, v, 1f);

        private void BuildMesh(Sprite sprite)
        {
            var n = gridResolution;
            var b = sprite.bounds;
            var tex = sprite.texture;
            var rect = sprite.textureRect;
            var count = (n + 1) * (n + 1);
            _rest = new Vector3[count];
            _bent = new Vector3[count];
            _colors = new Color[count];
            _edgeS = new float[count];
            _outline = sprite.vertices;
            _outlineTris = sprite.triangles;
            var uvs = new Vector2[count];

            for (var y = 0; y <= n; y++)
            for (var x = 0; x <= n; x++)
            {
                var t = new Vector2((float)x / n, (float)y / n);
                var i = y * (n + 1) + x;
                _rest[i] = new Vector3(Mathf.Lerp(b.min.x, b.max.x, t.x), Mathf.Lerp(b.min.y, b.max.y, t.y), 0f);
                uvs[i] = new Vector2((rect.x + t.x * rect.width) / tex.width, (rect.y + t.y * rect.height) / tex.height);
                _colors[i] = Color.white;
            }

            var tris = new int[n * n * 6];
            var k = 0;
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var i = y * (n + 1) + x;
                tris[k++] = i; tris[k++] = i + n + 1; tris[k++] = i + 1;
                tris[k++] = i + 1; tris[k++] = i + n + 1; tris[k++] = i + n + 2;
            }

            _mesh = new Mesh { name = name + "_Peel", vertices = _rest, uv = uvs, colors = _colors, triangles = tris };
            _mesh.MarkDynamic();
            System.Array.Copy(_rest, _bent, count);
        }

        private MeshRenderer CreateLayer(string layerName, out Material mat, int sortingOrder)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mat = new Material(peelMaterial);
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortingOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }
    }
}
