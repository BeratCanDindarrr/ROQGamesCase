using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using RoqCase.Common;
using UnityEngine;

namespace RoqCase.Stickerdom
{
    // The sticker sheet is a page in a book. Intro: the closed book slides in from the right, its cover and one blank leaf turn
    // to the left onto the sticker page while the cards drop in from the left. Once every card has been cleared
    // the leaf and cover turn back shut as the cards leave from the right, the shut book gets its impact
    // (camera punch, confetti), then is picked up by its bottom-left corner and thrown out to the left, and the scene
    // starts over with a fresh book.
    public class StickerBook : MonoBehaviour
    {
        [Tooltip("Left to right; they drop in in this order and leave in the reverse.")]
        [SerializeField] private Transform[] cards;
        [Tooltip("Everything that travels with the book: the page and the stickers waiting on it.")]
        [SerializeField] private Transform[] bookRoots;

        [Header("Cover and leaf (baked into bendable sheets on start)")]
        [SerializeField] private Material peelMaterial;
        [Tooltip("The cover's sprites and text; hidden once baked. The first one sets the cover's area.")]
        [SerializeField] private Renderer[] coverParts;
        [Tooltip("The sticker page: a blank copy of it is the leaf that turns after the cover.")]
        [SerializeField] private SpriteRenderer pageSheet;
        [SerializeField] private float bakePixelsPerUnit = 100f;
        [SerializeField] private int sheetResolution = 40;
        [Tooltip("Inside of the cover, seen once it is turned over.")]
        [SerializeField] private Color coverInside = new Color(0.93f, 0.88f, 0.78f, 1f);
        [Tooltip("Bend radius while turning: large for the stiff cover, smaller for the leaf.")]
        [SerializeField] private float coverCurlRadius = 2.6f;
        [SerializeField] private float leafCurlRadius = 1.3f;
        [Tooltip("Bend radius once turned over: the fold tightens into the gutter so it does not lie over the page.")]
        [SerializeField] private float flatCurlRadius = 0.12f;
        [Tooltip("Depth of the cover, in front of the stickers (which write depth at z = 0).")]
        [SerializeField] private float coverZ = -0.6f;
        [SerializeField] private int coverSortingOrder = 60;

        [Header("Intro (anticipation: book arrives; action: cover and leaf turn, cards drop)")]
        [SerializeField] private Vector2 enterOffset = new Vector2(20f, 0f);
        [SerializeField] private float enterDuration = 0.55f;
        [SerializeField] private Ease enterEase = Ease.OutCubic;
        [SerializeField] private float openDelay = 0.12f;
        [SerializeField] private float coverTurnDuration = 0.7f;
        [SerializeField] private Ease turnEase = Ease.InOutSine;
        [Tooltip("The leaf starts turning this long after the cover.")]
        [SerializeField] private float leafDelay = 0.28f;
        [SerializeField] private float leafTurnDuration = 0.6f;
        [Tooltip("Cards wait above the screen by this much.")]
        [SerializeField] private float cardDropHeight = 9f;
        [SerializeField] private float cardDropDuration = 0.5f;
        [SerializeField] private float cardStagger = 0.1f;
        [Tooltip("The first card drops this long after the cover starts to turn.")]
        [SerializeField] private float cardDropDelay = 0.35f;

