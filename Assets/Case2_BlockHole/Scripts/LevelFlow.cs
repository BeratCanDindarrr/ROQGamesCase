using System.Linq;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.BlockHole
{
    // Entry: the board is already there and its blocks drop onto their cells from above, one after another.
    // When every block is in its hole, the board slides out to the left and the next level slides in from the right.
    public class LevelFlow : MonoBehaviour
    {
        [Tooltip("The level in the scene at the start.")]
        [SerializeField] private Transform board;
        [Tooltip("Level prefabs, played in order after the one in the scene, then over again.")]
        [SerializeField] private GameObject[] levels;
        [SerializeField] private BlockDragInput input;

        [Header("Blocks drop in (entry)")]
        [Tooltip("Height above its cell a block starts its drop from.")]
        [SerializeField] private float dropHeight = 3f;
        [Tooltip("Smoke prefab the landing blocks emit from; one copy serves every block.")]
        [SerializeField] private ParticleSystem landDust;
        [SerializeField] private float dropDelay = 0.1f;
        [Tooltip("Delay between blocks, left to right.")]
        [SerializeField] private float dropStagger = 0.1f;
        [Tooltip("From the last block starting its fall until the blocks can be picked up.")]
        [SerializeField] private float dropSettle = 0.45f;

        [Header("Next level (follow-through)")]
        [Tooltip("From the last block breaking until the board leaves; long enough for its hole to close.")]
        [SerializeField] private float nextDelay = 1.6f;
        [Tooltip("World units the boards travel; more than the screen is wide.")]
        [SerializeField] private float slideDistance = 11f;
        [SerializeField] private float slideDuration = 0.6f;
        [SerializeField] private Ease slideEase = Ease.InOutCubic;

        private DraggableBlock[] _blocks;
        private ParticleSystem _dust;
        private int _next;
        private bool _leaving;

        private void Start()
        {
            if (landDust != null) _dust = Instantiate(landDust, transform);
            Enter(board, 0f);
        }

        private void Update()
        {
            if (_leaving || levels.Length == 0) return;
            foreach (var block in _blocks)
                if (!block.IsDone) return;
            _leaving = true;
            DOVirtual.DelayedCall(nextDelay, Slide, false).SetLink(gameObject);
        }

        private void Enter(Transform level, float wait)
        {
            board = level;
            _blocks = level.GetComponentsInChildren<DraggableBlock>().OrderBy(b => b.transform.position.x).ToArray();
            for (var i = 0; i < _blocks.Length; i++) _blocks[i].DropIn(dropHeight, wait + dropDelay + i * dropStagger, _dust);
            // A block caught in mid-air would be put down wherever it was grabbed.
            input.enabled = false;
            DOVirtual.DelayedCall(wait + dropDelay + _blocks.Length * dropStagger + dropSettle, () => input.enabled = true, false)
                .SetLink(gameObject);
        }

        private void Slide()
        {
            var old = board;
            var place = old.position;
            // Made in place, so everything it measures on waking is where it will end up; then moved off to the right.
            var level = Instantiate(levels[_next], place, old.rotation).transform;
            _next = (_next + 1) % levels.Length;
            Enter(level, slideDuration);
            level.position = place + Vector3.right * slideDistance;

            DOTween.Sequence().SetLink(gameObject)
                .Append(old.DOMoveX(place.x - slideDistance, slideDuration).SetEase(slideEase))
                .Join(level.DOMoveX(place.x, slideDuration).SetEase(slideEase))
                .OnComplete(() =>
                {
                    Destroy(old.gameObject);
                    _leaving = false;
                });
        }
    }
}
