using System.Collections;
using DG.Tweening;
using RoqCase.Common;
using UnityEngine;

namespace RoqCase.Buca
{
    // After a goal the camera dives into the hole, the scene starts over in the dark, and a round opening lets the new
    // round in around the puck before the camera pulls back. Sits on the scene camera (orthographic).
    [DefaultExecutionOrder(-100)] // Frame narrow screens before CameraFeedback caches the zoom.
    public class RoundTransition : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");

        // Carried over the scene reload.
        private static bool _arriving;

        [SerializeField] private Renderer iris;
        [Tooltip("The puck the new round opens on.")]
        [SerializeField] private Transform puck;

        [Header("Dive into the hole")]
        [Tooltip("Lets the celebration play out first.")]
        [SerializeField] private float hold = 0.45f;
        [SerializeField] private float diveDuration = 0.8f;
        [SerializeField] private Ease diveEase = Ease.InQuad;
        [Tooltip("Camera size at the bottom of the dive: the hole fills the screen.")]
        [SerializeField] private float diveSize = 0.6f;
        [Tooltip("Last part of the dive in which the screen goes dark.")]
        [SerializeField, Range(0.05f, 1f)] private float darkenPart = 0.12f;

        [Header("Open on the new round")]
        [SerializeField] private float openDuration = 0.4f;
        [Tooltip("The opening starts this wide, in screen heights, so the dark never lingers.")]
        [SerializeField] private float openFrom = 0.06f;
        [Tooltip("Camera size as the opening appears.")]
        [SerializeField] private float arriveSize = 4.5f;

        [Header("Pull back (starts with the opening)")]
        [SerializeField] private float pullBackDuration = 1.3f;
        [Tooltip("Gentle start, long soft tail, no overshoot.")]
        [SerializeField] private AnimationCurve pullBackCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.35f, 0.6f, 1.7f, 1.7f), new Keyframe(1f, 1f, 0f, 0f));

        private Camera _camera;
        private Vector3 _restPosition;
        private float _restSize;
        private Color _dark;

        public bool Busy { get; private set; }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographicSize *= Mathf.Max(1f, (9f / 16f) / _camera.aspect);
            _restPosition = transform.position;
            _restSize = _camera.orthographicSize;
            _dark = iris.material.GetColor(ColorId);
            Busy = _arriving;
            iris.enabled = _arriving;
            SetIris(0f, 1f);
        }

        // Start, so that CameraFeedback has noted the resting view before the camera moves.
        private IEnumerator Start()
        {
            if (!_arriving) yield break;
            _arriving = false;
            var focus = puck.position;
            LookAt(focus, arriveSize, 1f);
            // The frames right after a load are long; starting on them would skip most of the opening.
            yield return null;
            yield return null;
            Arrive(focus);
        }

        public void Leave(Vector3 hole)
        {
            Busy = true;
            SetIris(0f, 0f);
            iris.enabled = true;
            DOTween.Sequence().SetLink(gameObject)
                .AppendInterval(hold)
                .AppendCallback(() => BucaSfx.Instance.Dive())
                .Append(DOVirtual.Float(0f, 1f, diveDuration, t => LookAt(hole, diveSize, t)).SetEase(diveEase))
                .Insert(hold + diveDuration * (1f - darkenPart),
                    DOVirtual.Float(0f, 1f, diveDuration * darkenPart, t => SetIris(0f, t)).SetEase(Ease.Linear))
                .OnComplete(() =>
                {
                    _arriving = true;
                    SceneReplay.Replay();
                });
        }

        private void Arrive(Vector3 focus)
        {
            var corner = 0.5f * Mathf.Sqrt(1f + _camera.aspect * _camera.aspect);
            BucaSfx.Instance.Arrive();
            DOTween.Sequence().SetLink(gameObject)
                .Append(DOVirtual.Float(1f, 0f, pullBackDuration, t => LookAt(focus, arriveSize, t)).SetEase(pullBackCurve))
                .Insert(0f, DOVirtual.Float(openFrom, corner * 1.05f, openDuration, r => SetIris(r, 1f)).SetEase(Ease.InQuad))
                .InsertCallback(openDuration, () => iris.enabled = false)
                .OnComplete(() => Busy = false);
        }

        // closeness 0 = the resting view, 1 = point in the middle of the screen at closeSize. The size changes by an even
        // factor and the point crosses the screen evenly, so the zoom never throws it off the edge.
        private void LookAt(Vector3 point, float closeSize, float closeness)
        {
            var size = _restSize * Mathf.Pow(closeSize / _restSize, closeness);
            var toPoint = Vector3.ProjectOnPlane(point - _restPosition, transform.forward);
            _camera.orthographicSize = size;
            transform.position = _restPosition + toPoint * (1f - (1f - closeness) * size / _restSize);
        }

        private void SetIris(float radius, float alpha)
        {
            iris.material.SetFloat(RadiusId, radius);
            iris.material.SetColor(ColorId, new Color(_dark.r, _dark.g, _dark.b, alpha));
        }
    }
}