        [Header("Ending (action: book shuts, cards leave; impact: slam; follow-through: book is picked up and thrown)")]
        [Tooltip("Wait after the last card's surface is gone.")]
        [SerializeField] private float startDelay = 0.1f;
        [SerializeField] private float cardExitDuration = 0.4f;
        [Tooltip("The shut book dips to this scale and springs back.")]
        [SerializeField] private float slamPunch = 0.04f;
        [SerializeField] private float slamDuration = 0.3f;
        [SerializeField] private float zoomPunch = 0.03f;
        [SerializeField] private float zoomDuration = 0.3f;
        [SerializeField] private CameraFeedback cameraFeedback;
        [SerializeField] private ParticleSystem confetti;
        [SerializeField] private Vector3 confettiOffset = new Vector3(0f, 0.5f, -1f);
        [Tooltip("Clip time (seconds) to fire each side cannon so the burst is already erupting onto the book on the jingle's puffs (1.238 s and 1.438 s in ST_LevelWin).")]
        [SerializeField] private float confettiLeftAt = 1.15f;
        [SerializeField] private float confettiRightAt = 1.35f;
        [Tooltip("Impact: the collected stickers, placed over the cover's silhouettes; hidden until the book shuts, then they slap on one by one.")]
        [SerializeField] private SpriteRenderer[] coverStickers;
        [Tooltip("They come in from this many times their size, as if pressed on from above.")]
        [SerializeField] private float slapFrom = 2.4f;
        [SerializeField] private float slapDuration = 0.16f;
        [SerializeField] private float slapDelay = 0.06f;
        [SerializeField] private float slapStagger = 0.11f;
        [Tooltip("Squash on contact, as a fraction of the sticker's size (wider and flatter, then back).")]
        [SerializeField] private float slapSquash = 0.16f;
        [SerializeField] private float slapSettle = 0.22f;
        [SerializeField] private ParticleSystem slapBurst;
        [Tooltip("The shut book rests this long before it leaves.")]
        [SerializeField] private float holdDuration = 1.3f;
        [Tooltip("Pick-up and throw are one accelerating move about the bottom-left corner: the path bends through liftOffset and ends throwOffset further on.")]
        [SerializeField] private Vector2 liftOffset = new Vector2(-1.2f, 1.6f);
        [SerializeField] private Vector2 throwOffset = new Vector2(-24f, 7f);
        [Tooltip("Turn by the time it is gone; it passes 30-40 degrees while still on the desk.")]
        [SerializeField] private float throwSpin = 90f;
        [SerializeField] private float throwDuration = 0.8f;
        [SerializeField] private Ease throwEase = Ease.InQuad;

