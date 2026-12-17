using UnityEngine;

namespace RoqCase.Buca
{
    // Aim marker on the ground: a short spike pointing along the shot, a thin ring that slides back with the pull and a
    // soft glow under the puck. It shows direction and power only, not the bounces.
    // A dot stays where the drag began: going back there cancels.
    public class AimPreview : MonoBehaviour
    {
        private const int RingPoints = 40;
        // How deep the spike runs into a wall, which hides that part, so its cut end never shows.
        private const float IntoWall = 0.3f;

        [SerializeField] private LineRenderer beam;
        [SerializeField] private LineRenderer ring;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer grabDot;
        [SerializeField] private float height = 0.14f;

        [Header("Spike")]
        [Tooltip("Length of the spike at the weakest and the strongest pull.")]
        [SerializeField] private Vector2 spikeLength = new Vector2(1.6f, 4.5f);
        [SerializeField] private float spikeWidth = 0.9f;
        [SerializeField] private Color spikeBase = new Color(1f, 1f, 1f, 0.1f);
        [SerializeField] private Color spikeTip = new Color(1f, 1f, 1f, 0.85f);

        [Header("Ring")]
        [SerializeField] private float ringSize = 0.75f;
        [Tooltip("How far the ring slides back at full pull.")]
        [SerializeField] private float ringPull = 0.95f;

        [Header("Glow")]
        [Tooltip("Opacity of the glow at the weakest and the strongest pull.")]
        [SerializeField] private Vector2 glowAlpha = new Vector2(0.25f, 0.8f);

        private void Awake()
        {
            beam.positionCount = 2;
            beam.startWidth = spikeWidth;
            beam.startColor = spikeBase;
            ring.positionCount = RingPoints;
            ring.loop = true;
            Hide();
        }

        public void Hide()
        {
            HideMarker();
            grabDot.enabled = false;
        }

        // The dot stays while the finger is down.
        public void HideMarker() => SetVisible(false);

        public void ShowGrab(Vector3 point)
        {
            grabDot.transform.position = point;
            grabDot.enabled = true;
        }

        // sight: the line of the shot itself, traced without the puck's width.
        public void Show(PuckPath sight, float power)
        {
            SetVisible(true);
            var lift = Vector3.up * height;
            var start = sight.Corners[0].Point;
            sight.PointAt(0f, out var direction);

            // A wall in the way cuts the spike off rather than shortening it, so its shape holds steady while aiming.
            var full = Mathf.Lerp(spikeLength.x, spikeLength.y, power);
            var reach = full;
            var corner = sight.Corners[1];
            var facing = -Vector3.Dot(direction, corner.Normal);
            if (facing > 0f) reach = Mathf.Min(full, corner.Distance + IntoWall / facing);
            var cut = reach / full;
            beam.endWidth = spikeWidth * (1f - cut);
            beam.endColor = Color.Lerp(spikeBase, spikeTip, cut);
            beam.SetPosition(0, start + lift);
            beam.SetPosition(1, start + direction * reach + lift);

            var center = start - direction * (ringPull * power) + lift;
            for (var i = 0; i < RingPoints; i++)
            {
                var angle = i * Mathf.PI * 2f / RingPoints;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringSize);
            }

            glow.transform.position = center;
            var color = glow.color;
            color.a = Mathf.Lerp(glowAlpha.x, glowAlpha.y, power);
            glow.color = color;
        }

        private void SetVisible(bool visible)
        {
            beam.enabled = visible;
            ring.enabled = visible;
            glow.enabled = visible;
        }
    }
}
