using UnityEngine;

public class FollowAndFlip : MonoBehaviour
{
    [Header("References")]
    public GameObject luna;
    public Transform butterfly;
    public SpriteRenderer butterflyRenderer;

    [Header("Input")]
    public KeyCode toggleFollowKey = KeyCode.B;
    public bool allowToggleInput = true;

    [Header("B Input (Tap vs Hold)")]
    public float holdThreshold = 0.2f;

    [Header("Summon")]
    public float summonSpeed = 6f;
    public float summonStopDistance = 0.15f;

    [Header("Follow Settings")]
    public float followSpeed = 5f;
    public float followDistance = 0.7f;
    public float horizontalOffset = 0.5f;
    public float offsetFlipSpeed = 3f;
    public bool startFollowing = false;

    [Header("Facing")]
    public float lunaMovementDeadZone = 0.001f;
    public float faceTowardLunaDeadZone = 0.02f;

    [Header("Hover")]
    public float groundHoverAmplitude = 0.08f;
    public float groundHoverFrequency = 3.5f;
    public float idleHoverAmplitudeMultiplier = 1f;

    [Header("Idle Height Offset")]
    public float idleHeightAboveLuna = 1.2f;

    private enum MovementState
    {
        Idle,
        Summoning,
        Following,
        Settling
    }

    private MovementState _state = MovementState.Idle;
    private bool _initialized;
    private bool _isFacingRight = true;
    private bool _lastGroundTravelWasRight = true;
    private bool _bHeld;
    private bool _flutterTriggered;
    private float _bHoldStarted;
    private Transform _followTarget;
    private float _currentHorizontalOffset;
    private float _targetHorizontalOffset;
    private float _lastLunaX;
    private float _idleHoverBaseY;
    private float _idleHoverTime;
    private float _settleTargetY;
    private float _nextPlayerSearchTime;
    private ButterflyMistFlutter _flutter;

    private void Start()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (_initialized)
            return;

        if (butterfly == null)
            butterfly = transform;

        if (butterflyRenderer == null)
            butterflyRenderer = butterfly.GetComponentInChildren<SpriteRenderer>(true);

        _flutter = GetComponent<ButterflyMistFlutter>();
        _state = startFollowing ? MovementState.Following : MovementState.Idle;
        _targetHorizontalOffset = -Mathf.Abs(horizontalOffset);
        _currentHorizontalOffset = _targetHorizontalOffset;
        _idleHoverBaseY = butterfly.position.y;
        _initialized = true;

