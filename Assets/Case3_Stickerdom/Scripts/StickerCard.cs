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

        [Header("Pixel ghost (the stickers stay behind as square pixels: pop forward, linger faintly, drift up and fade)")]
        [Tooltip("Particle system that only renders: every pixel is emitted from code. Its colour over lifetime does the fade. Its first child layer is tinted with the sticker's colour.")]
        [SerializeField] private ParticleSystem pixelGhost;
        [Tooltip("Side of one pixel, in world units.")]
        [SerializeField] private float pixelSize = 0.08f;
        [Tooltip("How much of its cell a pixel fills; below 1 leaves a grid of gaps.")]
        [SerializeField, Range(0.3f, 1f)] private float pixelFill = 0.86f;
        [SerializeField, Range(0f, 1f)] private float pixelAlpha = 1f;
        [Tooltip("Anticipation: the picture pops toward the camera to this scale.")]
        [SerializeField] private float pixelPop = 1.3f;
        [SerializeField] private float pixelPopDuration = 0.18f;
        [SerializeField] private float pixelHold = 0.25f;
        [Tooltip("Follow-through: it drifts away by this much while the particle system fades and scatters it.")]
        [SerializeField] private Vector2 pixelRise = new Vector2(0f, 3.2f);
        [SerializeField] private float pixelRiseDuration = 0.55f;
        [Tooltip("In front of the peeling surface, which writes depth.")]
        [SerializeField] private float pixelZ = -1.5f;

        private const int HueBins = 12;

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

        // The label rolls up, hops and fades while the surface peels off and the stickers dissolve into pixels; cleared runs once the surface is gone.
        public void Clear(System.Action cleared)
        {
            _labelTween?.Kill(true);
            _counterTween?.Kill(true);
            var label = _label;
            var area = surface.bounds;
            area.Encapsulate(counterBadge.bounds);
            SpawnPixels();
            // Only the surface peels away: the stickers were left behind as pixels.
            var parts = new Renderer[] { surface, counterBadge, _counterRenderer };
            var sheet = Bake("Sheet", parts, area, new Vector2(0.5f, 0.5f), surface.color, sheetSortingOrder, sheetResolution);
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

        // Bakes the stuck stickers at one texel per pixel (the bake does the pixelating) and emits a square for every
        // opaque texel into a particle system that then pops, lingers and drifts away as one picture.
        private void SpawnPixels()
        {
            if (pixelGhost == null || _stickers.Count == 0) return;
            var parts = new Renderer[_stickers.Count];
            var area = _stickers[0].Renderer.bounds;
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i] = _stickers[i].Renderer;
                area.Encapsulate(parts[i].bounds);
            }
            var baked = StickerPeel.Bake("Pixels", parts, area, new Vector2(0.5f, 0.5f), Color.clear, peelMaterial, 0, 2, 1f / pixelSize);
            baked.gameObject.SetActive(false);
            var texture = baked.GetComponent<SpriteRenderer>().sprite.texture;
            var colors = texture.GetPixels32();
            int width = texture.width, height = texture.height;
            baked.Discard();

            var ghost = Instantiate(pixelGhost, new Vector3(area.center.x, area.center.y, pixelZ), Quaternion.identity);
            // The first wave opens in the sticker's own colour; the later layers keep the prefab's sun colours.
            var first = ghost.transform.GetChild(0).GetComponent<ParticleSystem>().main;
            first.startColor = StickerColor(colors, first.startColor.color.a);
            ghost.Play(true); // starts those layers; the pixels themselves are emitted below
            var life = pixelPopDuration + pixelHold + pixelRiseDuration;
            var emit = new ParticleSystem.EmitParams { startLifetime = life, startSize = pixelSize * pixelFill };
            var alpha = (byte)(255f * pixelAlpha);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = colors[y * width + x];
                if (c.a < 128) continue;
                emit.position = new Vector3(((x + 0.5f) / width - 0.5f) * area.size.x, ((y + 0.5f) / height - 0.5f) * area.size.y, 0f);
                emit.startColor = new Color32(c.r, c.g, c.b, alpha);
                ghost.Emit(emit, 1);
            }

            var body = ghost.transform;
            DOTween.Sequence().SetLink(ghost.gameObject)
                .Append(body.DOScale(pixelPop, pixelPopDuration).SetEase(Ease.OutBack))
                .AppendInterval(pixelHold)
                .Append(body.DOMove(body.position + (Vector3)pixelRise, pixelRiseDuration).SetEase(Ease.InSine));
            Destroy(ghost.gameObject, life + 1f); // the prefab's sparkle layers outlive the pixels a little
        }

        // The picture's dominant colour: the average of its most common hue (white outline and dark lines are skipped).
        private static Color StickerColor(Color32[] texels, float alpha)
        {
            var sums = new Vector3[HueBins];
            var counts = new int[HueBins];
            foreach (var texel in texels)
            {
                if (texel.a < 128) continue;
                Color.RGBToHSV(texel, out var hue, out var saturation, out var value);
                if (saturation < 0.35f || value < 0.35f) continue;
                var bin = Mathf.RoundToInt(hue * HueBins) % HueBins; // rounding keeps red, which wraps around 0, in one bin
                sums[bin] += new Vector3(texel.r, texel.g, texel.b) / 255f;
                counts[bin]++;
            }
            var best = 0;
            for (var i = 1; i < HueBins; i++)
                if (counts[i] > counts[best]) best = i;
            if (counts[best] == 0) return new Color(1f, 1f, 1f, alpha);
            var mean = sums[best] / counts[best];
            return new Color(mean.x, mean.y, mean.z, alpha);
        }

        // The roll's turns are drawn over each other, so each one gets the alpha that adds up to the wanted opacity.
        private void SetRollAlpha(StickerPeel roll, float opacity)
        {
            var layers = titleTab.bounds.size.x / (Mathf.PI * rollRadius);
            roll.Alpha = 1f - Mathf.Pow(1f - opacity, 1f / layers);
        }

        private StickerPeel Bake(string bakedName, Renderer[] parts, Bounds area, Vector2 pivot, Color edge, int sortingOrder, int resolution)
        {
            var peel = StickerPeel.Bake(bakedName, parts, area, pivot, edge, peelMaterial, sortingOrder, resolution, bakePixelsPerUnit);
            peel.transform.SetParent(transform, true); // moves with the card's press and pop
            return peel;
        }

        private static void Discard(StickerPeel peel) => peel.Discard();
    }
}
