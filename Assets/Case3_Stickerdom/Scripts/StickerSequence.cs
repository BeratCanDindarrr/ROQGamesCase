using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace RoqCase.Stickerdom
{
    // Tap a waiting sticker: it is pressed down, peels off from the edge facing away from its slot,
    // snaps free and lifts, flutters along an arc to the first empty card, sticks there and fills the card's counter;
    // the card then peels its surface off with the sticker on it (StickerCard).
    [RequireComponent(typeof(StickerPeel))]
    public class StickerSequence : MonoBehaviour
    {
        [Tooltip("This sticker's silhouette; it moves to whichever card the sticker claims, and its sprite bounds set the landed size.")]
        [SerializeField] private Transform target;
        [Tooltip("Name the claimed card's label unrolls with.")]
        [SerializeField] private string category = "Stickers";

        [Header("Covered (a sticker lying on top of this one blocks the tap)")]
        [SerializeField] private Color coveredTint = new Color(0.55f, 0.55f, 0.6f, 1f);
        [Tooltip("How much of the two stickers' boxes must overlap to count as covered (1 = the boxes merely touch).")]
        [SerializeField, Range(0.3f, 1f)] private float coverReach = 0.75f;
        [Tooltip("Follow-through: time for the colour to come back once the sticker on top is taken.")]
        [SerializeField] private float revealDuration = 0.35f;

        [Header("Press (anticipation)")]
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float pressDuration = 0.07f;

        [Header("Peel (action)")]
        [Tooltip("Direction the fold line travels in, relative to the card: x = -1 folds away from the card's side (the corner nearest the card lifts first), x = 1 folds toward it.")]
        [SerializeField] private Vector2 peelDirection = new Vector2(1f, 1f);
        [Tooltip("When it sits (almost) straight below its card, within this distance, the screen centre counts as the card's side instead.")]
        [SerializeField] private float alignedWidth = 0.5f;
        [Tooltip("How far the fold line travels across the sticker before it is yanked off (1 = all the way to the far edge).")]
        [SerializeField, Range(0.1f, 1f)] private float peelProgress = 1f;
        [SerializeField] private float peelDuration = 0.65f;
        [Tooltip("Slow start, faster end: the glue resists, then gives. Steeper than InQuad reads as input lag.")]
        [SerializeField] private Ease peelEase = Ease.InQuad;
        [Tooltip("Angle the peeled flap leaves the surface at; past 90 it folds back over the sticker.")]
        [SerializeField] private float liftAngle = 180f;
        [Tooltip("Time for the first corner to curl up to liftAngle.")]
        [SerializeField] private float cornerLiftDuration = 0.09f;
        [Tooltip("How much of the sticker pops up with that first curl, so the tap is answered at once.")]
        [SerializeField, Range(0f, 0.5f)] private float cornerProgress = 0.2f;

        [Header("Lift-off (flows straight into the flight)")]
        [Tooltip("Time for the shadow to drop away as it leaves the surface.")]
        [SerializeField] private float yankDuration = 0.12f;
        [Tooltip("Peak size mid-flight (lifted toward the viewer), relative to the travel size.")]
        [SerializeField] private float yankScale = 1.12f;
        [SerializeField] private Vector2 liftShadowOffset = new Vector2(0.35f, -0.45f);
        [Tooltip("Sorting order while airborne, above the page and the other stickers.")]
        [SerializeField] private int airborneSortingOrder = 100;

        [Header("Flight (travel, half open, held by the peeled corner)")]
        [SerializeField] private float flightDuration = 0.8f;
        [Tooltip("Even glide that slows over the slot. An ease that starts from zero (InOut) reads as a pause after the peel.")]
        [SerializeField] private Ease flightEase = Ease.OutSine;
        [Tooltip("The path first heads the way it was peeled (bezier control point this far along the peel direction).")]
        [SerializeField] private float peelPull = 5.5f;
        [Tooltip("Raises the path's control point, so it arcs up and over even when the peel already points at the card.")]
        [SerializeField] private float arcLift = 5f;
        [Tooltip("How much stays curled in the air (0..1): the flat leading part leads, the peeled corner is 'held'.")]
        [SerializeField, Range(0f, 1f)] private float heldProgress = 0.55f;
        [Tooltip("Angle of the curled half in the air (deg); past 90 shows a bit of the paper back.")]
        [SerializeField] private float heldLiftAngle = 110f;
        [Tooltip("Part of the flight over which the held curl settles from full to half.")]
        [SerializeField, Range(0.1f, 1f)] private float openBy = 0.8f;
        [Tooltip("Where the open half starts to flex (0..1 along the peel direction; 1 = the leading edge).")]
        [SerializeField, Range(0f, 1f)] private float flapStart = 0.65f;
        [Tooltip("How far the open half's free end swings back and forth while carried (deg).")]
        [SerializeField] private float flapAngle = 0f;
        [Tooltip("Swings of the open half over the flight; it keeps swinging until it touches down.")]
        [SerializeField] private float flapCount = 2.5f;
        [Tooltip("The open/curled split follows the swing: how far the curl's edge moves with it (0..1 of the sticker).")]
        [SerializeField, Range(0f, 0.4f)] private float openSwing = 0f;
        [Tooltip("The curled part's angle follows the swing too (deg).")]
        [SerializeField] private float curlSwing = 0f;
        [Tooltip("How much of the swing is left on arrival (0..1); the touch-down then flattens it.")]
        [SerializeField, Range(0f, 1f)] private float flapAtArrival = 0.4f;
        [Tooltip("The whole sticker sways around the held corner (deg).")]
        [SerializeField] private float swayAngle = 0f;
        [Tooltip("Leans into the direction of travel at the top of the arc (deg), level again on arrival.")]
        [SerializeField] private float bankAngle = 9f;

        [Header("Page (reacts when the sticker lets go)")]
        [SerializeField] private Transform page;
        [Tooltip("Paper rebound as the last corner releases (fraction of the page's scale).")]
        [SerializeField] private float pageRecoil = 0.008f;
        [SerializeField] private float pageRecoilDuration = 0.18f;

        [Header("Lay down (the peel in reverse: folds over, then rolls down from the leading edge)")]
        [Tooltip("Time for the curled half to fold over before rolling down (mirror of the corner lift).")]
        [SerializeField] private float layFoldDuration = 0.36f;
        [SerializeField] private float layDuration = 1.4f;
        [Tooltip("How long before the flight ends the lay-down starts, so the glide flows into sticking.")]
        [SerializeField] private float layOverlap = 0.3f;
        [Tooltip("Mirror of the peel ease: fast start, gentle finish.")]
        [SerializeField] private Ease layEase = Ease.OutSine;
        [Tooltip("Time for the drop shadow to tuck in under the sticker as it lays down.")]
        [SerializeField] private float layShadowDuration = 0.36f;
        [SerializeField] private Ease layShadowEase = Ease.OutQuad;
        [Tooltip("Time for the slot's grey silhouette to fade as the sticker lays down, so the part not yet covered doesn't read as a dark shadow.")]
        [SerializeField] private float ghostFadeDuration = 0.4f;
        [Tooltip("When (seconds into the lay-down) the dark band the curl's edge casts on the sticker's front starts to fade.")]
        [SerializeField] private float lipShadowFadeDelay = 0.8f;
        [Tooltip("How long that band takes to fade once it starts.")]
        [SerializeField] private float lipShadowFadeDuration = 0.4f;
        [Tooltip("Part of the lay-down at which the shine starts (it reads as stuck before the ease finishes).")]
        [SerializeField, Range(0f, 1f)] private float sparkleAt = 0.6f;

        [Header("Shine (a light band crosses the seated sticker; follow-through after the impact)")]
        [SerializeField] private float shineDuration = 0.7f;
        [SerializeField] private Ease shineEase = Ease.InOutSine;
        [Tooltip("Seconds from the start of the shine to the impact (sparkles, card, counter). 0 = the reward lands with the sticker.")]
        [SerializeField] private float sparkleDelay = 0.6f;

        [Header("Stuck")]
        [Tooltip("Seated size relative to the ghost silhouette.")]
        [SerializeField] private float seatFit = 1.02f;
        [SerializeField] private Vector2 seatedShadowOffset = new Vector2(0.03f, -0.04f);
        [SerializeField] private int seatedSortingOrder = 25;
        [SerializeField] private ParticleSystem attachBurst;
        [SerializeField] private ParticleSystem sparklePop;
        [SerializeField] private int vfxSortingOrder = 120;
        [SerializeField] private float vfxZ = -1f;
        [Tooltip("The starter effects are authored for ~1-unit objects; stickers are ~4 units.")]
        [SerializeField] private float vfxScale = 3f;

        [Header("Card (pushed back on touch-down, pops with the sparkles)")]
        [Tooltip("Anticipation: the card sinks to this scale when the sticker touches it and holds there until it is stuck.")]
        [SerializeField] private float cardPressScale = 0.95f;
        [SerializeField] private float cardPressDuration = 0.12f;
        [Tooltip("Impact: once stuck the card springs up to this scale, then settles at 1.")]
        [SerializeField] private float cardPopScale = 1.1f;
        [SerializeField] private float cardPunchDuration = 0.5f;

        [Header("Counter (pops and turns to the filled colour)")]
        [SerializeField] private float counterPunch = 0.28f;
        [SerializeField] private float counterPunchDuration = 0.22f;
        [SerializeField] private Color filledBadgeColor = new Color(0.18f, 0.62f, 0.36f, 1f);

        [Tooltip("Knows the cards: hands out the first empty one once the book is open, and closes the book once every card has been cleared.")]
        [FormerlySerializedAs("finale")]
        [SerializeField] private StickerBook book;

        [Header("Sound (one AudioSource per sticker: its pitch is set per shot)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip peelClip;
        [SerializeField, Range(0f, 1f)] private float peelVolume = 0.7f;
        [SerializeField] private AudioClip flutterClip;
        [SerializeField, Range(0f, 1f)] private float flutterVolume = 0.35f;
        [SerializeField] private AudioClip pressClip;
        [SerializeField, Range(0f, 1f)] private float pressVolume = 0.55f;
        [SerializeField] private AudioClip pixelClip;
        [SerializeField, Range(0f, 1f)] private float pixelVolume = 0.52f;
        [SerializeField] private AudioClip stuckClip;
        [SerializeField, Range(0f, 1f)] private float stuckVolume = 1f;
        [Tooltip("Pitch of the stuck note for the 1st, 2nd, 3rd filled card (semitones): a major triad, so overlapping notes stay consonant.")]
        [SerializeField] private float[] stuckSemitones = { 0f, 4f, 7f };
        [Tooltip("Random pitch spread on the peel; the stuck note is never detuned.")]
        [SerializeField] private float pitchJitter = 0.05f;

        public string Category => category;
        public Sprite Sprite => GetComponent<SpriteRenderer>().sprite;
        public Sprite Silhouette => target.GetComponent<SpriteRenderer>().sprite;

        private StickerPeel _peel;
        private StickerSequence[] _stickers;
        private int _layer;
        private bool _covered;
        private Vector2 _peelDir;
        private Camera _camera;
        private Sequence _sequence;
        private bool _laying;
        private bool _started;
        private Vector3 _cardRest;
        private Tween _cardTween;
        // The card claimed on tap, and its parts.
        private StickerCard _slot;
        private bool _complete;
        private Transform _card;
        private TMP_Text _counter;
        private SpriteRenderer _counterBadge;
        private SpriteRenderer _ghost;

        private void Awake()
        {
            _peel = GetComponent<StickerPeel>();
            _camera = Camera.main;
            _ghost = target != null ? target.GetComponent<SpriteRenderer>() : null;
            var sprite = GetComponent<SpriteRenderer>();
            _layer = sprite.sortingOrder;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = sprite.sprite.bounds.center;
            box.size = new Vector3(sprite.sprite.bounds.size.x, sprite.sprite.bounds.size.y, 0.1f);
        }

        private void Start()
        {
            _stickers = FindObjectsByType<StickerSequence>(FindObjectsSortMode.None);
            _covered = IsCovered();
            if (_covered) _peel.Tint = coveredTint;
        }

        // Under a waiting sticker of a higher sorting order; it is free as soon as that one starts to peel.
        private bool IsCovered()
        {
            var mine = _peel.Renderer.bounds;
            foreach (var other in _stickers)
            {
                if (other == this || other._started || other._layer <= _layer) continue;
                var theirs = other._peel.Renderer.bounds;
                var gap = theirs.center - mine.center;
                var reach = (theirs.extents + mine.extents) * coverReach;
                if (Mathf.Abs(gap.x) < reach.x && Mathf.Abs(gap.y) < reach.y) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            _sequence?.Kill();
            _cardTween?.Kill();
        }

        private void Update()
        {
            if (_started) return;
            if (_covered && !IsCovered())
            {
                _covered = false;
                DOTween.To(() => _peel.Tint, v => _peel.Tint = v, Color.white, revealDuration).SetEase(Ease.OutQuad).SetLink(gameObject);
            }
            var pointer = Pointer.current;
            if (_covered || pointer == null || !pointer.press.wasPressedThisFrame) return;
            var ray = _camera.ScreenPointToRay(pointer.position.ReadValue());
            if (Physics.Raycast(ray, out var hit, 100f) && hit.transform == transform) Play();
        }

        public void Play()
        {
            if (_started || _covered || _stickers == null) return;
            var slot = book != null && target != null ? book.FreeCard(category) : null;
            if (slot == null) return; // every card is taken: the tap waits for one to clear
            _slot = slot;
            // The card counts every sticker of this category in the scene.
            var total = 0;
            foreach (var sticker in _stickers)
                if (sticker.category == category) total++;
            _slot.Claim(category, total);
            _card = _slot.transform;
            _counter = _slot.Counter;
            _counterBadge = _slot.CounterBadge;
            target.SetParent(_card, false); // the landing spot sits at the same place in every card

            _started = true;
            // Same fold direction for peel, flight and lay-down: the flat leading part is also the part that sticks first.
            _peelDir = PeelDirectionForTarget();
            _peel.SetPeelDirection(_peelDir);
            _peel.Progress = _peel.VisibleStart;
            PlaySound(peelClip, peelVolume, 1f + Random.Range(-pitchJitter, pitchJitter));

            var rest = transform.localScale;
            _sequence = DOTween.Sequence().SetLink(gameObject);

            // Anticipation: pressed into the surface, shadow tucks in.
            _sequence.Append(transform.DOScale(rest * pressScale, pressDuration).SetEase(Ease.OutQuad));

            // Action: starts with the press so the tap answers at once; corner curls up, then the fold line drags across.
            _sequence.Insert(0f, DOTween.To(() => _peel.LiftAngle, v => _peel.LiftAngle = v, liftAngle, cornerLiftDuration)
                .SetEase(Ease.OutQuad));
            _sequence.Insert(0f, DOTween.To(() => _peel.Progress, v => _peel.Progress = v, _peel.VisibleStart + cornerProgress, cornerLiftDuration)
                .SetEase(Ease.OutQuad));
            _sequence.Insert(cornerLiftDuration, DOTween.To(() => _peel.Progress, v => _peel.Progress = v, peelProgress, Mathf.Max(peelDuration - cornerLiftDuration, 0f))
                .SetEase(peelEase));
            _sequence.Insert(pressDuration, transform.DOScale(rest, Mathf.Max(peelDuration - pressDuration, 0f)).SetEase(Ease.OutQuad));

            // Lift-off: the peel's speed carries straight into the flight, no stop in between.
            _sequence.AppendCallback(() =>
            {
                _peel.Renderer.sortingOrder = airborneSortingOrder;
                _peel.ShadowRenderer.sortingOrder = airborneSortingOrder - 1;
                ReleasePage();
                PlaySound(flutterClip, flutterVolume, 1f);
            });
            _laying = false;
            _sequence.Append(BuildFlight());
            _sequence.Join(DOTween.To(() => _peel.ShadowOffset, v => _peel.ShadowOffset = v, liftShadowOffset, yankDuration)
                .SetEase(Ease.OutQuad));
            // The lay-down starts while it is still gliding in, so there is no stop between the two.
            _sequence.Insert(_sequence.Duration() - Mathf.Min(layOverlap, flightDuration), BuildAttach());
        }

        // Mirrors peelDirection by which side the card is on.
        private Vector2 PeelDirectionForTarget()
        {
            var side = target != null ? target.position.x - transform.position.x : 0f;
            if (Mathf.Abs(side) < alignedWidth) side = _camera.transform.position.x - transform.position.x;
            return new Vector2(peelDirection.x * Mathf.Sign(side), peelDirection.y);
        }

        // Travel: slight arc (toward the peel side) to the slot, arriving at its final place and size. The full curl swings
        // open like paper and settles at half: leading half flat, peeled half curled, as if carried by that corner.
        private Tween BuildFlight()
        {
            var start = Vector3.zero;
            var end = Vector3.zero;
            var control = Vector3.zero;
            var startZ = 0f;
            var endZ = 0f;
            var fromScale = Vector3.one;
            var toScale = Vector3.one;
            var startProgress = 0f;
            var startAngle = 0f;
            var bounds = GetComponent<SpriteRenderer>().sprite.bounds;
            var heldCorner = new Vector3(_peelDir.x < 0f ? bounds.max.x : bounds.min.x, bounds.min.y, 0f); // the peeled corner, local

            // Linear clock: only the travel is eased, the paper swing runs on real time.
            return DOVirtual.Float(0f, 1f, flightDuration, t =>
                {
                    var e = DOVirtual.EasedValue(0f, 1f, t, flightEase);
                    var a = 1f - e;
                    var center = a * a * start + 2f * a * e * control + e * e * end;
                    // Lifted towards the camera mid-air, back down to the slot size on arrival.
                    transform.localScale = Vector3.LerpUnclamped(fromScale, toScale, e) * (1f + (yankScale - 1f) * Mathf.Sin(Mathf.PI * e));
                    var baseZ = Mathf.Lerp(startZ, endZ, e) - bankAngle * Mathf.Sign(end.x - start.x) * Mathf.Sin(Mathf.PI * e);
                    transform.rotation = Quaternion.Euler(0f, 0f, baseZ);
                    transform.position = center;

                    // Free end: the open leading half swings like hanging paper until it touches down.
                    var open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / openBy));
                    var phase = 2f * Mathf.PI * flapCount * t;
                    var strength = open * Mathf.Lerp(1f, flapAtArrival, t);
                    var swing = Mathf.Sin(phase);

                    // Held corner: the curl opens from full toward half; with the swing, the split
                    // between open and curled breathes around that half instead of sitting fixed.
                    if (_laying) return; // the lay-down owns the curl from here
                    _peel.Progress = Mathf.Clamp01(Mathf.Lerp(startProgress, heldProgress, open) - openSwing * strength * swing);
                    _peel.LiftAngle = Mathf.Lerp(startAngle, heldLiftAngle, open) - curlSwing * strength * swing;
                    _peel.TipStart = Mathf.Max(Mathf.Lerp(1f, flapStart, open), _peel.Progress + 0.1f); // flex stays on the open part
                    _peel.TipAngle = flapAngle * strength * swing;

                    // Sway around the held corner, a quarter swing behind the free end.
                    var rotation = Quaternion.Euler(0f, 0f, baseZ + swayAngle * strength * Mathf.Sin(phase - Mathf.PI * 0.5f));
                    var corner = Vector3.Scale(heldCorner, transform.localScale);
                    transform.position = center + transform.rotation * corner - rotation * corner;
                    transform.rotation = rotation;
                })
                .SetEase(Ease.Linear)
                .OnStart(() =>
                {
                    start = transform.position;
                    end = new Vector3(target.position.x, target.position.y, start.z);
                    control = start + (Vector3)(_peelDir.normalized * peelPull + Vector2.up * arcLift);
                    startZ = transform.eulerAngles.z;
                    endZ = startZ + Mathf.DeltaAngle(startZ, target.eulerAngles.z);
                    fromScale = transform.localScale;
                    toScale = SlotScale();
                    startProgress = _peel.Progress;
                    startAngle = _peel.LiftAngle;
                });
        }

        // The peel in reverse: the leading half is already down in place; the curled half folds over it
        // like during the peel, then rolls down toward the peeled corner. No press or bounce.
        private Sequence BuildAttach()
        {
            var attach = DOTween.Sequence();
            attach.AppendCallback(() => _laying = true);
            // Fold over and roll down in one motion; the flight still carries it onto the slot meanwhile.
            attach.Append(DOTween.To(() => _peel.LiftAngle, v => _peel.LiftAngle = v, liftAngle, layFoldDuration)
                .SetEase(Ease.OutSine));
            attach.Join(DOTween.To(() => _peel.TipAngle, v => _peel.TipAngle = v, 0f, layFoldDuration).SetEase(Ease.OutQuad));
            attach.Join(DOTween.To(() => _peel.Progress, v => _peel.Progress = v, 0f, layDuration).SetEase(layEase));
            // The flat half is already on the surface here: the shadow tucks in with the fold, not the slow roll-down.
            attach.Join(DOTween.To(() => _peel.ShadowOffset, v => _peel.ShadowOffset = v, seatedShadowOffset, layShadowDuration)
                .SetEase(layShadowEase));
            // Insert after building the roll so the callback does not delay the first Append.
            attach.InsertCallback(Mathf.Min(layOverlap, flightDuration), PressCard);
            attach.Insert(lipShadowFadeDelay, DOTween.To(() => _peel.LipShadowScale, v => _peel.LipShadowScale = v, 0f, lipShadowFadeDuration)
                .SetEase(Ease.OutQuad));
            if (_ghost != null) attach.Join(_ghost.DOFade(0f, ghostFadeDuration).SetEase(Ease.OutQuad));
            // The ease's long tail is barely visible: shine when it reads as down, not when the tween ends.
            var shineAt = layDuration * sparkleAt;
            attach.Insert(shineAt, PlayShine());
            attach.InsertCallback(shineAt + sparkleDelay, FillCard);
            attach.AppendCallback(OnStuck);
            return attach;
        }

        // Follow-through on the page: the paper springs back where the last corner let go.
        private void ReleasePage()
        {
            if (page != null) page.DOPunchScale(-Vector3.one * pageRecoil, pageRecoilDuration, 1, 0f).SetLink(page.gameObject);
        }

        // Light band across the seated sticker.
        private Tween PlayShine() =>
            DOTween.To(() => _peel.ShineProgress, v => _peel.ShineProgress = v, 1f, shineDuration).From(0f).SetEase(shineEase).SetLink(gameObject);

        private void FillCard()
        {
            PopCounter();
            if (_card == null)
            {
                Celebrate();
                return;
            }
            _cardTween?.Kill();
            // Burst, note and pixel pop all fire at the top of the swell: the card coming forward carries straight into
            // the picture popping off it, with no settle in between.
            _cardTween = DOTween.Sequence().SetLink(_card.gameObject)
                .Append(_card.DOScale(_cardRest * cardPopScale, cardPunchDuration * 0.45f).SetEase(Ease.InOutSine)) // soft swell, not a snap
                .AppendCallback(Celebrate)
                .Append(_card.DOScale(_cardRest, cardPunchDuration * 0.55f).SetEase(Ease.InOutSine));
        }

        private void Celebrate()
        {
            // The note lands with the burst, not with the counter.
            var note = book != null && stuckSemitones.Length > 0 ? stuckSemitones[book.NextStuckIndex() % stuckSemitones.Length] : 0f;
            var pitch = Mathf.Pow(2f, note / 12f);
            PlaySound(stuckClip, stuckVolume, pitch);
            if (_complete) PlaySound(pixelClip, pixelVolume, pitch);
            SpawnVfx(attachBurst, target.position);
            SpawnVfx(sparklePop, target.position);
            if (_complete) _slot.Clear(book.Cleared); // the particles play over the card clearing itself
        }

        private void PressCard()
        {
            if (_card == null) return;
            PlaySound(pressClip, pressVolume, 1f);
            _cardRest = _card.localScale;
            transform.SetParent(_card, true); // from here the sticker moves with its card
            _slot.Unroll();
            _cardTween = _card.DOScale(_cardRest * cardPressScale, cardPressDuration).SetEase(Ease.OutQuad).SetLink(_card.gameObject);
        }

        private void PopCounter()
        {
            _complete = _slot.Fill(_peel);
            if (_counter != null)
            {
                _counter.transform.DOPunchScale(_counter.transform.localScale * counterPunch, counterPunchDuration, 1, 0f).SetLink(_counter.gameObject);
            }
            if (_counterBadge == null) return;
            var badge = _counterBadge.transform;
            badge.DOPunchScale(badge.localScale * counterPunch, counterPunchDuration, 1, 0f).SetLink(_counterBadge.gameObject);
            if (_complete) _counterBadge.DOColor(filledBadgeColor, counterPunchDuration).SetLink(_counterBadge.gameObject);
        }

        private void OnStuck()
        {
            _peel.Progress = 0f;
            _peel.LiftAngle = 0f;
            _peel.Renderer.sortingOrder = seatedSortingOrder;
            _peel.ShadowRenderer.sortingOrder = seatedSortingOrder - 1;
            if (_ghost != null) _ghost.enabled = false;
        }

        private void PlaySound(AudioClip clip, float volume, float pitch)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

        private void SpawnVfx(ParticleSystem prefab, Vector3 position)
        {
            if (prefab == null) return;
            var fx = Instantiate(prefab, new Vector3(position.x, position.y, vfxZ), Quaternion.identity);
            fx.transform.localScale = Vector3.one * vfxScale;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                ps.GetComponent<ParticleSystemRenderer>().sortingOrder = vfxSortingOrder;
            }
            fx.Play(true);
            Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
        }

        // Uniform scale at which the sticker covers its ghost silhouette.
        private Vector3 SlotScale()
        {
            var sprite = GetComponent<SpriteRenderer>().sprite.bounds.size;
            var ghost = target.GetComponent<SpriteRenderer>().bounds.size;
            var s = (ghost.x / sprite.x + ghost.y / sprite.y) * 0.5f * seatFit;
            return new Vector3(s, s, transform.localScale.z);
        }
    }
}
