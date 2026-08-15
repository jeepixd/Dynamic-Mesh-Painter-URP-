using UnityEngine;
using FIMSpace.GroundFitter;

/// <summary>
/// Procedural Kinematic Controller for a surface-crawling lizard.
/// Replaces artificial magnetic plane-snapping with physical Front-to-Rear contact differential:
/// - Front and Rear leg contact probes determine the natural procedural pitch of the spine.
/// - Movement translates directly along the surface contour (spine direction).
/// - A soft suspension spring maintains surface height without snapping or teleporting.
/// - Handles 90° inner walls and 270° outer cube ledges smoothly.
/// </summary>
[RequireComponent(typeof(FGroundFitter))]
[RequireComponent(typeof(Rigidbody))]
public class LizardController : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  Movement & Locomotion
    // ─────────────────────────────────────────────
    [Header("Locomotion")]
    [Tooltip("Base crawl speed.")]
    public float moveSpeed = 4.5f;

    [Tooltip("Sprint crawl speed (holding Left Shift).")]
    public float sprintSpeed = 8.0f;

    [Tooltip("Enable sprinting.")]
    public bool enableSprint = true;

    [Tooltip("Acceleration rate.")]
    public float accelerationSpeed = 8f;

    [Tooltip("Deceleration rate.")]
    public float decelerationSpeed = 10f;

    // ─────────────────────────────────────────────
    //  Procedural Steering
    // ─────────────────────────────────────────────
    [Header("Steering")]
    [Tooltip("Smooth steering rate (higher = snappier, lower = smoother).")]
    public float steeringSpeed = 6.0f;

    [Tooltip("Steer relative to Camera view (Standard 3rd-person) or local heading.")]
    public bool useCameraRelative = true;

    [Tooltip("Optional Camera transform (auto-detected if null).")]
    public Transform cameraTransform;

    // ─────────────────────────────────────────────
    //  Procedural Spine & Contact Probes
    // ─────────────────────────────────────────────
    [Header("Procedural Spine Probes")]
    [Tooltip("Layers the lizard treats as walkable surfaces.")]
    public LayerMask walkableLayers = ~0;

    [Tooltip("Distance from center to front/rear probes along local spine.")]
    public float probeSpacing = 0.35f;

    [Tooltip("Height above pivot where rays originate.")]
    public float rayLift = 0.2f;

    [Tooltip("Downward probe search distance.")]
    public float probeLength = 1.2f;

    [Tooltip("Desired body hover height above the surface.")]
    public float surfaceOffset = 0.18f;

    [Tooltip("Suspension spring strength holding body at target height (lower = softer, higher = firmer).")]
    public float suspensionSpeed = 12f;

    [Tooltip("Smoothing speed for rotational alignment.")]
    public float rotationSmoothing = 10f;

    // ─────────────────────────────────────────────
    //  Animation
    // ─────────────────────────────────────────────
    [Header("Animation")]
    [Tooltip("Reference to Animator (auto-detected if null).")]
    public Animator animator;

    [Tooltip("Duration for animation crossfade transitions.")]
    public float transitionDuration = 0.2f;

    [Tooltip("Scale animation playback speed with actual movement speed.")]
    public bool scaleAnimationSpeed = true;

    // ─────────────────────────────────────────────
    //  Debug
    // ─────────────────────────────────────────────
    [Header("Debug")]
    [Tooltip("Show contact probes and spine vector in Scene view.")]
    public bool drawGizmos = true;

    // ─────────────────────────────────────────────
    //  Private Runtime State
    // ─────────────────────────────────────────────
    private FGroundFitter groundFitter;
    private Rigidbody rb;

    private Vector3 currentUp = Vector3.up;
    private Vector3 currentForward = Vector3.forward;
    private float currentSpeed = 0f;
    private float currentYaw = 0f;

    private string currentAnimation = "";
    private bool hasAnimSpeedParam = false;
    private int animSpeedHash;

    private Vector2 inputVector = Vector2.zero;
    private bool isMoving = false;
    private bool isSprinting = false;

    // Debug cache
    private Vector3 dbgFrontPoint, dbgBackPoint, dbgCenterPoint;
    private Vector3 dbgSpineVector;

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

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animSpeedHash = Animator.StringToHash("AnimationSpeed");
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == animSpeedHash && p.type == AnimatorControllerParameterType.Float)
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

        currentUp = transform.up;
        currentForward = transform.forward;
        currentYaw = transform.eulerAngles.y;

        if (groundFitter != null)
        {
            groundFitter.UpAxisRotation = currentYaw;
            groundFitter.enabled = false; // Kinematic controller handles orientation
        }

        // Disable legacy movement/input components if present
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
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        inputVector = new Vector2(h, v);
        isMoving = inputVector.sqrMagnitude > 0.01f;
        isSprinting = enableSprint && Input.GetKey(KeyCode.LeftShift);

        HandleSteeringInput();
        HandleAnimation();
    }

    private void HandleSteeringInput()
    {
        if (!isMoving) return;

        // Calculate input angle (0 = Forward, 90 = Right, 180 = Backward, -90 = Left)
        float inputAngle = Mathf.Atan2(inputVector.x, inputVector.y) * Mathf.Rad2Deg;

        float refYaw = 0f;
        if (useCameraRelative && cameraTransform != null)
        {
            refYaw = cameraTransform.eulerAngles.y;
        }

        float targetYaw = refYaw + inputAngle;
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, Time.deltaTime * steeringSpeed);

        if (groundFitter != null)
        {
            groundFitter.UpAxisRotation = currentYaw;
        }
    }

    private void HandleAnimation()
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

        // Crossfade state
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

        // Drive AnimationSpeed float parameter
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
    //  Physics & Procedural Spine Fitting (FixedUpdate)
    // ═══════════════════════════════════════════════

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // 1. Probe surface under Front, Center, and Back of the lizard
        ProbeResult front = ProbeSurface(rb.position + transform.forward * probeSpacing, transform.forward, true);
        ProbeResult back  = ProbeSurface(rb.position - transform.forward * probeSpacing, -transform.forward, false);
        ProbeResult center = ProbeCenter(rb.position);

        dbgFrontPoint = front.point;
        dbgBackPoint = back.point;
        dbgCenterPoint = center.point;

        // 2. Compute Procedural Spine Direction (Front -> Back differential)
        Vector3 spineVector = (front.point - back.point).normalized;
        if (spineVector.sqrMagnitude < 0.001f) spineVector = transform.forward;
        dbgSpineVector = spineVector;

        // Average surface normal from all active contacts
        Vector3 avgNormal = (front.normal + back.normal + center.normal).normalized;
        if (avgNormal.sqrMagnitude < 0.001f) avgNormal = currentUp;

        // Smooth surface normal
        currentUp = Vector3.Slerp(currentUp, avgNormal, dt * rotationSmoothing);

        // 3. Build Organic Procedural Rotation
        // Heading is steered by currentYaw projected onto the local surface
        Quaternion yawRot = Quaternion.AngleAxis(currentYaw, Vector3.up);
        Vector3 desiredHeading = yawRot * Vector3.forward;
        Vector3 surfaceHeading = Vector3.ProjectOnPlane(desiredHeading, currentUp).normalized;

        // Blend surface heading with the front-to-back spine pitch
        Vector3 finalForward = Vector3.Slerp(surfaceHeading, spineVector, 0.65f).normalized;
        Vector3 right = Vector3.Cross(currentUp, finalForward).normalized;
        Vector3 orthoUp = Vector3.Cross(finalForward, right).normalized;

        Quaternion targetRot = Quaternion.LookRotation(finalForward, orthoUp);
        Quaternion smoothedRot = Quaternion.Slerp(rb.rotation, targetRot, dt * rotationSmoothing);

        // 4. Move along the procedural spine contour (No hard teleporting)
        Vector3 moveStep = Vector3.zero;
        if (currentSpeed > 0.01f)
        {
            Vector3 crawlDir = finalForward;

            // Obstacle check directly in front of head
            Vector3 headOrigin = rb.position + currentUp * (surfaceOffset * 0.5f);
            if (!Physics.Raycast(headOrigin, crawlDir, probeSpacing * 0.8f, walkableLayers, QueryTriggerInteraction.Ignore))
            {
                moveStep = crawlDir * (currentSpeed * dt);
            }
        }

        // 5. Soft Suspension Height Spring (Gently holds body above ground)
        Vector3 currentPos = rb.position + moveStep;
        Vector3 contactCenter = center.found ? center.point : ((front.point + back.point) * 0.5f);
        
        // Measure height error along surface normal
        float currentHeight = Vector3.Dot(currentPos - contactCenter, currentUp);
        float heightError = surfaceOffset - currentHeight;
        
        // Apply smooth spring correction
        Vector3 suspensionCorrection = currentUp * Mathf.Clamp(heightError * suspensionSpeed * dt, -0.1f, 0.1f);
        Vector3 finalPosition = currentPos + suspensionCorrection;

        // 6. Apply Kinematic Physics Updates
        rb.MovePosition(finalPosition);
        rb.MoveRotation(smoothedRot);
    }

    // ═══════════════════════════════════════════════
    //  Surface Probing Logic (Inner walls & Outer ledges)
    // ═══════════════════════════════════════════════

    private struct ProbeResult
    {
        public bool found;
        public Vector3 point;
        public Vector3 normal;
    }

    /// <summary>
    /// Probes surface beneath a specific body point (Front or Back).
    /// If ground drops away (outer corner) or wall rises (inner corner), adapts naturally.
    /// </summary>
    private ProbeResult ProbeSurface(Vector3 originPos, Vector3 probeDir, bool isFront)
    {
        ProbeResult result;
        Vector3 rayOrigin = originPos + currentUp * rayLift;
        RaycastHit hit;

        // 1. Direct downward cast under this probe
        if (Physics.Raycast(rayOrigin, -currentUp, out hit, probeLength, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
            return result;
        }

        // 2. Inner corner (Wall in front): probe forward if this is the front probe
        if (isFront && Physics.Raycast(rayOrigin, transform.forward, out hit, probeSpacing * 1.5f, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
            return result;
        }

        // 3. Outer corner (Ledge drop): probe angled down-backwards/inwards toward corner
        Vector3 wrapDir = (-currentUp - transform.forward * 0.5f).normalized;
        if (Physics.Raycast(rayOrigin + transform.forward * 0.2f, wrapDir, out hit, probeLength * 1.5f, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
            return result;
        }

        // Fallback: estimate point on current plane
        result.found = false;
        result.point = originPos - currentUp * surfaceOffset;
        result.normal = currentUp;
        return result;
    }

    private ProbeResult ProbeCenter(Vector3 centerPos)
    {
        ProbeResult result;
        Vector3 rayOrigin = centerPos + currentUp * rayLift;
        RaycastHit hit;

        if (Physics.Raycast(rayOrigin, -currentUp, out hit, probeLength * 1.2f, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
        }
        else
        {
            result.found = false;
            result.point = centerPos - currentUp * surfaceOffset;
            result.normal = currentUp;
        }

        return result;
    }

    // ═══════════════════════════════════════════════
    //  Debug Gizmos
    // ═══════════════════════════════════════════════

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;

        Vector3 up = transform.up;
        Vector3 fwd = transform.forward;

        // Draw probe rays
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position + fwd * probeSpacing + up * rayLift, -up * probeLength);
        Gizmos.DrawRay(transform.position - fwd * probeSpacing + up * rayLift, -up * probeLength);
        Gizmos.DrawRay(transform.position + up * rayLift, -up * probeLength);

        // Draw contact points
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(dbgFrontPoint, 0.04f);
        Gizmos.DrawSphere(dbgBackPoint, 0.04f);
        Gizmos.DrawSphere(dbgCenterPoint, 0.04f);

        // Draw procedural spine line
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(dbgBackPoint, dbgFrontPoint);

        // Draw current surface normal
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(transform.position, currentUp * 0.5f);
    }
}
