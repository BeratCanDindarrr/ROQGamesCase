using System.Collections.Generic;
using DG.Tweening;
using RoqCase.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoqCase.Buca
{
    // Pull the puck back and let go: it shoots off, banks around the arch, losing speed to the floor and the walls (only
    // the bumper gives any back), and knocks the green blocks along its way aside. Once it has touched every one of them that blows
    // the lid off the hole where the puck started; once the puck gets back there it rolls round the lip, drops in and the game ends. The spinning arm can swat it away at any time; a shot that
    // misses rolls out, ready for another flick from where it stopped.
    public class PuckSequence : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Transform puck;
        [SerializeField] private Collider[] walls;
        [Tooltip("Its first material (the trim) flashes on a bounce.")]
        [SerializeField] private Renderer wallRenderer;
        [Tooltip("Box around the spinning arm, on the object that spins.")]
        [SerializeField] private BoxCollider arm;
        [SerializeField] private BlockCluster blocks;
        [SerializeField] private GoalHole goal;
        [SerializeField] private AimPreview aim;
        [SerializeField] private CameraFeedback cameraFeedback;
        [SerializeField] private RoundTransition transition;

        [Header("VFX")]
        [SerializeField] private ParticleSystem starTrail;
        [SerializeField] private TrailRenderer trail;
        [SerializeField] private ParticleSystem wallHitVfx;
        [SerializeField] private ParticleSystem shatterVfx;
        [SerializeField, Min(1)] private int chipsPerImpact = 8;
        [Tooltip("Light on the ground that travels with the puck, brighter the faster it goes.")]
        [SerializeField] private SpriteRenderer travelGlow;
        [SerializeField, Range(0f, 1f)] private float travelGlowAlpha = 0.7f;
        [SerializeField] private float travelGlowFade = 0.15f;
        [Tooltip("Scratch the puck leaves on the ice. Not a child of the puck: it must not shrink with it.")]
        [SerializeField] private TrailRenderer iceTrack;
        [Tooltip("Once the puck is caught by the hole the scratch is drawn in from its far end over this long.")]
        [SerializeField] private float iceTrackRetract = 0.8f;

        [Header("Aim (anticipation)")]
        [Tooltip("Letting go closer than this to where the drag began cancels the shot.")]
        [SerializeField] private float minPull = 0.5f;
        [SerializeField] private float maxPull = 3f;
        [Tooltip("How far the puck itself gives at full pull.")]
        [SerializeField] private float pullBack = 0.55f;
        [Tooltip("The shot may be turned by up to this many degrees if that makes it reach the blocks, or the hole once it is open.")]
        [SerializeField] private float assistAngle = 9f;
        [SerializeField, Min(0.1f)] private float assistStep = 0.5f;
        [Tooltip("The beam glides to a new assisted direction over about this long instead of snapping.")]
        [SerializeField] private float assistGlide = 0.08f;

        [Header("Shot (action)")]
        [Tooltip("Speed at the weakest and the strongest pull.")]
        [SerializeField] private Vector2 speed = new Vector2(20f, 28f);
        [Tooltip("Speed the floor takes off the puck every second.")]
        [SerializeField, Min(0.1f)] private float friction = 5f;
        [SerializeField] private float puckRadius = 0.57f;
        [SerializeField] private float castHeight = 0.3f;
        [SerializeField, Range(0f, 0.6f)] private float flightStretch = 0.28f;
        [SerializeField] private float stretchIn = 0.08f;

        [Header("Wall bounce")]
        [Tooltip("Part of its speed the puck keeps after a wall.")]
        [SerializeField, Range(0.1f, 1f)] private float wallKeepSpeed = 0.9f;
        [Tooltip("Meeting a wall at less than this many degrees the puck slides along it instead of bouncing off; that is what carries it round the arch. 0 = always bounce.")]
        [SerializeField, Range(0f, 60f)] private float slideAngle = 25f;
        [SerializeField, Range(0f, 0.6f)] private float bounceSquash = 0.3f;
        [SerializeField] private float bounceRecover = 0.12f;
        [SerializeField] private float bounceShake = 0.04f;
        [SerializeField] private float bounceShakeDuration = 0.12f;
        [SerializeField] private Color wallFlash = new Color(0.35f, 1f, 1f);
        [SerializeField] private float wallFlashDuration = 0.3f;

        [Header("Bumper (impact)")]
        [Tooltip("The only thing on the table that speeds the puck up.")]
        [SerializeField] private Collider bumper;
        [SerializeField, Min(1f)] private float bumperBoost = 1.5f;
        [Tooltip("The bumper never pushes the puck past this.")]
        [SerializeField] private float maxSpeed = 36f;
        [SerializeField] private float bumperPunch = 0.35f;
        [SerializeField] private float bumperPunchDuration = 0.3f;
        [SerializeField] private float bumperHitStop = 0.04f;
        [SerializeField] private float bumperShake = 0.08f;

        [Header("Spinning arm")]
        [Tooltip("Must match the obstacle's animation clip.")]
        [SerializeField] private float armDegreesPerSecond = 180f;
        [Tooltip("0 = the arm only shoves the puck along, 1 = the puck bounces off at full speed.")]
        [SerializeField, Range(0f, 1f)] private float armBounciness = 0.8f;
        [Tooltip("The arm always sends the puck off at least this fast, even when both were moving the same way.")]
        [SerializeField] private float armMinSpeed = 15f;
        [Tooltip("The puck always leaves the arm's surface at least this fast, so it never rides along behind a side that is turning away.")]
        [SerializeField] private float armMinKick = 8f;
        [Tooltip("Squeezed between the arm and a wall the puck is hit again and again; only the first hit in this time is felt and heard.")]
        [SerializeField] private float armHitCooldown = 0.15f;
        [SerializeField] private float armHitStop = 0.04f;
        [SerializeField] private float armShake = 0.09f;
        [SerializeField] private float armShakeDuration = 0.2f;

        [Header("Block hit (impact)")]
        [SerializeField, Range(0f, 0.08f)] private float hitStopDuration = 0.05f;
        [SerializeField] private float hitShake = 0.15f;
        [SerializeField] private float hitShakeDuration = 0.35f;
        [SerializeField] private float hitZoom = 0.025f;
        [SerializeField] private float hitZoomDuration = 0.35f;


        [Header("Round the lip and in")]
        [Tooltip("The open hole catches the puck when its centre comes this close. Must be larger than the puck's radius.")]
        [SerializeField] private float captureRadius = 0.95f;
        [SerializeField] private float lipDuration = 0.85f;
        [SerializeField] private float lipDegrees = 450f;
        [SerializeField] private float lipRadius = 0.78f;
        [Tooltip("Part of the roll in which the puck reaches the lip.")]
        [SerializeField, Range(0.05f, 0.9f)] private float reachLipBy = 0.3f;
        [SerializeField] private float endRadius = 0.2f;
        [SerializeField] private float lipSink = 0.35f;
        [SerializeField] private float lipTilt = 28f;
        [Tooltip("Size of the puck by the end of its slide round the lip; the drop shrinks it on to Drop Scale.")]
        [SerializeField, Range(0.1f, 1f)] private float lipScale = 0.65f;
        [SerializeField] private float dropDuration = 0.26f;
        [SerializeField] private float dropDepth = 3.2f;
        [SerializeField] private float dropScale = 0.3f;

        [Header("Goal (satisfaction)")]
        [Tooltip("Into the drop: the moment the puck is out of sight.")]
        [SerializeField, Range(0f, 1f)] private float celebrateAt = 0.7f;
        [Tooltip("Entry speeds that give the weakest and the strongest gust.")]
        [SerializeField] private Vector2 gustSpeed = new Vector2(13f, 28f);
        [Tooltip("Shake at the weakest and the strongest gust.")]
        [SerializeField] private Vector2 goalShake = new Vector2(0.06f, 0.15f);
        [SerializeField] private float goalShakeDuration = 0.35f;
        [SerializeField] private float goalZoom = 0.03f;
        [SerializeField] private float goalZoomDuration = 0.45f;

        private const float SightRadius = 0.02f;

        private enum State { Idle, Aiming, Moving, Scoring }

        private State _state;
        private Camera _camera;
        private Transform _rig;
        private Dictionary<Collider, float> _bounce;
        private Material _wallTrim;
        private Color _wallColor;
        private Vector3 _rest;
        private Vector3 _grab;
        private Pointer _aimPointer;
        private bool _hasAim;
        private readonly PuckPath _sight = new PuckPath();
        private float _power;
        private float _assist;
        private float _shownAssist;
        private float _assistVelocity;
        private Vector3 _direction;
        private float _speed;
        private readonly PuckPath _flight = new PuckPath();
        private float _distance;
        private int _nextBounce;
        private Vector3 _pulled;
        private bool _blocksHit;
        private float _launchedAt;
        private bool _holeOpen;
        private float _nextArmFeedback;
        private float _stretch = 1f;
        private Tween _stretchTween;
        private Tween _wallTween;

        private void Awake()
        {
            _camera = Camera.main;
            SetBounces();
            _wallTrim = wallRenderer.material;
            _wallColor = _wallTrim.GetColor(BaseColor);

            // Scaling this parent along its heading squashes the puck in any direction without turning its star.
            _rig = new GameObject("PuckRig").transform;
            _rig.position = _rest = puck.position;
            puck.SetParent(_rig, true);
            starTrail.transform.SetParent(_rig, false);
            trail.transform.SetParent(_rig, false);
            trail.emitting = false;
        }

        // Keeps the speeds tunable while playing.
        private void OnValidate()
        {
            if (_bounce != null) SetBounces();
        }

        private void SetBounces()
        {
            _bounce = new Dictionary<Collider, float>();
            foreach (var wall in walls) _bounce[wall] = wallKeepSpeed;
            if (bumper != null) _bounce[bumper] = bumperBoost;
        }

        private void Update()
        {
            if (_state == State.Moving) Travel();
            if (_state >= State.Moving || transition.Busy) return;
            var pointer = _state == State.Aiming ? _aimPointer : Pointer.current;
            if (pointer == null || !pointer.added)
            {
                if (_state == State.Aiming)
                {
                    Aim(Vector3.zero);
                    Release();
                }
                return;
            }

            if (_state == State.Idle && pointer.press.wasPressedThisFrame)
            {
                if (GroundPoint(pointer, out _grab))
                {
                    _state = State.Aiming;
                    _aimPointer = pointer;
                    _assist = _shownAssist = _assistVelocity = 0f;
                    // Halfway up to the camera, so no wall or post covers it.
                    aim.ShowGrab(Vector3.Lerp(_grab, _camera.ScreenToWorldPoint(pointer.position.ReadValue()), 0.5f));
                }
            }
            else if (_state == State.Aiming && pointer.press.isPressed)
            {
                if (GroundPoint(pointer, out var at)) Aim(_grab - at);
            }
            else if (_state == State.Aiming)
            {
                Release();
            }
        }

        private bool GroundPoint(Pointer pointer, out Vector3 point)
        {
            var ray = _camera.ScreenPointToRay(pointer.position.ReadValue());
            var hit = new Plane(Vector3.up, _rest).Raycast(ray, out var distance);
            point = ray.GetPoint(distance);
            return hit;
        }

        // pull points where the puck will go: opposite to the drag.
        public void Aim(Vector3 pull)
        {
            if (_state >= State.Moving) return;
            pull.y = 0f;
            if (pull == Vector3.zero || pull.magnitude < minPull)
            {
                _hasAim = false;
                aim.HideMarker();
                Pose(_rest, _rig.rotation, 1f);
                return;
            }

            _power = Mathf.InverseLerp(minPull, maxPull, pull.magnitude);
            FindPath(pull.normalized);
            _hasAim = true;
            _shownAssist = Mathf.SmoothDamp(_shownAssist, _assist, ref _assistVelocity, assistGlide);
            _sight.Trace(_rest, Quaternion.Euler(0f, _shownAssist, 0f) * pull.normalized, speed.y,
                friction, SightRadius, castHeight, _bounce, maxSpeed, slideAngle, Target);
            aim.Show(_sight, _power);
            // Follows the finger, not the assisted direction, so it never twitches when the assist changes.
            Pose(_rest - pull.normalized * (pullBack * _power), Quaternion.LookRotation(pull), 1f);
        }

        // Without a pull strong enough to aim, letting go just cancels.
        public void Release()
        {
            if (_state >= State.Moving) return;
            aim.Hide();
            _aimPointer = null;
            _state = State.Idle;
            if (!_hasAim) return;
            BucaSfx.Instance.Flick();
            _launchedAt = Time.time;
            Shoot();
        }

        // Looks for a turn that reaches the target, nearest to the one already in use first, so the beam glides with the
        // finger instead of flickering between equally good turns.
        private void FindPath(Vector3 direction)
        {
            var launchSpeed = Mathf.Lerp(speed.x, speed.y, _power);
            // Only the open hole is a target. Before that, no assisted turn can succeed.
            var step = Mathf.Max(0.1f, assistStep);
            for (var change = 0f; _holeOpen && change <= assistAngle * 2f; change += step)
            {
                for (var side = change == 0f ? 1 : -1; side <= 1; side += 2)
                {
                    var turn = _assist + change * side;
                    if (Mathf.Abs(turn) > assistAngle) continue;
                    Trace(Quaternion.Euler(0f, turn, 0f) * direction, launchSpeed);
                    if (!_flight.ReachesTarget) continue;
                    _assist = turn;
                    return;
                }
            }
            _assist = 0f;
            Trace(direction, launchSpeed);
        }

        private void Trace(Vector3 direction, float launchSpeed) =>
            _flight.Trace(_rest, direction, launchSpeed, friction, puckRadius, castHeight, _bounce, maxSpeed, slideAngle, Target);

        // Until the lid comes off there is nothing to aim at: the puck just has to find the blocks that are still green.
        private Bounds? Target => _holeOpen
            ? new Bounds(goal.transform.position, Vector3.one * (2f * (captureRadius - puckRadius)))
            : (Bounds?)null;

        private void Shoot()
        {
            _aimPointer = null;
            _state = State.Moving;
            _hasAim = false;
            _distance = 0f;
            _nextBounce = 1;
            _speed = _flight.Corners[0].Speed;
            _pulled = _rig.position - _rest;
            starTrail.Play();
            if (!trail.emitting) trail.Clear();
            trail.emitting = true;
            StretchTo(1f + flightStretch, stretchIn);
        }

        // Stepped by hand, not tweened: the speed changes along the way with the floor, every wall and the bumper.
        private void Travel()
        {
            _distance = Mathf.Min(_distance + _speed * Time.deltaTime, _flight.Length);
            var position = _flight.PointAt(_distance, out _direction);
            _speed = _flight.SpeedAt(_distance);
            // It starts pulled back behind the path; blend that away over the first stretch.
            if (pullBack > 0f) position += _pulled * Mathf.Clamp01(1f - _distance / (pullBack * 3f));
            // Back to round as it slows down.
            Pose(position, Quaternion.LookRotation(_direction), Mathf.Lerp(1f, _stretch, _speed / _flight.Corners[0].Speed));
            while (_nextBounce < _flight.Corners.Count - 1 && _flight.Corners[_nextBounce].Distance <= _distance)
                Bounce(_flight.Corners[_nextBounce++]);

            if (_distance < _flight.Length) return;
            if (_flight.ReachesTarget) RollIn(goal.transform.position, _direction, _speed);
            else RollOut();
        }

        // After the Animator has turned the arm this frame.
        private void LateUpdate()
        {
            var strength = _state == State.Moving ? Mathf.Clamp01(_speed / speed.y) : 0f;
            BucaSfx.Instance.Glide(strength);
            UpdateTravelGlow(strength);
            if (_state == State.Scoring) return;
            if (blocks.Shove(_rig.position, puckRadius, _state == State.Moving ? _direction * _speed : Vector3.zero) > 0)
                HitBlocks();
            if (!_holeOpen && blocks.AllHit) OpenHole();
            if (!TouchesArm(_rig.position, out var contact, out var normal)) return;

            var spin = Vector3.up * (armDegreesPerSecond * Mathf.Deg2Rad);
            var armVelocity = Vector3.Cross(spin, Vector3.ProjectOnPlane(contact - arm.transform.position, Vector3.up));
            var velocity = _state == State.Moving ? _direction * _speed : Vector3.zero;
            var closing = Vector3.Dot(velocity - armVelocity, normal);
            if (closing >= 0f) return;

            aim.Hide();
            velocity -= normal * ((1f + armBounciness) * closing);
            // Missing speed is added away from the arm: speeding up the whole vector would drive a puck that is still
            // following the arm straight back into it.
            var along = Vector3.ProjectOnPlane(velocity, normal);
            var kick = Mathf.Sqrt(Mathf.Max(0f, armMinSpeed * armMinSpeed - along.sqrMagnitude));
            velocity = along + normal * Mathf.Max(Vector3.Dot(velocity, normal), kick, armMinKick);
            if (Time.time >= _nextArmFeedback)
            {
                HitStop.Play(armHitStop);
                BucaSfx.Instance.ArmHit();
                cameraFeedback.Shake(armShake, armShakeDuration);
                PlayAt(wallHitVfx, contact, normal);
            }
            _nextArmFeedback = Time.time + armHitCooldown;
            _stretch = 1f - bounceSquash;

            _rest = new Vector3(contact.x, _rest.y, contact.z) + normal * puckRadius;
            Pose(_rest, Quaternion.LookRotation(velocity), _stretch);
            Trace(velocity.normalized, velocity.magnitude);
            Shoot();
        }

        private void OpenHole()
        {
            _holeOpen = true;
            goal.Open();
            blocks.OpenHole(goal.transform.position);
            if (_state != State.Moving) return;
            // Still rolling: carry on from here, now with the hole to fall into.
            _rest = _rig.position;
            Trace(_direction, _speed);
            Shoot();
        }

        private void UpdateTravelGlow(float strength)
        {
            var target = travelGlowAlpha * strength;
            var color = travelGlow.color;
            color.a = Mathf.MoveTowards(color.a, target, travelGlowAlpha / travelGlowFade * Time.deltaTime);
            travelGlow.color = color;
            travelGlow.transform.position = new Vector3(_rig.position.x, travelGlow.transform.position.y, _rig.position.z);
            iceTrack.transform.position = new Vector3(_rig.position.x, iceTrack.transform.position.y, _rig.position.z);
        }

        // Worked out from the transform: the collider itself only catches up on the next physics step.
        private bool TouchesArm(Vector3 position, out Vector3 contact, out Vector3 normal)
        {
            var body = arm.transform;
            var local = body.InverseTransformPoint(position) - arm.center;
            var half = arm.size * 0.5f;
            var nearest = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), local.y, Mathf.Clamp(local.z, -half.z, half.z));
            // Centre already inside the arm: leave through the nearer long side.
            var inside = nearest == local;
            if (inside) nearest.x = local.x >= 0f ? half.x : -half.x;

            contact = body.TransformPoint(nearest + arm.center);
            var away = Vector3.ProjectOnPlane(inside ? contact - position : position - contact, Vector3.up);
            normal = away.sqrMagnitude > 0f ? away.normalized : body.right * Mathf.Sign(nearest.x);
            return inside || away.magnitude < puckRadius;
        }

        private void RollOut()
        {
            starTrail.Stop();
            trail.emitting = false;
            _stretchTween?.Kill();
            _stretch = 1f;
            _rest = _rig.position;
            Pose(_rest, _rig.rotation, _stretch);
            _state = State.Idle;
        }

        private void Bounce(PuckPath.Corner corner)
        {
            // A slide is travel, not an impact: the arch would otherwise fire this on every facet.
            if (corner.Slide) return;
            _stretch = 1f - bounceSquash;
            StretchTo(1f + flightStretch, bounceRecover);
            var kicked = corner.Collider == bumper;
            BucaSfx.Instance.Bounce(kicked ? 1f : Mathf.Clamp01(_speed / speed.y));
            cameraFeedback.Shake(kicked ? bumperShake : bounceShake, bounceShakeDuration);
            PlayAt(wallHitVfx, corner.Point - corner.Normal * puckRadius + Vector3.up * castHeight, corner.Normal);
            if (kicked)
            {
                HitStop.Play(bumperHitStop);
                bumper.transform.DOComplete();
                bumper.transform.DOPunchScale(Vector3.one * bumperPunch, bumperPunchDuration).SetLink(bumper.gameObject);
                return;
            }

            _wallTween?.Kill();
            _wallTrim.SetColor(BaseColor, wallFlash);
            _wallTween = _wallTrim.DOColor(_wallColor, BaseColor, wallFlashDuration).SetEase(Ease.InQuad).SetLink(gameObject);
        }

        // The first block is the big impact; the rest of the row only ticks, or the feedback would drown the run.
        private void HitBlocks()
        {
            shatterVfx.transform.SetPositionAndRotation(_rig.position + _direction * puckRadius + Vector3.up * castHeight,
                Quaternion.LookRotation(Vector3.up + _direction));
            shatterVfx.Emit(chipsPerImpact);
            if (_blocksHit)
            {
                BucaSfx.Instance.Bounce(Mathf.Clamp01(_speed / speed.y));
                cameraFeedback.Shake(bounceShake, bounceShakeDuration);
                return;
            }

            _blocksHit = true;
            BucaSfx.Instance.Smash();
            if (_state == State.Moving && hitStopDuration > 0f) HitStop.Play(hitStopDuration);
            cameraFeedback.Shake(hitShake, hitShakeDuration);
            cameraFeedback.ZoomPunch(hitZoom, hitZoomDuration);
            if (_state != State.Moving) return;
            _stretch = 1f - bounceSquash;
            StretchTo(1f + flightStretch, bounceRecover);
        }

        // Round the lip, leaning into the hole and sinking, then straight down.
        private void RollIn(Vector3 hole, Vector3 direction, float entrySpeed)
        {
            _state = State.Scoring;
            _stretch = 1f - bounceSquash;
            StretchTo(1f, bounceRecover);
            var start = Vector3.ProjectOnPlane(_rig.position - hole, Vector3.up);
            var startAngle = Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg;
            var turn = Vector3.Cross(start, direction).y >= 0f ? 1f : -1f;
            var ground = _rest.y;
            var gust = Mathf.InverseLerp(gustSpeed.x, gustSpeed.y, entrySpeed);
            goal.Whirl(direction, turn, gust);
            blocks.Blow(hole, direction, turn, gust);
            // Shortening its lifetime eats the scratch up from the oldest end towards the puck. Starting from the age of
            // this shot, not the full lifetime, or nothing would be seen to happen for the first part.
            iceTrack.time = Mathf.Min(iceTrack.time, Time.time - _launchedAt);
            DOTween.To(() => iceTrack.time, v => iceTrack.time = v, 0f, iceTrackRetract)
                .SetEase(Ease.Linear).SetLink(iceTrack.gameObject);

            DOTween.Sequence().SetLink(gameObject)
                .Append(DOVirtual.Float(0f, 1f, lipDuration, t =>
                {
                    var radius = t < reachLipBy
                        ? DOVirtual.EasedValue(start.magnitude, lipRadius, t / reachLipBy, Ease.OutQuad)
                        : DOVirtual.EasedValue(lipRadius, endRadius, (t - reachLipBy) / (1f - reachLipBy), Ease.InQuad);
                    var outward = Quaternion.Euler(0f, startAngle + turn * lipDegrees * t, 0f) * Vector3.forward;
                    var heading = Quaternion.LookRotation(Vector3.Cross(Vector3.up, outward) * turn);
                    var lean = Quaternion.AngleAxis(lipTilt * Mathf.Clamp01(t / reachLipBy - 0.5f), Vector3.Cross(Vector3.up, -outward));
                    var position = new Vector3(hole.x, ground - lipSink * t * t, hole.z) + outward * radius;
                    Pose(position, lean * heading, _stretch);
                    _rig.localScale *= Mathf.Lerp(1f, lipScale, t * t);
                }).SetEase(Ease.Linear))
                .AppendCallback(() =>
                {
                    trail.emitting = false;
                    BucaSfx.Instance.Drop();
                })
                .Append(_rig.DOMoveY(ground - dropDepth, dropDuration).SetEase(Ease.InQuad))
                .Join(_rig.DOScale(dropScale, dropDuration).SetEase(Ease.InQuad))
                .InsertCallback(lipDuration + dropDuration * celebrateAt, () =>
                {
                    starTrail.Stop();
                    goal.Celebrate();
                    cameraFeedback.Shake(Mathf.Lerp(goalShake.x, goalShake.y, gust), goalShakeDuration);
                    cameraFeedback.ZoomPunch(goalZoom, goalZoomDuration);
                    transition.Leave(hole);
                })
                // Only the puck: its star particles may still be fading out.
                .AppendCallback(() => puck.gameObject.SetActive(false));
        }

        private void StretchTo(float value, float duration)
        {
            _stretchTween?.Kill();
            _stretchTween = DOTween.To(() => _stretch, v => _stretch = v, value, duration).SetEase(Ease.OutQuad).SetLink(gameObject);
        }

        // Scales along the heading and the other way across, so the volume holds. The star keeps pointing the same way
        // while the puck lies flat; once it leans over the lip it turns with the heading.
        private void Pose(Vector3 position, Quaternion rotation, float stretch)
        {
            var star = puck.rotation;
            _rig.SetPositionAndRotation(position, rotation);
            var across = 1f / Mathf.Sqrt(stretch);
            _rig.localScale = new Vector3(across, across, stretch);
            if ((rotation * Vector3.up).y > 0.999f) puck.rotation = star;
        }

        private static void PlayAt(ParticleSystem vfx, Vector3 position, Vector3 forward)
        {
            vfx.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            vfx.Play();
        }
    }
}
