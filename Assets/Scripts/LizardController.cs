using UnityEngine;
using FIMSpace.GroundFitter;

/// <summary>
/// Kinematic Rigidbody surface-crawling controller for a lizard character.
/// Uses multi-point raycasting, forward antenna ray, and outer-corner wrapping
/// to smoothly traverse walls, ceilings, and 90/270-degree corners.
/// 
/// Features:
/// - Directional / Camera-Relative steering (pressing S smoothly turns 180° and crawls forward).
/// - Smooth angular interpolation (Mathf.LerpAngle) so steering feels natural, not jerky or too fast.
/// - Full Animator integration (Idle / Walk / Run crossfade and dynamic speed scaling).
/// - Kinematic physics with Rigidbody.MovePosition and MoveRotation.
/// </summary>
[RequireComponent(typeof(FGroundFitter))]
[RequireComponent(typeof(Rigidbody))]
public class LizardController : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  Movement
    // ─────────────────────────────────────────────
    [Header("Movement")]
    [Tooltip("Base forward crawl speed.")]
    public float moveSpeed = 5f;

    [Tooltip("Movement speed when holding the sprint key.")]
    public float sprintSpeed = 8.5f;

    [Tooltip("Enable sprinting with Left Shift.")]
    public bool enableSprint = true;

    [Tooltip("Acceleration rate when starting to move.")]
    public float accelerationSpeed = 8f;

    [Tooltip("Deceleration rate when stopping.")]
    public float decelerationSpeed = 10f;

    // ─────────────────────────────────────────────
    //  Steering & Rotation Smoothness
    // ─────────────────────────────────────────────
    [Header("Steering & Smoothness")]
    [Tooltip("Smooth rotation speed when steering to face movement direction (higher = snappier, lower = smoother).")]
    public float rotateToTargetSpeed = 7f;

    [Tooltip("Steer relative to Camera view (Standard 3rd-person) or local heading.")]
    public bool useCameraRelativeRotation = true;

    [Tooltip("Optional Camera transform (auto-detected if null).")]
    public Transform cameraTransform;

    // ─────────────────────────────────────────────
    //  Animation
    // ─────────────────────────────────────────────
    [Header("Animation")]
    [Tooltip("Reference to the Animator component (auto-detected if left empty).")]
    public Animator animator;

    [Tooltip("Duration for animation crossfade transitions.")]
    public float transitionDuration = 0.2f;

    [Tooltip("Scale animation playback speed with actual movement speed.")]
    public bool scaleAnimationSpeed = true;

    // ─────────────────────────────────────────────
    //  Multi-Raycast Surface Detection (3-point)
    // ─────────────────────────────────────────────
    [Header("3-Point Surface Raycasts")]
    [Tooltip("Layers the lizard treats as walkable surfaces.")]
    public LayerMask walkableLayers = ~0;

    [Tooltip("Height above the character's pivot from which downward rays originate.")]
    public float rayOriginLift = 0.15f;

    [Tooltip("How far the front/back rays are offset along local forward from center.")]
    public float raySpreadDistance = 0.35f;

    [Tooltip("Maximum downward ray length for surface detection.")]
    public float downRayLength = 1.5f;

    [Tooltip("Desired hover distance above the detected surface.")]
    public float surfaceOffset = 0.18f;

    // ─────────────────────────────────────────────
    //  Forward Antenna Ray (Wall Detection)
    // ─────────────────────────────────────────────
    [Header("Forward Antenna Ray")]
    [Tooltip("How far forward to probe for upcoming walls.")]
    public float antennaLength = 0.85f;

    [Tooltip("Vertical lift of the antenna ray origin above pivot.")]
    public float antennaLift = 0.12f;

    [Tooltip("When the antenna detects a wall, how much its normal contributes to the target (0-1).")]
    [Range(0f, 1f)]
    public float antennaBlend = 0.65f;

    // ─────────────────────────────────────────────
    //  Outer-Corner Wrap Ray
    // ─────────────────────────────────────────────
    [Header("Outer Corner Wrap Ray")]
    [Tooltip("How far ahead the wrap ray origin is placed along local forward.")]
    public float wrapRayForwardOffset = 0.4f;

    [Tooltip("Length of the diagonal wrap ray that catches side faces over ledges.")]
    public float wrapRayLength = 2.2f;

    // ─────────────────────────────────────────────
    //  Smooth Interpolation
    // ─────────────────────────────────────────────
    [Header("Interpolation Speeds")]
    [Tooltip("Slerp speed for aligning to a new surface normal.")]
    public float normalSlerpSpeed = 12f;

    [Tooltip("Lerp speed for snapping position to the surface.")]
    public float positionLerpSpeed = 20f;

    // ─────────────────────────────────────────────
    //  Debug
    // ─────────────────────────────────────────────
    [Header("Debug")]
    [Tooltip("Draw raycast gizmos in the Scene view when selected.")]
    public bool drawGizmos = true;

    // ─────────────────────────────────────────────
    //  Private State
    // ─────────────────────────────────────────────
    private FGroundFitter groundFitter;
    private Rigidbody rb;
    private Vector3 currentNormal = Vector3.up;
    private Vector3 targetPosition;
    private Quaternion targetRotation;

    private float currentSpeed = 0f;
    private string currentAnimation = "";
    private bool hasAnimSpeedParam = false;
    private int animSpeedHash;

    private Vector2 inputVector = Vector2.zero;
    private bool isMoving = false;
    private bool isSprinting = false;

    // ═══════════════════════════════════════════════
    //  Initialization
    // ═══════════════════════════════════════════════

    void Start()
    {
        groundFitter = GetComponent<FGroundFitter>();
        rb = GetComponent<Rigidbody>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        // Auto-detect Animator if not assigned
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animSpeedHash = Animator.StringToHash("AnimationSpeed");

            // Check if AnimatorController contains "AnimationSpeed" float parameter
            foreach (var param in animator.parameters)
            {
                if (param.nameHash == animSpeedHash && param.type == AnimatorControllerParameterType.Float)
                {
                    hasAnimSpeedParam = true;
                    break;
                }
            }
        }

        // Configure Rigidbody for kinematic control
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        currentNormal = transform.up;
        targetPosition = rb.position;
        targetRotation = rb.rotation;

        if (groundFitter != null)
        {
            // Initialize UpAxisRotation to current Y rotation
            groundFitter.UpAxisRotation = transform.eulerAngles.y;

            // Disable FGroundFitter's own Transform.rotation override loop so Rigidbody.MoveRotation has exclusive authority
            groundFitter.enabled = false;
        }
        else
        {
            Debug.LogError("[LizardController] Missing FGroundFitter component!", this);
        }

        // Disable legacy movement/input scripts if still present
        var legacyMove = GetComponent<FGroundFitter_Movement>();
        if (legacyMove != null) legacyMove.enabled = false;
        var legacyInput = GetComponent<FGroundFitter_Input>();
        if (legacyInput != null) legacyInput.enabled = false;
    }

    // ═══════════════════════════════════════════════
    //  Input & Animation (Update)
    // ═══════════════════════════════════════════════

    void Update()
    {
        // Read raw directional input
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        inputVector = new Vector2(h, v);
        isMoving = inputVector.sqrMagnitude > 0.01f;
        isSprinting = enableSprint && Input.GetKey(KeyCode.LeftShift);

        HandleSmoothSteering();
        HandleAnimationLogic();
    }

    /// <summary>
    /// Smoothly rotates the character to face the direction of input.
    /// Pressing S turns 180° smoothly; A and D steer smoothly in arcs.
    /// </summary>
    private void HandleSmoothSteering()
    {
        if (!isMoving || groundFitter == null) return;

        // Calculate input angle (0 = Forward, 90 = Right, 180 = Backward, -90 = Left)
        float inputAngle = Mathf.Atan2(inputVector.x, inputVector.y) * Mathf.Rad2Deg;

        // Reference heading (from camera or character)
        float referenceYaw = 0f;
        if (useCameraRelativeRotation && cameraTransform != null)
        {
            referenceYaw = cameraTransform.eulerAngles.y;
        }

        float targetYaw = referenceYaw + inputAngle;

        // Smoothly interpolate towards the target yaw using Mathf.LerpAngle for organic steering
        groundFitter.UpAxisRotation = Mathf.LerpAngle(groundFitter.UpAxisRotation, targetYaw, Time.deltaTime * rotateToTargetSpeed);
    }

    private void HandleAnimationLogic()
    {
        float targetSpeed = 0f;
        if (isMoving)
        {
            targetSpeed = isSprinting ? sprintSpeed : moveSpeed;
            currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, Time.deltaTime * accelerationSpeed);
        }
        else
        {
            currentSpeed = Mathf.Lerp(currentSpeed, 0f, Time.deltaTime * decelerationSpeed);
            if (currentSpeed < 0.01f) currentSpeed = 0f;
        }

        // 1. Crossfade animation state (Idle / Walk / Run)
        if (currentSpeed > 0.15f)
        {
            if (isSprinting && currentSpeed > moveSpeed + 0.2f)
            {
                CrossFadeAnimation("Run");
            }
            else
            {
                CrossFadeAnimation("Walk");
            }
        }
        else
        {
            CrossFadeAnimation("Idle");
        }

        // 2. Drive AnimationSpeed float parameter on Animator
        if (hasAnimSpeedParam && animator != null)
        {
            float targetAnimSpeed = 0f;
            if (scaleAnimationSpeed && currentSpeed > 0.15f)
            {
                targetAnimSpeed = currentSpeed / moveSpeed;
            }

            float curVal = animator.GetFloat(animSpeedHash);
            animator.SetFloat(animSpeedHash, Mathf.Lerp(curVal, targetAnimSpeed, Time.deltaTime * 10f));
        }
    }

    private void CrossFadeAnimation(string targetState)
    {
        if (animator == null) return;
        if (currentAnimation == targetState) return;

        // Fallback to "Walk" if "Run" doesn't exist in Animator
        if (targetState == "Run" && !animator.HasState(0, Animator.StringToHash("Run")))
        {
            targetState = "Walk";
            if (currentAnimation == targetState) return;
        }

        if (animator.HasState(0, Animator.StringToHash(targetState)))
        {
            animator.CrossFadeInFixedTime(targetState, transitionDuration);
            currentAnimation = targetState;
        }
    }

    // ═══════════════════════════════════════════════
    //  Physics (FixedUpdate) — Move via Rigidbody
    // ═══════════════════════════════════════════════

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // 1. Detect surface with multi-ray + antenna + wrap
        SurfaceResult surface = DetectSurface(isMoving ? 1f : 0f);

        // 2. Smoothly blend toward detected normal
        if (surface.found)
        {
            currentNormal = Vector3.Slerp(currentNormal, surface.normal, dt * normalSlerpSpeed);
            targetPosition = Vector3.Lerp(rb.position, surface.point + currentNormal * surfaceOffset, dt * positionLerpSpeed);
        }

        // 3. Move forward in the direction the lizard is facing
        if (currentSpeed > 0.01f)
        {
            // Project forward direction onto the surface plane so movement hugs the wall
            Vector3 surfaceForward = Vector3.ProjectOnPlane(transform.forward, currentNormal).normalized;
            Vector3 moveStep = surfaceForward * (currentSpeed * dt);

            // Collision gate: only move if no solid obstacle directly ahead
            Vector3 probeOrigin = rb.position + currentNormal * rayOriginLift;
            if (!Physics.Raycast(probeOrigin, surfaceForward, antennaLength * 0.4f, walkableLayers, QueryTriggerInteraction.Ignore))
            {
                targetPosition += moveStep;
            }
        }

        // 4. Build target rotation: align UP to surface normal, rotate Y to UpAxisRotation
        Quaternion normalAlignment = Quaternion.FromToRotation(Vector3.up, currentNormal);
        Quaternion yawRotation = Quaternion.AngleAxis(groundFitter.UpAxisRotation, Vector3.up);
        Quaternion desiredRotation = normalAlignment * yawRotation;
        targetRotation = Quaternion.Slerp(rb.rotation, desiredRotation, dt * normalSlerpSpeed);

        // 5. Apply via Rigidbody (physics-safe, no clipping)
        rb.MovePosition(targetPosition);
        rb.MoveRotation(targetRotation);
    }

    // ═══════════════════════════════════════════════
    //  Multi-Raycast Surface Detection
    // ═══════════════════════════════════════════════

    private struct SurfaceResult
    {
        public bool found;
        public Vector3 normal;
        public Vector3 point;
    }

    /// <summary>
    /// Detects the surface beneath the character using a 3-point raycast system,
    /// a forward antenna ray for upcoming walls, and a wrap ray for outer corners.
    /// Returns the averaged/blended surface normal and closest contact point.
    /// </summary>
    private SurfaceResult DetectSurface(float moveIntent)
    {
        SurfaceResult result = new SurfaceResult { found = false, normal = currentNormal, point = rb.position };

        Vector3 up = transform.up;
        Vector3 fwd = transform.forward;
        Vector3 baseOrigin = rb.position + up * rayOriginLift;
        Vector3 downDir = -up;

        // ── 3-Point downward raycasts (Front / Center / Back) ──
        Vector3 frontOrigin  = baseOrigin + fwd * raySpreadDistance;
        Vector3 centerOrigin = baseOrigin;
        Vector3 backOrigin   = baseOrigin - fwd * raySpreadDistance;

        RaycastHit hitFront, hitCenter, hitBack;
        bool gotFront  = Physics.Raycast(frontOrigin,  downDir, out hitFront,  downRayLength, walkableLayers, QueryTriggerInteraction.Ignore);
        bool gotCenter = Physics.Raycast(centerOrigin, downDir, out hitCenter, downRayLength, walkableLayers, QueryTriggerInteraction.Ignore);
        bool gotBack   = Physics.Raycast(backOrigin,   downDir, out hitBack,   downRayLength, walkableLayers, QueryTriggerInteraction.Ignore);

        // Average the normals and points of all successful hits
        Vector3 avgNormal = Vector3.zero;
        Vector3 avgPoint  = Vector3.zero;
        int hitCount = 0;

        if (gotFront)  { avgNormal += hitFront.normal;  avgPoint += hitFront.point;  hitCount++; }
        if (gotCenter) { avgNormal += hitCenter.normal;  avgPoint += hitCenter.point;  hitCount++; }
        if (gotBack)   { avgNormal += hitBack.normal;    avgPoint += hitBack.point;    hitCount++; }

        if (hitCount > 0)
        {
            avgNormal = (avgNormal / hitCount).normalized;
            avgPoint  /= hitCount;
            result.found  = true;
            result.normal = avgNormal;
            result.point  = avgPoint;
        }

        // ── Forward Antenna Ray (detect upcoming 90° walls) ──
        if (moveIntent > 0.01f)
        {
            Vector3 antennaOrigin = rb.position + up * antennaLift;
            RaycastHit antennaHit;

            if (Physics.Raycast(antennaOrigin, fwd, out antennaHit, antennaLength, walkableLayers, QueryTriggerInteraction.Ignore))
            {
                // Blend the wall normal into the result so the character begins
                // tilting toward the wall before physically reaching it
                result.normal = Vector3.Slerp(result.normal, antennaHit.normal, antennaBlend).normalized;
                result.point  = antennaHit.point;
                result.found  = true;
            }
        }

        // ── Outer-Corner Wrap Ray (catch side faces when stepping over ledges) ──
        if (!result.found || hitCount < 2)
        {
            Vector3 wrapOrigin = baseOrigin + fwd * wrapRayForwardOffset;
            Vector3 wrapDir    = (-fwd - up).normalized;
            RaycastHit wrapHit;

            if (Physics.Raycast(wrapOrigin, wrapDir, out wrapHit, wrapRayLength, walkableLayers, QueryTriggerInteraction.Ignore))
            {
                if (result.found)
                {
                    // Supplement existing data
                    result.normal = Vector3.Slerp(result.normal, wrapHit.normal, 0.5f).normalized;
                    result.point  = Vector3.Lerp(result.point, wrapHit.point, 0.5f);
                }
                else
                {
                    result.normal = wrapHit.normal;
                    result.point  = wrapHit.point;
                }
                result.found = true;
            }
        }

        return result;
    }

    // ═══════════════════════════════════════════════
    //  Debug Gizmos
    // ═══════════════════════════════════════════════

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;

        Vector3 up  = transform.up;
        Vector3 fwd = transform.forward;
        Vector3 baseOrigin = transform.position + up * rayOriginLift;
        Vector3 downDir = -up;

        // 3-point down rays
        Gizmos.color = Color.green;
        Gizmos.DrawRay(baseOrigin, downDir * downRayLength);                                // Center
        Gizmos.color = new Color(0.2f, 1f, 0.5f);
        Gizmos.DrawRay(baseOrigin + fwd * raySpreadDistance, downDir * downRayLength);       // Front
        Gizmos.color = new Color(0.5f, 1f, 0.2f);
        Gizmos.DrawRay(baseOrigin - fwd * raySpreadDistance, downDir * downRayLength);       // Back

        // Antenna ray
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position + up * antennaLift, fwd * antennaLength);

        // Wrap ray
        Gizmos.color = Color.yellow;
        Vector3 wrapOrigin = baseOrigin + fwd * wrapRayForwardOffset;
        Vector3 wrapDir = (-fwd - up).normalized;
        Gizmos.DrawRay(wrapOrigin, wrapDir * wrapRayLength);

        // Current normal indicator
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(transform.position, currentNormal * 0.5f);
    }
}
