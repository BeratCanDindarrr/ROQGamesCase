using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // Lights the grid cells a dragged block has just left: each glows, holds, then fades out slowly.
    // One per scene; the block reaches it through Instance.
    public class CellTrail : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private Material glowMaterial;
        [Tooltip("Above the floor tiles' top, so the glow does not fight with them.")]
        [SerializeField] private float height = 0.04f;
        [SerializeField] private float cellSize = 1f;
        [SerializeField, Range(0f, 1f)] private float alpha = 0.5f;
        [SerializeField] private float fadeInDuration = 0.1f;
        [SerializeField] private float holdDuration = 0.05f;
        [SerializeField] private float fadeOutDuration = 0.5f;

        private class Glow
        {
            public Material Material;
            public Sequence Sequence;
        }

        private readonly Dictionary<Vector2Int, Glow> _glows = new Dictionary<Vector2Int, Glow>();

        public static CellTrail Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var glow in _glows.Values) Destroy(glow.Material);
        }

        public void Light(Vector3 cell, Color color)
        {
            if (glowMaterial == null) return;
            // Cell centres sit on half units, so doubling keeps neighbouring cells apart after rounding.
            var key = new Vector2Int(Mathf.RoundToInt(cell.x * 2f), Mathf.RoundToInt(cell.z * 2f));
            if (!_glows.TryGetValue(key, out var glow))
            {
                glow = new Glow { Material = AddQuad(cell) };
                _glows.Add(key, glow);
            }

            // A cell crossed again while still lit picks up from its current brightness, in the new block's colour.
            color.a = glow.Material.GetColor(ColorId).a;
            glow.Material.SetColor(ColorId, color);
            glow.Sequence?.Kill();
            glow.Sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(glow.Material.DOFade(alpha, ColorId, fadeInDuration).SetEase(Ease.OutQuad))
                .AppendInterval(holdDuration)
                .Append(glow.Material.DOFade(0f, ColorId, fadeOutDuration).SetEase(Ease.InOutSine));
        }

        private Material AddQuad(Vector3 cell)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CellGlow";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            // Unity's quad faces -Z; turned to lie flat on the floor.
            quad.transform.SetPositionAndRotation(new Vector3(cell.x, height, cell.z), Quaternion.Euler(90f, 0f, 0f));
            quad.transform.localScale = new Vector3(cellSize, cellSize, 1f);

            var quadRenderer = quad.GetComponent<MeshRenderer>();
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadRenderer.sharedMaterial = glowMaterial;
            // Own copy per cell, so each fades on its own; starts dark.
            var material = quadRenderer.material;
            var color = material.GetColor(ColorId);
            color.a = 0f;
            material.SetColor(ColorId, color);
            return material;
        }
    }
}
