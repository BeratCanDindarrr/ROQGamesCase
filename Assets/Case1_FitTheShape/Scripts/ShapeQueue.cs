using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace RoqCase.FitTheShape
{
    // Supply under the trampolines. Each child is a column, its children are the cells from front to back, and each cell
    // starts with one shape in it, of a different kind each within a column. Taking a front shape slides its column up and a random one pops in behind, until the
    // column has handed out its share.
    public class ShapeQueue : MonoBehaviour
    {
        private const string ShapePrefix = "Shape_";

        [Tooltip("Shapes each column hands out in total, the visible ones included. Keep columns x this = holes per row x DrumRows' row count, and a multiple of the number of kinds.")]
        [SerializeField] private int shapesPerColumn = 6;

        [Header("Slide up (follow-through)")]
        [Tooltip("Wait after a tap, so the column only moves up once the front shape has cleared its place.")]
        [SerializeField] private float slideDelay = 0.26f;
        [SerializeField] private float slideDuration = 0.3f;
        [SerializeField] private Ease slideEase = Ease.OutBack;
        [Tooltip("Extra delay per cell further back, so the column follows like a chain.")]
        [SerializeField] private float slideStagger = 0.05f;
        [Header("Slinky step (the shapes already in the column)")]
        [SerializeField] private float slinkyDuration = 0.42f;
        [SerializeField] private float slinkyHeight = 0.55f;
        [Tooltip("Part of the step the base leaves after the top: more stretches and bends it more; 0 moves it as a rigid block.")]
        [SerializeField, Range(0f, 0.9f)] private float slinkySpread = 0.2f;

        [Tooltip("A tap on a column that is still stepping forward plays the rest of the step this many times faster.")]
        [SerializeField] private float hurryTimeScale = 4f;

        [Tooltip("How far behind the last cell a new shape appears, in cell spacings.")]
        [SerializeField] private float spawnOffset = 0.8f;
        [Tooltip("How fast the ground shadow of a taken shape fades out.")]
        [SerializeField] private float shadowFadeDuration = 0.12f;

        private class Column
        {
            public readonly List<Transform> Cells = new List<Transform>();
            public readonly List<Transform> Shapes = new List<Transform>();
            public readonly List<Transform> Bag = new List<Transform>();
            public int Left;
            // The column's shapes stepping forward after the last take.
            public Sequence Step;
        }

        private readonly List<Column> _columns = new List<Column>();
        // One switched-off copy per kind of shape; new shapes are cloned from these.
        private readonly List<Transform> _templates = new List<Transform>();

        private void Awake()
        {
            foreach (Transform columnRoot in transform)
            {
                var column = new Column();
                foreach (Transform cell in columnRoot)
                {
                    column.Cells.Add(cell);
                    var shadow = cell.GetComponentInChildren<SpriteRenderer>();
                    foreach (Transform child in cell)
                        if (child.name.StartsWith(ShapePrefix)) column.Shapes.Add(child);
                    // The ground shadow belongs to the shape from here on: it slides up and grows with it, and the
                    // copies made from the templates bring their own.
                    shadow.transform.SetParent(column.Shapes[column.Shapes.Count - 1], true);
                }
                column.Left = shapesPerColumn - column.Shapes.Count;
                _columns.Add(column);
            }

            foreach (var column in _columns)
                foreach (var shape in column.Shapes)
                {
                    // The shape models come without colliders; the tap ray needs one.
                    if (shape.GetComponent<Collider>() == null) shape.gameObject.AddComponent<BoxCollider>();
                    if (_templates.Exists(t => t.name == shape.name)) continue;
                    var template = Instantiate(shape);
                    template.name = shape.name;
                    template.localScale = shape.localScale;
                    template.gameObject.SetActive(false);
                    _templates.Add(template);
                }

            // The shapes a column shows are the start of its first round; the kinds it doesn't show complete it.
            foreach (var column in _columns)
                column.Bag.AddRange(_templates.FindAll(t => !column.Shapes.Exists(s => s.name == t.name)));
        }

        public bool IsFront(Transform shape) => FindByFront(shape) != null;

        private Column FindByFront(Transform shape) => _columns.Find(c => c.Shapes.Count > 0 && c.Shapes[0] == shape);

        // The shape's column is still stepping forward: the rest of that step plays fast and then runs when it is done.
        // False if the column is at rest.
        public bool Hurry(Transform shape, System.Action then)
        {
            var step = FindByFront(shape)?.Step;
            if (step == null || !step.IsActive() || step.IsComplete()) return false;
            step.timeScale = hurryTimeScale;
            step.OnComplete(() => then());
            return true;
        }

        // Hands the front shape over and refills the column behind it. Returns the shape's size at rest on a trampoline.
        public Vector3 Take(Transform shape)
        {
            var column = FindByFront(shape);
            column.Shapes.RemoveAt(0);
            // Its ground shadow stays behind and fades as the shape leaves the floor.
            var shadow = shape.GetComponentInChildren<SpriteRenderer>();
            shadow.transform.SetParent(transform, true);
            shadow.DOFade(0f, shadowFadeDuration).SetLink(shadow.gameObject).OnComplete(() => Destroy(shadow.gameObject));

            if (column.Left > 0) Add(column);

            column.Step = DOTween.Sequence().SetLink(gameObject);
            for (var i = 0; i < column.Shapes.Count; i++)
            {
                var moving = column.Shapes[i];
                moving.SetParent(column.Cells[i], true);
                var delay = slideDelay + i * slideStagger;
                if (moving.localScale == Vector3.zero)
                {
                    // The new one pops in at the back.
                    column.Step.Insert(delay, moving.DOLocalMove(Vector3.zero, slideDuration).SetEase(slideEase));
                    column.Step.Insert(delay, moving.DOScale(_templates[0].localScale, slideDuration).SetEase(slideEase));
                    continue;
                }
                var cell = column.Cells[i];
                column.Step.Insert(delay,
                    Slinky.Hop(moving, () => cell.position, _templates[0].localScale, slinkyHeight, slinkyDuration, slinkySpread, false));
            }
            return _templates[0].localScale;
        }

        private void Add(Column column)
        {
            column.Left--;
            var lastCell = column.Cells[column.Cells.Count - 1];
            var template = Draw(column);
            var added = Instantiate(template, lastCell);
            added.name = template.name;
            added.position = lastCell.position + (lastCell.position - column.Cells[column.Cells.Count - 2].position) * spawnOffset;
            added.localRotation = Quaternion.identity;
            added.localScale = Vector3.zero;
            added.gameObject.SetActive(true);
            column.Shapes.Add(added);
        }

        // Random order, but every kind comes once per round of a column. A drum row also needs one of each, so at most
        // one shape of each kind can be left waiting and the five trampolines never fill up for good.
        private Transform Draw(Column column)
        {
            if (column.Bag.Count == 0) column.Bag.AddRange(_templates);
            var index = Random.Range(0, column.Bag.Count);
            var template = column.Bag[index];
            column.Bag.RemoveAt(index);
            return template;
        }
    }
}
