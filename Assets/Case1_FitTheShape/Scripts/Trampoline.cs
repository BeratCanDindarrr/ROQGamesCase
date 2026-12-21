using DG.Tweening;
using UnityEngine;

namespace RoqCase.FitTheShape
{
    // Scissor-lift trampoline under a deck shape. Lift moves the top plate along the model's up axis (local z of the
    // FBX parts) and opens the scissor arms so their axles stay on both plates.
    public class Trampoline : MonoBehaviour
    {
        [SerializeField] private Transform top;
        [SerializeField] private Transform scissor;
        [SerializeField] private Transform armA;
        [SerializeField] private Transform armB;

        [Header("Model dimensions (SM_Trampoline.fbx units)")]
        [SerializeField] private float plateThickness = 0.07f;
        [SerializeField] private float armLength = 0.68f;
        [SerializeField] private float axleRadius = 0.042f;

        [Header("Spring (follow-through)")]
        [Tooltip("Damped bounce after the launch: oscillations until it is back at rest.")]
        [SerializeField] private float springDuration = 1.4f;
        [SerializeField] private float springFrequency = 2.2f;
        [SerializeField] private float springDamping = 2.8f;

        private float _restTopZ;
        private float _lift;

        // How far the top plate is from rest right now, in world space.
        public Vector3 TopOffset => top.parent.TransformVector(0f, 0f, _lift);

        private void Awake() => _restTopZ = top.localPosition.z;

        // Lift is in model units: negative compresses, positive opens.
        public void SetLift(float lift)
        {
            _lift = lift;
            var topZ = _restTopZ + lift;
            top.localPosition = new Vector3(top.localPosition.x, top.localPosition.y, topZ);
            scissor.localPosition = new Vector3(scissor.localPosition.x, scissor.localPosition.y, (plateThickness + topZ) * 0.5f);
            var span = (topZ - axleRadius) - (plateThickness + axleRadius);
            var angle = Mathf.Asin(Mathf.Clamp(span / armLength, 0f, 0.98f)) * Mathf.Rad2Deg;
            armA.localRotation = Quaternion.Euler(0f, angle, 0f);
            armB.localRotation = Quaternion.Euler(0f, -angle, 0f);
        }

        // ShapeLauncher uses OnUpdate to follow the plate, which would replace DOVirtual.Float's setter.
        public Tween DOLift(float lift, float duration, Ease ease) =>
            DOTween.To(() => _lift, SetLift, lift, duration).SetEase(ease).SetLink(gameObject);

        // From the given lift, a damped cosine back to rest.
        public Tween DOSpringToRest(float from)
        {
            return DOVirtual.Float(0f, 1f, springDuration, t =>
            {
                var s = t * springDuration;
                SetLift(from * Mathf.Exp(-springDamping * s) * Mathf.Cos(2f * Mathf.PI * springFrequency * s) * (1f - t));
            }).SetEase(Ease.Linear).SetLink(gameObject);
        }
    }
}