        [Header("Sound")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip bookOpenClip;
        [SerializeField, Range(0f, 1f)] private float bookOpenVolume = 0.8f;
        [Tooltip("The turns ease in, so each flick is held back until the sheet is visibly sweeping (the clips' own click sits about 0.09 s in).")]
        [SerializeField] private float bookOpenSoundDelay = 0.26f;
        [SerializeField] private float bookCloseSoundDelay = 0.22f;
        [Tooltip("The throw accelerates from rest: the whoosh waits for the book to pick up speed.")]
        [SerializeField] private float throwSoundDelay = 0.35f;
        [SerializeField] private AudioClip bookCloseClip;
        [SerializeField, Range(0f, 1f)] private float bookCloseVolume = 0.8f;
        [Tooltip("The only sound of the slam: the level-win jingle, started with the confetti.")]
        [SerializeField] private AudioClip confettiClip;
        [SerializeField, Range(0f, 1f)] private float confettiVolume = 1f;
        [SerializeField] private AudioClip throwClip;
        [SerializeField, Range(0f, 1f)] private float throwVolume = 0.8f;

        [Header("Levels")]
        [Tooltip("One root per level, holding that level's waiting stickers; each ending moves on to the next, then round again.")]
        [SerializeField] private GameObject[] levels;
        [Tooltip("The cover's grey silhouettes, one per cover sticker; both show the current level's first stickers.")]
        [SerializeField] private SpriteRenderer[] coverEmblems;

        private static int _level; // survives the scene reload between rounds
        private int _categories;
        private int _stuck;
        private int _cleared;
        private bool _open;
        private StickerPeel _cover, _leaf;
        private Vector3[] _cardRest, _rootRest;
        private Sequence _sequence;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLevel() => _level = 0;

        private void Awake()
        {
            if (levels.Length == 0) return;
            for (var i = 0; i < levels.Length; i++) levels[i].SetActive(i == _level % levels.Length);
            var stickers = levels[_level % levels.Length].GetComponentsInChildren<StickerSequence>();
            for (var i = 0; i < coverStickers.Length && i < coverEmblems.Length && i < stickers.Length; i++)
            {
                Show(coverStickers[i], stickers[i].Sprite);
                Show(coverEmblems[i], stickers[i].Silhouette);
            }
        }

        // Swaps the picture and fits it inside the box the old one took on the cover, so neighbours never overlap.
        private static void Show(SpriteRenderer renderer, Sprite sprite)
        {
            var before = renderer.sprite.bounds.size;
            var after = sprite.bounds.size;
            renderer.transform.localScale *= Mathf.Min(before.x / after.x, before.y / after.y);
            renderer.sprite = sprite;
        }

        // Start, not Awake: the bake renders the cover and page, which needs the scene fully set up.
        private void Start()
        {
            var categories = new HashSet<string>();
            foreach (var sticker in FindObjectsByType<StickerSequence>(FindObjectsSortMode.None)) categories.Add(sticker.Category);
            _categories = categories.Count;
            var book = bookRoots[0];
            _leaf = BakeSheet("Leaf", new Renderer[] { pageSheet }, pageSheet.bounds, pageSheet.color, coverSortingOrder - 2, leafCurlRadius, coverZ + 0.1f, book);
            var cover = coverParts[0];
            var coverColor = cover is SpriteRenderer sprite ? sprite.color : Color.clear;
            _cover = BakeSheet("Cover", coverParts, cover.bounds, coverColor, coverSortingOrder, coverCurlRadius, coverZ, book);
            _cover.BackColor = coverInside;
            foreach (var part in coverParts) part.enabled = false;
            foreach (var sticker in coverStickers)
            {
                sticker.enabled = false;
                sticker.color = new Color(1f, 1f, 1f, 0f);
            }

            _rootRest = new Vector3[bookRoots.Length];
            for (var i = 0; i < bookRoots.Length; i++)
            {
                _rootRest[i] = bookRoots[i].position;
                bookRoots[i].position += (Vector3)enterOffset;
            }
            _cardRest = new Vector3[cards.Length];
            for (var i = 0; i < cards.Length; i++)
            {
                _cardRest[i] = cards[i].position;
                cards[i].position += Vector3.up * cardDropHeight;
            }
            PlayIntro();
        }

        private void OnDestroy() => _sequence?.Kill();

        // Order in which cards got stuck (0, 1, 2): the stickers pitch their note by it.
        public int NextStuckIndex() => _stuck++;

        // The card already collecting this category, else the leftmost empty one; null while all are taken
        // or the book is not open yet.
        public StickerCard FreeCard(string category)
        {
            if (!_open) return null;
            StickerCard empty = null;
            foreach (var card in cards)
            {
                var slot = card.GetComponent<StickerCard>();
                if (slot == null) continue;
                if (slot.Accepts(category)) return slot;
                if (empty == null && !slot.Occupied) empty = slot;
            }
            return empty;
        }

        // A card's surface has flown off: that category is done.
        public void Cleared()
        {
            if (++_cleared == _categories) PlayEnding();
        }

        // A sheet hinged on its left edge: progress 0 lies shut over the page, 1 is turned over to the left.
        private StickerPeel BakeSheet(string sheetName, Renderer[] parts, Bounds area, Color edge, int sortingOrder, float curlRadius, float z, Transform parent)
        {
            var sheet = StickerPeel.Bake(sheetName, parts, area, new Vector2(0.5f, 0.5f), edge, peelMaterial, sortingOrder, sheetResolution, bakePixelsPerUnit);
            var position = sheet.transform.position;
            sheet.transform.position = new Vector3(position.x, position.y, z);
            sheet.transform.SetParent(parent, true);
            sheet.GetComponent<Collider>().enabled = false; // taps are for the stickers under it
            sheet.SetPeelDirectionLocal(Vector2.left);
            sheet.CurlRadius = curlRadius;
            sheet.LiftAngle = 180f;
            sheet.Progress = 0f;
            return sheet;
        }

        // The bend is wide mid-turn and tightens toward the turned-over end.
        private Tween Turn(StickerPeel sheet, float curlRadius, float to, float duration, Ease ease) =>
            DOTween.To(() => sheet.Progress, v =>
            {
                sheet.Progress = v;
                sheet.CurlRadius = Mathf.Lerp(curlRadius, flatCurlRadius, v * v);
            }, to, duration).SetEase(ease);

        private void PlayIntro()
        {
            _sequence = DOTween.Sequence().SetLink(gameObject);
            for (var i = 0; i < bookRoots.Length; i++)
                _sequence.Insert(0f, bookRoots[i].DOMove(_rootRest[i], enterDuration).SetEase(enterEase));

            var openAt = enterDuration + openDelay;
            _sequence.InsertCallback(openAt + bookOpenSoundDelay, () => Play(bookOpenClip, bookOpenVolume));
            _sequence.Insert(openAt, Turn(_cover, coverCurlRadius, 1f, coverTurnDuration, turnEase));
            _sequence.Insert(openAt + leafDelay, Turn(_leaf, leafCurlRadius, 1f, leafTurnDuration, turnEase));
            for (var i = 0; i < cards.Length; i++)
                _sequence.Insert(openAt + cardDropDelay + i * cardStagger, cards[i].DOMove(_cardRest[i], cardDropDuration).SetEase(Ease.OutBack));
            _sequence.AppendCallback(() => _open = true);
        }

        private void PlayEnding()
        {
            _open = false;
            _sequence?.Kill();
            _sequence = DOTween.Sequence().SetLink(gameObject).AppendInterval(startDelay);

            // The leaf comes back first, the cover lands on it: the intro in reverse.
            _sequence.InsertCallback(startDelay + bookCloseSoundDelay, () => Play(bookCloseClip, bookCloseVolume));
            _sequence.Insert(startDelay, Turn(_leaf, leafCurlRadius, 0f, leafTurnDuration, turnEase));
            var shutAt = startDelay + leafDelay + coverTurnDuration;
            _sequence.Insert(startDelay + leafDelay, Turn(_cover, coverCurlRadius, 0f, coverTurnDuration, Ease.InQuad)); // accelerates into the slam
            for (var i = 0; i < cards.Length; i++)
            {
                var card = cards[cards.Length - 1 - i];
                _sequence.Insert(startDelay + i * cardStagger, card.DOMoveY(card.position.y + cardDropHeight, cardExitDuration).SetEase(Ease.InBack));
            }

            _sequence.InsertCallback(shutAt, Slam);
            for (var i = 0; i < coverStickers.Length; i++)
            {
                var sticker = coverStickers[i];
                var body = sticker.transform;
                var rest = body.localScale;
                var at = shutAt + slapDelay + i * slapStagger;
                _sequence.InsertCallback(at, () => sticker.enabled = true);
                _sequence.Insert(at, body.DOScale(rest, slapDuration).From(rest * slapFrom).SetEase(Ease.InQuad)); // accelerates into the cover
                _sequence.Insert(at, sticker.DOFade(1f, slapDuration * 0.5f));
                _sequence.InsertCallback(at + slapDuration, () => Slap(sticker));
                _sequence.Insert(at + slapDuration, body.DOPunchScale(new Vector3(rest.x * slapSquash, -rest.y * slapSquash, 0f), slapSettle, 1, 0.5f));
            }
            _sequence.Insert(shutAt, bookRoots[0].DOPunchScale(-Vector3.one * slamPunch, slamDuration, 1, 0f));

            // The hand holds the bottom-left corner: everything swings and travels about that point.
            var grip = new GameObject("BookGrip").transform;
            grip.SetParent(transform, false);
            grip.position = pageSheet.bounds.min;
            var liftAt = shutAt + slamDuration + holdDuration;
            _sequence.InsertCallback(liftAt, () =>
            {
                foreach (var root in bookRoots) root.SetParent(grip, true);
            });
            _sequence.InsertCallback(liftAt + throwSoundDelay, () => Play(throwClip, throwVolume));
            var from = grip.position;
            var lifted = from + (Vector3)liftOffset;
            var gone = lifted + (Vector3)throwOffset;
            // One tween, so the swing flows into the throw without a stop in between.
            _sequence.Insert(liftAt, DOVirtual.Float(0f, 1f, throwDuration, t =>
            {
                grip.position = Vector3.Lerp(Vector3.Lerp(from, lifted, t), Vector3.Lerp(lifted, gone, t), t);
                grip.rotation = Quaternion.Euler(0f, 0f, throwSpin * t);
            }).SetEase(throwEase));
            _sequence.AppendCallback(() =>
            {
                _level++;
                SceneReplay.Replay(); // a fresh book slides in with the next level's stickers
            });
        }

        private void Play(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }

        private void Slap(SpriteRenderer sticker)
        {
            if (slapBurst == null) return;
            var fx = Instantiate(slapBurst, sticker.transform.position, slapBurst.transform.rotation);
            fx.Play(true);
            Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
        }

        private void Slam()
        {
            if (cameraFeedback != null) cameraFeedback.ZoomPunch(zoomPunch, zoomDuration);
            if (confetti == null)
            {
                Play(confettiClip, confettiVolume);
                return;
            }
            var fx = Instantiate(confetti, _cover.transform.position + confettiOffset, confetti.transform.rotation);
            DontDestroyOnLoad(fx.gameObject); // keeps falling over the next book instead of vanishing with the scene
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var leftSystems = new List<ParticleSystem>();
            var rightSystems = new List<ParticleSystem>();
            foreach (var system in fx.GetComponentsInChildren<ParticleSystem>())
            {
                if (system == fx) continue;
                var main = system.main;
                main.startDelay = 0f;
                if (system.transform.localPosition.x < 0f) leftSystems.Add(system);
                else rightSystems.Add(system);
            }
            var life = Mathf.Max(confettiLeftAt, confettiRightAt) + fx.main.duration + fx.main.startLifetime.constantMax;
            AudioSource jingleSource = null;
            if (confettiClip != null)
            {
                // The jingle outlasts the scene reload, so it plays from the confetti that survives it.
                jingleSource = fx.gameObject.AddComponent<AudioSource>();
                jingleSource.clip = confettiClip;
                jingleSource.volume = confettiVolume;
                jingleSource.spatialBlend = 0f;
                jingleSource.playOnAwake = false;
                jingleSource.Play();
                life = Mathf.Max(life, confettiClip.length);
            }
            StartCoroutine(FireConfettiSynced(fx, leftSystems, rightSystems, jingleSource));
            Destroy(fx.gameObject, life);
        }

        // Fires each corner directly against the jingle's audio clock so frame hitches never drift the bursts off the puffs.
        private IEnumerator FireConfettiSynced(ParticleSystem fx, List<ParticleSystem> left, List<ParticleSystem> right, AudioSource source)
        {
            var leftFired = false;
            var rightFired = false;
            var startTime = Time.time;
            var clipFreq = source != null && source.clip != null ? (float)source.clip.frequency : 0f;
            var lastSampleTime = 0f;
            var lastSampleReal = Time.realtimeSinceStartup;

            while (fx != null && (!leftFired || !rightFired))
            {
                float elapsed;
                if (Time.captureFramerate > 0 || source == null || clipFreq <= 0f)
                {
                    elapsed = Time.time - startTime;
                }
                else if (source.isPlaying)
                {
                    var sampleTime = source.timeSamples / clipFreq;
                    if (sampleTime > 0f)
                    {
                        if (sampleTime != lastSampleTime)
                        {
                            lastSampleTime = sampleTime;
                            lastSampleReal = Time.realtimeSinceStartup;
                        }
                        elapsed = lastSampleTime + Mathf.Min(Time.realtimeSinceStartup - lastSampleReal, 0.03f);
                    }
                    else
                    {
                        elapsed = Time.time - startTime > 0.1f ? Time.time - startTime : 0f;
                    }
                }
                else
                {
                    elapsed = Mathf.Max(Time.time - startTime, source.clip.length);
                }

                if (!leftFired && elapsed >= confettiLeftAt)
                {
                    leftFired = true;
                    foreach (var ps in left) if (ps != null) ps.Play(false);
                }
                if (!rightFired && elapsed >= confettiRightAt)
                {
                    rightFired = true;
                    foreach (var ps in right) if (ps != null) ps.Play(false);
                }
                if (leftFired && rightFired) yield break;
                yield return null;
            }
        }
    }
}
