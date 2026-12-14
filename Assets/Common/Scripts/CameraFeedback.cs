using DG.Tweening;
using UnityEngine;

namespace RoqCase.Common
{
    // Small camera feedback for impacts: positional shake and a zoom punch. Put it on the scene camera.
    [RequireComponent(typeof(Camera))]
    public class CameraFeedback : MonoBehaviour
    {
        [SerializeField] private float defaultShakeStrength = 0.12f;
        [SerializeField] private float defaultShakeDuration = 0.25f;
        [SerializeField] private int shakeVibrato = 18;
        [SerializeField] private float defaultZoomPunch = 0.03f;
        [SerializeField] private float defaultZoomDuration = 0.3f;

        private Camera _camera;
        private Vector3 _restPosition;
        private float _restZoom;
        private Tween _shake;
        private Tween _zoom;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _restPosition = transform.localPosition;
            _restZoom = CurrentZoom;
        }

        private void OnDestroy()
        {
            _shake?.Kill();
            _zoom?.Kill();
        }

        public void Shake() => Shake(defaultShakeStrength, defaultShakeDuration);

        public void Shake(float strength, float duration)
        {
            _shake?.Kill();
            transform.localPosition = _restPosition;
            _shake = transform.DOShakePosition(duration, strength, shakeVibrato, 90f, false, true)
                .SetUpdate(true)
                .OnKill(() => transform.localPosition = _restPosition);
        }

        // amount > 0 zooms in by that fraction (0.03 = 3%), then springs back.
        public void ZoomPunch() => ZoomPunch(defaultZoomPunch, defaultZoomDuration);

        public void ZoomPunch(float amount, float duration)
        {
            _zoom?.Kill();
            CurrentZoom = _restZoom;
            _zoom = DOTween.Punch(() => new Vector3(CurrentZoom, 0f, 0f),
                    v => CurrentZoom = v.x,
                    new Vector3(-_restZoom * amount, 0f, 0f), duration, 6, 0.6f)
                .SetUpdate(true)
                .OnKill(() => CurrentZoom = _restZoom);
        }

        private float CurrentZoom
        {
            get => _camera.orthographic ? _camera.orthographicSize : _camera.fieldOfView;
            set
            {
                if (_camera.orthographic) _camera.orthographicSize = value;
                else _camera.fieldOfView = value;
            }
        }
    }
}
