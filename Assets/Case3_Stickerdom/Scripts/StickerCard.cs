using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace RoqCase.Stickerdom
{
    // An empty card takes whichever category comes next and counts that category's stickers. As the first one
    // touches down the name label hops in as a roll at the left and snaps open, and the counter pops in; once
    // every sticker of the category is on it the label rolls back up, hops and fades while the card's surface
    // peels off with the stickers on it and flies out, leaving the card empty again.
    public class StickerCard : MonoBehaviour
    {
        // Unused layer the parts sit on only for the one render that bakes them into a sprite.
        private const int BakeLayer = 31;

        [SerializeField] private Material peelMaterial;
        [Tooltip("Resolution of the baked label and surface (the screen shows ~70 px per unit).")]
        [SerializeField] private float bakePixelsPerUnit = 140f;
        [Tooltip("Mesh cells across the label: enough for the small roll to read as round.")]
        [SerializeField] private int labelResolution = 96;
        [SerializeField] private int sheetResolution = 32;

        [Header("Label (hidden until a sticker claims the card)")]
        [SerializeField] private SpriteRenderer titleTab;
        [SerializeField] private TMP_Text title;
        [Tooltip("Radius of the rolled-up label, in world units.")]
        [SerializeField] private float rollRadius = 0.16f;
        [Tooltip("Arrival: on touch-down the roll scales up and fades in while hopping in from this offset, as if it jumped onto the card.")]
        [SerializeField] private Vector2 labelPopFrom = new Vector2(-0.7f, -0.5f);
        [SerializeField] private float labelPopJump = 0.9f;
        [SerializeField] private float labelPopDuration = 0.35f;
        [Tooltip("Action: the landed roll opens to the right at the pace of the sticker's lay-down.")]
        [SerializeField] private float labelUnrollDuration = 0.8f;
        [SerializeField] private Ease labelUnrollEase = Ease.InOutSine;
        [Tooltip("Exit: the label rolls back up to the left while the surface peels, at the same pace.")]
        [SerializeField] private float labelRollDuration = 0.65f;
        [SerializeField] private Ease labelRollEase = Ease.InQuad;
        [Tooltip("Follow-through: the roll hops a little to the left and fades out in the air.")]
        [SerializeField] private Vector2 labelHopOffset = new Vector2(-0.7f, 0f);
        [SerializeField] private float labelHopHeight = 0.45f;
        [SerializeField] private float labelHopDuration = 0.5f;
        [Tooltip("The roll shows the label's back: its own colour, this much darker.")]
        [SerializeField, Range(0f, 1f)] private float labelBackShade = 0.82f;

        [Header("Surface (ripped off with the sticker; direction and throw are set per card)")]
        [SerializeField] private SpriteRenderer surface;
        [SerializeField] private TMP_Text counter;
        [SerializeField] private SpriteRenderer counterBadge;
        [SerializeField] private Vector2 sheetPeelDirection = new Vector2(-1f, 1f);
        [SerializeField] private float sheetCurlRadius = 0.45f;
        [SerializeField] private float sheetLiftAngle = 175f;
        [Tooltip("Time for the first corner to curl up. Corner, duration and ease mirror the sticker's own peel so both read as one hand.")]
        [SerializeField] private float sheetCornerDuration = 0.09f;
        [Tooltip("How far the fold line crosses the surface before it lets go (1 = ripped off completely).")]
        [SerializeField, Range(0.1f, 1f)] private float sheetPeelProgress = 1f;
        [SerializeField] private float sheetPeelDuration = 0.65f;
        [SerializeField] private Ease sheetPeelEase = Ease.InQuad;
        [Tooltip("Follow-through: torn off, it is thrown away; starts this long before the peel ends so the rip carries into the throw.")]
        [SerializeField] private float flyOverlap = 0.12f;
        [SerializeField] private Vector2 flyOffset = new Vector2(-3f, 11f);
        [SerializeField] private float flyDuration = 0.6f;
        [SerializeField] private Ease flyEase = Ease.OutSine;
        [SerializeField] private float flyTilt = 70f;
        [Tooltip("The curl loosens to this much of the surface and this angle as it tumbles away.")]
        [SerializeField, Range(0f, 1f)] private float flyProgress = 0.8f;
        [SerializeField] private float flyLiftAngle = 140f;
        [SerializeField] private Vector2 flyShadowOffset = new Vector2(0.35f, -0.45f);
        [SerializeField] private int sheetSortingOrder = 45;
        [SerializeField] private int airborneSortingOrder = 100;

        public bool Occupied { get; private set; }
        public TMP_Text Counter => counter;
        public SpriteRenderer CounterBadge => counterBadge;

        private Renderer _titleRenderer;
        private Renderer _counterRenderer;
        private Color _emptyBadgeColor;
        private Vector3 _counterScale, _badgeScale;
        private string _category;
        private int _total, _claimed;
        private bool _shown;
        private readonly List<StickerPeel> _stickers = new List<StickerPeel>();
        private Tween _counterTween;
        private StickerPeel _label;
        private Tween _labelTween;
        private Sequence _clear;

        private void Awake()
        {
            _titleRenderer = title.GetComponent<Renderer>();
            titleTab.enabled = false;
            _titleRenderer.enabled = false;
            // An empty card has no category yet, so no label and no count.
            _counterRenderer = counter.GetComponent<Renderer>();
            _counterRenderer.enabled = false;
            counterBadge.enabled = false;
            _emptyBadgeColor = counterBadge.color;
            _counterScale = counter.transform.localScale;
            _badgeScale = counterBadge.transform.localScale;
        }

        private void OnDestroy()
        {
            _labelTween?.Kill();
            _counterTween?.Kill();
            _clear?.Kill();
        }

        // True while the card is collecting this category and still waits for some of its stickers.
        public bool Accepts(string category) => Occupied && _category == category && _claimed < _total;

        // Reserves a place for a sticker; the first one of a category also prepares the label as a hidden roll
        // at the left end and the counter for total stickers.
        public void Claim(string category, int total)
        {
            _claimed++;
            if (Occupied) return;
            Occupied = true;
            _category = category;
            _total = total;
            counter.text = "0/" + total;
            title.text = category;
            title.ForceMeshUpdate();
            _label = Bake("Label", new[] { titleTab, _titleRenderer }, titleTab.bounds, new Vector2(0f, 0.5f), titleTab.color, titleTab.sortingOrder, labelResolution);
            _label.SetPeelDirectionLocal(Vector2.left);
            _label.CurlRadius = rollRadius;
            var tab = titleTab.color;
            _label.BackColor = new Color(tab.r * labelBackShade, tab.g * labelBackShade, tab.b * labelBackShade, 1f);
            // Enough turns to wind the whole label around the roll.
            _label.LiftAngle = titleTab.bounds.size.x / rollRadius * Mathf.Rad2Deg + 90f;
            _label.Progress = 1f;
            _label.transform.localScale = Vector3.zero;
        }

        // A sticker has touched the card: for the first one the roll hops in and snaps open, and the counter pops in.
        public void Unroll()
        {
            if (_shown) return;
            _shown = true;
            _counterRenderer.enabled = true;
            counterBadge.enabled = true;
            counter.transform.localScale = Vector3.zero;
            counterBadge.transform.localScale = Vector3.zero;
            _counterTween = DOTween.Sequence().SetLink(gameObject)
                .Append(counter.transform.DOScale(_counterScale, labelPopDuration).SetEase(Ease.OutSine))
                .Join(counterBadge.transform.DOScale(_badgeScale, labelPopDuration).SetEase(Ease.OutSine));

            var label = _label;
            var roll = label.transform;
            var rest = roll.localPosition;
            roll.localPosition = rest + (Vector3)labelPopFrom;
            _labelTween = DOTween.Sequence().SetLink(gameObject)
                .Append(roll.DOLocalJump(rest, labelPopJump, 1, labelPopDuration).SetEase(Ease.Linear))
                .Join(roll.DOScale(Vector3.one, labelPopDuration).SetEase(Ease.OutSine))
                .Join(DOVirtual.Float(0f, 1f, labelPopDuration, v => SetRollAlpha(label, v)).SetEase(Ease.Linear))
                .Append(DOTween.To(() => label.Progress, v => label.Progress = v, 0f, labelUnrollDuration).SetEase(labelUnrollEase));
        }

        // A sticker is stuck: counts it and says whether the category is now complete.
        public bool Fill(StickerPeel sticker)
        {
            _stickers.Add(sticker);
            counter.text = _stickers.Count + "/" + _total;
            return _stickers.Count == _total;
        }

        // The label rolls up, hops and fades while the surface peels off carrying the stickers; cleared runs once both are gone.
        public void Clear(System.Action cleared)
        {
            _labelTween?.Kill(true);
            _counterTween?.Kill(true);
            var label = _label;
            var area = surface.bounds;
            area.Encapsulate(counterBadge.bounds);
            var parts = new List<Renderer> { surface, counterBadge, _counterRenderer };
            foreach (var sticker in _stickers)
            {
                parts.Add(sticker.ShadowRenderer);
                parts.Add(sticker.Renderer);
            }
            var sheet = Bake("Sheet", parts.ToArray(), area, new Vector2(0.5f, 0.5f), surface.color, sheetSortingOrder, sheetResolution);
            sheet.SetPeelDirection(sheetPeelDirection);
            sheet.CurlRadius = sheetCurlRadius;
            sheet.ShadowOffset = Vector2.zero;

            // The baked copy now covers the real ones: under it the card goes back to empty.
            foreach (var sticker in _stickers)
            {
                sticker.Renderer.enabled = false;
                sticker.ShadowRenderer.enabled = false;
            }
            _stickers.Clear();
            // The card is free from the moment its surface starts to peel: the next sticker can already claim it.
            Occupied = false;
            _shown = false;
            _claimed = 0;
            _label = null;
            sheet.transform.SetParent(null, true); // a new sticker pressing the card must not move the old sheet
            _counterRenderer.enabled = false;
            counterBadge.enabled = false;
            counterBadge.color = _emptyBadgeColor;

            var flyAt = Mathf.Max(sheetPeelDuration - flyOverlap, 0f);
            var body = sheet.transform;
            _clear = DOTween.Sequence().SetLink(gameObject);
            _clear.Append(DOTween.To(() => label.Progress, v => label.Progress = v, 1f, labelRollDuration).SetEase(labelRollEase));
            _clear.Append(label.transform.DOLocalJump(label.transform.localPosition + (Vector3)labelHopOffset, labelHopHeight, 1, labelHopDuration).SetEase(Ease.Linear));
            _clear.Join(DOVirtual.Float(1f, 0f, labelHopDuration, v => SetRollAlpha(label, v)).SetEase(Ease.Linear));
            _clear.AppendCallback(() => Discard(label));

            _clear.Insert(0f, DOTween.To(() => sheet.LiftAngle, v => sheet.LiftAngle = v, sheetLiftAngle, sheetCornerDuration).SetEase(Ease.OutQuad));
            _clear.Insert(0f, DOTween.To(() => sheet.Progress, v => sheet.Progress = v, sheetPeelProgress, sheetPeelDuration).SetEase(sheetPeelEase));
            _clear.InsertCallback(flyAt, () =>
            {
                sheet.Renderer.sortingOrder = airborneSortingOrder;
                sheet.ShadowRenderer.sortingOrder = airborneSortingOrder - 1;
            });
            _clear.Insert(flyAt, body.DOMove(body.position + (Vector3)flyOffset, flyDuration).SetEase(flyEase));
            _clear.Insert(flyAt, body.DORotate(new Vector3(0f, 0f, flyTilt), flyDuration).SetEase(flyEase));
            // The curl only loosens once the peel has finished, so the two never pull on the fold at the same time.
            var loosen = Mathf.Max(flyAt + flyDuration - sheetPeelDuration, 0.01f);
            _clear.Insert(sheetPeelDuration, DOTween.To(() => sheet.LiftAngle, v => sheet.LiftAngle = v, flyLiftAngle, loosen).SetEase(Ease.InOutSine));
            _clear.Insert(sheetPeelDuration, DOTween.To(() => sheet.Progress, v => sheet.Progress = v, flyProgress, loosen).SetEase(Ease.InOutSine));
            // Torn off, it fades out in the air instead of leaving the screen whole.
            _clear.Insert(flyAt, DOTween.To(() => sheet.Alpha, v => sheet.Alpha = v, 0f, flyDuration).SetEase(Ease.InQuad));
            _clear.Insert(flyAt, DOTween.To(() => sheet.ShadowOffset, v => sheet.ShadowOffset = v, flyShadowOffset, flyDuration).SetEase(Ease.OutQuad));
            _clear.AppendCallback(() =>
            {
                Discard(sheet);
                cleared?.Invoke();
            });
        }

        // The roll's turns are drawn over each other, so each one gets the alpha that adds up to the wanted opacity.
        private void SetRollAlpha(StickerPeel roll, float opacity)
        {
            var layers = titleTab.bounds.size.x / (Mathf.PI * rollRadius);
            roll.Alpha = 1f - Mathf.Pow(1f - opacity, 1f / layers);
        }

        // Renders the parts as they look right now into one sprite over area and wraps it in a peelable mesh,
        // so separate sprites and text bend as a single piece of paper.
        private StickerPeel Bake(string bakedName, Renderer[] parts, Bounds area, Vector2 pivot, Color edge, int sortingOrder, int resolution)
        {
            var width = Mathf.CeilToInt(area.size.x * bakePixelsPerUnit);
            var height = Mathf.CeilToInt(area.size.y * bakePixelsPerUnit);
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
            for (var i = 0; i < parts.Length; i++)
            {
                layers[i] = parts[i].gameObject.layer;
                shown[i] = parts[i].enabled;
                parts[i].gameObject.layer = BakeLayer;
                parts[i].enabled = true;
            }
            cam.Render();
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i].gameObject.layer = layers[i];
                parts[i].enabled = shown[i];
            }

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(cam.gameObject);

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot, bakePixelsPerUnit, 0, SpriteMeshType.FullRect);
            var position = new Vector3(Mathf.Lerp(area.min.x, area.max.x, pivot.x), Mathf.Lerp(area.min.y, area.max.y, pivot.y), parts[0].transform.position.z);
            var peel = StickerPeel.Create(bakedName, sprite, peelMaterial, sortingOrder, position, resolution);
            peel.transform.SetParent(transform, true); // moves with the card's press and pop
            return peel;
        }

        private static void Discard(StickerPeel peel)
        {
            var sprite = peel.GetComponent<SpriteRenderer>().sprite;
            Destroy(sprite.texture);
            Destroy(sprite);
            Destroy(peel.gameObject);
        }
    }
}
