using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.Stickerdom
{
    // Once every card is filled: the cards hop in a wave with a shine, confetti rises from the card row
    // and the empty page steps back so the finished cards hold the frame.
    public class StickerFinale : MonoBehaviour
    {
        [Tooltip("Left to right; the wave runs in this order.")]
        [SerializeField] private Transform[] cards;
        [Tooltip("Wait after the last card's own impact, so its squash has settled.")]
        [SerializeField] private float startDelay = 0.35f;

        [Header("Card wave (action)")]
        [SerializeField] private float hopHeight = 0.35f;
        [SerializeField] private float hopScale = 0.06f;
        [SerializeField] private float hopDuration = 0.26f;
        [SerializeField] private float stagger = 0.08f;

        [Header("Confetti (impact, with the last hop)")]
        [SerializeField] private ParticleSystem confetti;
        [SerializeField] private Vector3 confettiOffset = new Vector3(0f, 0.5f, -1f);

        [Header("Page (settle: steps back)")]
        [SerializeField] private Transform page;
        [SerializeField] private float pageScale = 0.96f;
        [SerializeField, Range(0f, 1f)] private float pageDim = 0.8f;
        [SerializeField] private float pageDuration = 0.4f;

        [Header("Sound")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip finaleClip;
        [SerializeField, Range(0f, 1f)] private float finaleVolume = 1f;

        private int _stuck;
        private readonly List<StickerSequence> _filled = new List<StickerSequence>();
        private Sequence _sequence;

        private void OnDestroy() => _sequence?.Kill();

        // Order in which cards got stuck (0, 1, 2): the stickers pitch their note by it.
        public int NextStuckIndex() => _stuck++;

        public void Filled(StickerSequence sticker)
        {
            _filled.Add(sticker);
            if (_filled.Count == cards.Length) Play();
        }

        private void Play()
        {
            _sequence = DOTween.Sequence().SetLink(gameObject).AppendInterval(startDelay);
            for (var i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                var at = startDelay + i * stagger;
                _sequence.Insert(at, card.DOPunchPosition(Vector3.up * hopHeight, hopDuration, 1, 0f));
                _sequence.Insert(at, card.DOPunchScale(Vector3.one * hopScale, hopDuration, 1, 0f));
                var sticker = _filled.Find(s => s.transform.parent == card);
                if (sticker != null) _sequence.Insert(at, sticker.PlayShine());
            }

            _sequence.InsertCallback(startDelay + (cards.Length - 1) * stagger, () =>
            {
                if (audioSource != null && finaleClip != null) audioSource.PlayOneShot(finaleClip, finaleVolume);
                if (confetti == null) return;
                var fx = Instantiate(confetti, transform.position + confettiOffset, confetti.transform.rotation);
                fx.Play(true);
                Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
            });

            if (page == null) return;
            _sequence.Insert(startDelay, page.DOScale(page.localScale * pageScale, pageDuration).SetEase(Ease.OutSine));
            foreach (var sprite in page.GetComponentsInChildren<SpriteRenderer>())
            {
                var c = sprite.color;
                _sequence.Insert(startDelay, sprite.DOColor(new Color(c.r * pageDim, c.g * pageDim, c.b * pageDim, c.a), pageDuration).SetEase(Ease.OutSine));
            }
        }
    }
}