        RefreshFollowTarget(true);
        ApplyVisualFacing();
    }

    private void OnEnable()
    {
        if (!_initialized)
            return;

        RefreshFollowTarget(true);

        if (_followTarget != null)
            _lastLunaX = _followTarget.position.x;

        // Another butterfly ability may have moved us while disabled.
        if (_state == MovementState.Idle)
            CaptureCurrentIdleHeight();
    }

    private void OnDisable()
    {
        ResetInput();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ResetInput();
    }

    private void Update()
    {
        Initialize();
        RefreshFollowTarget();
        HandleInput();
    }

    private void LateUpdate()
    {
        if (butterfly == null || Time.deltaTime <= 0f)
            return;

        UpdateGroundFacingAndOffset();

        switch (_state)
        {
            case MovementState.Summoning:
                UpdateSummoning();
                break;
            case MovementState.Following:
                FollowLunaGround();
                break;
            case MovementState.Settling:
                UpdateSettling();
                break;
            default:
                ApplyIdleGroundHover();
                break;
        }

        FaceTowardLuna();
    }

    private void RefreshFollowTarget(bool forceSearch = false)
    {
        if (luna == null || !luna.activeInHierarchy)
        {
            _followTarget = null;

            if (!forceSearch && Time.unscaledTime < _nextPlayerSearchTime)
                return;

            _nextPlayerSearchTime = Time.unscaledTime + 0.25f;
            luna = GameObject.FindWithTag("Player");
        }

        if (luna == null)
            return;

        Transform newTarget = luna.transform;
        if (_followTarget == newTarget)
            return;

        _followTarget = newTarget;
        _lastLunaX = newTarget.position.x;

        if (butterfly != null)
        {
            _lastGroundTravelWasRight = newTarget.position.x >= butterfly.position.x;
            _targetHorizontalOffset = _lastGroundTravelWasRight
                ? -Mathf.Abs(horizontalOffset)
                : Mathf.Abs(horizontalOffset);
            _currentHorizontalOffset = _targetHorizontalOffset;
        }

        FaceTowardLuna();
    }

    private void HandleInput()
    {
        if (!allowToggleInput || Time.timeScale <= 0f)
        {
            ResetInput();
            return;
        }

        if (Input.GetKeyDown(toggleFollowKey))
        {
            ResetInput();

            // Preserve the original immediate summon when B is pressed while idle.
            if (_state == MovementState.Idle || _state == MovementState.Settling)
            {
                SetFollowing(true);
                return;
            }

            _bHeld = true;
            _bHoldStarted = Time.time;
        }

        if (!_bHeld)
            return;

        float heldTime = Time.time - _bHoldStarted;
        float threshold = Mathf.Max(0f, holdThreshold);

        if (Input.GetKeyUp(toggleFollowKey))
        {
            bool wasTap = !_flutterTriggered && heldTime < threshold;
            ResetInput();

            if (wasTap)
                ToggleFollowing();

            return;
        }

        // Recover if a key-up event is missed.
        if (!Input.GetKey(toggleFollowKey))
        {
            ResetInput();
            return;
        }

        if (!_flutterTriggered && heldTime >= threshold)
        {
            _flutterTriggered = true;

            if (_flutter != null)
                _flutter.StartFlutter();
        }
    }

    private void ResetInput()
    {
        bool stopFlutter = _flutterTriggered;
        _bHeld = false;
        _flutterTriggered = false;
        _bHoldStarted = 0f;

        if (stopFlutter && _flutter != null)
            _flutter.StopFlutter();
    }

    public void ToggleFollowing()
    {
        Initialize();
        SetFollowing(_state != MovementState.Following &&
                     _state != MovementState.Summoning);
    }

    public void SetFollowing(bool shouldFollow)
    {
        Initialize();
        RefreshFollowTarget();

        if (shouldFollow)
        {
            if (_state == MovementState.Following || _state == MovementState.Summoning)
                return;

            _state = MovementState.Summoning;
            return;
        }

        if (_state == MovementState.Idle || _state == MovementState.Settling)
            return;

        if (_followTarget == null || butterfly == null)
        {
            EnterIdle();
            return;
        }

        _settleTargetY = _followTarget.position.y + idleHeightAboveLuna;
        _state = MovementState.Settling;
    }

    public bool IsFollowing()
    {
        return _state == MovementState.Following;
    }

    public bool IsSummoning()
    {
        return _state == MovementState.Summoning;
    }

    public void ForceFaceTowardLuna()
    {
        Initialize();
        RefreshFollowTarget();
        FaceTowardLuna();
    }

    public void CaptureCurrentIdleHeight()
    {
        if (butterfly != null)
        {
            _idleHoverBaseY = butterfly.position.y;
            _idleHoverTime = 0f;
        }
    }

    public void SnapBackToFollowWithoutSummon()
    {
        Initialize();
        RefreshFollowTarget();
        _state = MovementState.Following;
        CaptureCurrentIdleHeight();
    }

    private void UpdateSummoning()
    {
        if (_followTarget == null)
            return;

        Vector3 goal = _followTarget.position;
        goal.z = butterfly.position.z;

        float stopDistance = Mathf.Max(0f, summonStopDistance);
        float distance = Vector2.Distance(butterfly.position, goal);

        if (distance > stopDistance)
        {
            // Stop at the arrival boundary, rather than overshooting into Luna.
            float step = Mathf.Min(Mathf.Max(0f, summonSpeed) * Time.deltaTime,
                                   distance - stopDistance);
            butterfly.position = Vector3.MoveTowards(butterfly.position, goal, step);
        }

        if (Vector2.Distance(butterfly.position, goal) <= stopDistance + 0.0001f)
            _state = MovementState.Following;
    }

    private void UpdateGroundFacingAndOffset()
    {
        if (_followTarget == null)
            return;

        float lunaX = _followTarget.position.x;
        float lunaDX = lunaX - _lastLunaX;
        _lastLunaX = lunaX;

        // Preserve the configured dead zone at 60 FPS, scaling it with frame time.
        float deadZone = Mathf.Max(0f, lunaMovementDeadZone) * Time.deltaTime * 60f;
        if (Mathf.Abs(lunaDX) > deadZone)
            _lastGroundTravelWasRight = lunaDX > 0f;

        _targetHorizontalOffset = _lastGroundTravelWasRight
            ? -Mathf.Abs(horizontalOffset)
            : Mathf.Abs(horizontalOffset);

        _currentHorizontalOffset = Mathf.Lerp(
            _currentHorizontalOffset,
            _targetHorizontalOffset,
            SmoothFactor(offsetFlipSpeed));
    }

    private void FollowLunaGround()
    {
        if (_followTarget == null)
            return;

        float hoverY = Mathf.Sin(Time.time * groundHoverFrequency) * groundHoverAmplitude;
        Vector3 goal = _followTarget.position + new Vector3(
            _currentHorizontalOffset,
            followDistance + hoverY,
            0f);

        goal.z = butterfly.position.z;
        butterfly.position = Vector3.Lerp(butterfly.position, goal, SmoothFactor(followSpeed));
    }

    private void UpdateSettling()
    {
        Vector3 position = butterfly.position;
        position.y = Mathf.Lerp(position.y, _settleTargetY, SmoothFactor(followSpeed));

        if (Mathf.Abs(position.y - _settleTargetY) <= 0.01f || followSpeed <= 0f)
        {
            position.y = _settleTargetY;
            butterfly.position = position;
            EnterIdle();
            return;
        }

        butterfly.position = position;
    }

    private void EnterIdle()
    {
        _state = MovementState.Idle;
        CaptureCurrentIdleHeight();
    }

    private void ApplyIdleGroundHover()
    {
        float hoverY = Mathf.Sin(_idleHoverTime * groundHoverFrequency) *
                       groundHoverAmplitude * idleHoverAmplitudeMultiplier;
        Vector3 position = butterfly.position;
        position.y = _idleHoverBaseY + hoverY;
        butterfly.position = position;
        _idleHoverTime += Time.deltaTime;
    }

    private float SmoothFactor(float speed)
    {
        return 1f - Mathf.Exp(-Mathf.Max(0f, speed) * Time.deltaTime);
    }

    private void FaceTowardLuna()
    {
        if (_followTarget == null || butterfly == null)
            return;

        float difference = _followTarget.position.x - butterfly.position.x;
        float deadZone = Mathf.Max(0f, faceTowardLunaDeadZone);

        if (difference > deadZone)
            _isFacingRight = true;
        else if (difference < -deadZone)
            _isFacingRight = false;

        ApplyVisualFacing();
    }

    private void ApplyVisualFacing()
    {
        if (butterflyRenderer != null)
            butterflyRenderer.flipX = _isFacingRight;
    }
}
