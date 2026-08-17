using UnityEngine;
using FIMSpace.GroundFitter;

/// <summary>
/// Advanced 3D Procedural Surface Controller for a Wall/Ceiling-Crawling Lizard.
/// 
/// Features:
/// - True 3D Camera-Relative Surface Steering: Dynamically projects Camera.main vectors onto the
///   current surface normal, ensuring 'W' always moves towards the top of the screen in both
///   World-Aligned and Surface-Aligned camera modes.
/// - Forward Sweep Collision Resolution: Prevents Kinematic Rigidbody from clipping or passing through walls.
/// - Dynamic Inner-Corner Transition: Smoothly pitches body upward upon wall contact to begin vertical climbs.
/// - Procedural Front-to-Rear Contact Differential: Computes spine pitch directly from physical leg contacts.
/// - Seamless Outer (270°) Corner Traversal (ledge wrapping).
/// - Soft Suspension Spring: Keeps the character grounded without artificial magnetic snapping.
/// - Full Animator Integration.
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
    //  Steering & Surface Navigation
    // ─────────────────────────────────────────────
    [Header("Steering")]
    [Tooltip("How quickly the character turns to face the movement direction on the surface.")]
    public float steeringSpeed = 8.0f;

    [Tooltip("Steer relative to Camera view projected onto the current surface plane.")]
    public bool useCameraRelative = true;

    [Tooltip("Reference Camera (auto-detected if null).")]
    public Transform cameraTransform;

    // ─────────────────────────────────────────────
    //  Collision & Wall Transition
    // ─────────────────────────────────────────────
    [Header("Collision & Wall Alignment")]
    [Tooltip("Radius of the forward collision sweep sphere.")]
    public float collisionRadius = 0.15f;

    [Tooltip("Buffer distance to keep between the character and obstacles/walls.")]
    public float skinWidth = 0.03f;

    [Tooltip("Forward lookahead distance for anticipating upcoming walls.")]
    public float wallDetectionDistance = 0.45f;

    // ─────────────────────────────────────────────
    //  Procedural Spine & Contact Probes
    // ─────────────────────────────────────────────
    [Header("Procedural Spine Probes")]
    [Tooltip("Layers the lizard treats as walkable surfaces.")]
    public LayerMask walkableLayers = ~0;

    [Tooltip("Distance from center to front/rear probes along local spine.")]
    public float probeSpacing = 0.35f;

    [Tooltip("Height above pivot where probe rays originate.")]
    public float rayLift = 0.25f;

    [Tooltip("Downward probe search distance.")]
    public float probeLength = 1.4f;

    [Tooltip("Desired body hover height above the surface.")]
    public float surfaceOffset = 0.18f;

    [Tooltip("Suspension spring strength holding body at target height (lower = softer, higher = firmer).")]
    public float suspensionSpeed = 12f;

    [Tooltip("Smoothing speed for surface normal & rotation alignment.")]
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
    [Tooltip("Show contact probes, sweep spheres, and spine vector in Scene view.")]
    public bool drawGizmos = true;

    // ─────────────────────────────────────────────
    //  Private Runtime State
    // ─────────────────────────────────────────────
    private FGroundFitter groundFitter;
    private Rigidbody rb;

    private Vector3 currentUp = Vector3.up;
    private Vector3 currentForward = Vector3.forward;
    private float currentSpeed = 0f;

    private string currentAnimation = "";
    private bool hasAnimSpeedParam = false;
    private int animSpeedHash;

    private Vector2 inputVector = Vector2.zero;
    private bool isMoving = false;
    private bool isSprinting = false;

    // Debug cache
    private Vector3 dbgFrontPoint, dbgBackPoint, dbgCenterPoint;
    private Vector3 dbgSpineVector;
    private Vector3 dbgTargetDir;
    private Vector3 dbgSweepOrigin;
    private bool dbgWallHitDetected;
    private Vector3 dbgWallHitPoint;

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

        if (groundFitter != null)
        {
            groundFitter.UpAxisRotation = transform.eulerAngles.y;
            groundFitter.enabled = false; // Kinematic controller handles surface orientation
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

        HandleAnimation();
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
    //  Physics & 3D Surface Navigation (FixedUpdate)
    // ═══════════════════════════════════════════════

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // 1. Forward Sweep Check: Look ahead from body center for upcoming 90° walls or obstacles
        Vector3 sweepOrigin = rb.position + currentUp * surfaceOffset;
        dbgSweepOrigin = sweepOrigin;
        dbgWallHitDetected = false;

        RaycastHit forwardWallHit;
        bool hasWallAhead = false;

        if (Physics.SphereCast(sweepOrigin, collisionRadius, currentForward, out forwardWallHit, wallDetectionDistance, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            // Check if the obstacle ahead is a steep wall or incline relative to current orientation
            float hitAngle = Vector3.Angle(currentUp, forwardWallHit.normal);
            if (hitAngle > 30f)
            {
                hasWallAhead = true;
                dbgWallHitDetected = true;
                dbgWallHitPoint = forwardWallHit.point;
            }
        }

        // 2. Probe surface under Front, Center, and Back of the lizard
        ProbeResult front  = ProbeSurface(rb.position + currentForward * probeSpacing, currentForward, true);
        ProbeResult back   = ProbeSurface(rb.position - currentForward * probeSpacing, -currentForward, false);
        ProbeResult center = ProbeCenter(rb.position);

        // If a forward wall was detected by the sweep, immediately trigger wall alignment on the front probe
        if (hasWallAhead)
        {
            front.found = true;
            front.point = forwardWallHit.point;
            front.normal = forwardWallHit.normal;
        }

        dbgFrontPoint = front.point;
        dbgBackPoint = back.point;
        dbgCenterPoint = center.point;

        // 3. Average Surface Normal across all contact probes
        Vector3 avgNormal = (front.normal + back.normal + center.normal).normalized;
        if (avgNormal.sqrMagnitude < 0.001f) avgNormal = currentUp;
        currentUp = Vector3.Slerp(currentUp, avgNormal, dt * rotationSmoothing);

        // 4. Compute Procedural Spine Direction (Front -> Back differential)
        Vector3 spineDir = (front.point - back.point).normalized;
        if (spineDir.sqrMagnitude < 0.001f) spineDir = currentForward;
        dbgSpineVector = spineDir;

        // 5. Calculate Desired 3D Movement Direction on the Surface Plane (Camera-Relative)
        Vector3 targetDir = currentForward;

        if (isMoving)
        {
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);

            if (useCameraRelative && cam != null)
            {
                // Dynamic camera projection: works seamlessly with both World-Aligned and Surface-Aligned cameras
                Vector3 camForward = cam.forward;
                Vector3 camRight   = cam.right;
                Vector3 camUp      = cam.up;

                // Project camera vectors flat onto the current surface normal
                Vector3 surfaceFwd   = Vector3.ProjectOnPlane(camForward, currentUp).normalized;
                Vector3 surfaceRight = Vector3.ProjectOnPlane(camRight, currentUp).normalized;

                // If looking directly perpendicular to the surface (camForward parallel to currentUp), use camUp for screen-up reference
                if (surfaceFwd.sqrMagnitude < 0.01f)
                {
                    surfaceFwd = Vector3.ProjectOnPlane(camUp, currentUp).normalized;
                }

                // If surfaceRight degraded due to alignment, derive from surfaceFwd and currentUp
                if (surfaceRight.sqrMagnitude < 0.01f)
                {
                    surfaceRight = Vector3.Cross(currentUp, surfaceFwd).normalized;
                }

                // 'W' moves toward the top of the screen (surfaceFwd), 'D' moves to the right of the screen (surfaceRight)
                targetDir = (surfaceRight * inputVector.x + surfaceFwd * inputVector.y).normalized;
            }
            else
            {
                // Local Tank steering fallback
                Vector3 localRight = Vector3.Cross(currentUp, currentForward).normalized;
                targetDir = (currentForward * inputVector.y + localRight * inputVector.x).normalized;
            }
        }

        dbgTargetDir = targetDir;

        // 6. Smoothly steer currentForward toward targetDir on the surface
        if (targetDir.sqrMagnitude > 0.001f)
        {
            currentForward = Vector3.Slerp(currentForward, targetDir, dt * steeringSpeed);
        }

        // Keep currentForward strictly orthogonal to currentUp
        currentForward = Vector3.ProjectOnPlane(currentForward, currentUp).normalized;
        if (currentForward.sqrMagnitude < 0.001f) currentForward = transform.forward;

        // Blend spine slope pitch into orientation during climbing
        Vector3 finalForward = Vector3.Slerp(currentForward, spineDir, 0.5f).normalized;
        finalForward = Vector3.ProjectOnPlane(finalForward, currentUp).normalized;
        if (finalForward.sqrMagnitude < 0.001f) finalForward = currentForward;

        // Construct complete 3D surface rotation
        Vector3 finalRight = Vector3.Cross(currentUp, finalForward).normalized;
        Vector3 finalUp = Vector3.Cross(finalForward, finalRight).normalized;
        Quaternion targetRot = Quaternion.LookRotation(finalForward, finalUp);
        Quaternion smoothedRot = Quaternion.Slerp(rb.rotation, targetRot, dt * rotationSmoothing);

        // 7. Custom Collision Resolution: Forward Sweep & Movement Clamping
        Vector3 moveStep = Vector3.zero;
        if (currentSpeed > 0.01f)
        {
            float desiredMoveDist = currentSpeed * dt;

            // Perform forward sweep test in the exact direction of travel
            RaycastHit moveHit;
            if (Physics.SphereCast(sweepOrigin, collisionRadius, finalForward, out moveHit, desiredMoveDist + skinWidth, walkableLayers, QueryTriggerInteraction.Ignore))
            {
                // Clamp movement distance so the character stops flush against the wall without penetrating
                float allowedMoveDist = Mathf.Max(0f, moveHit.distance - skinWidth);
                desiredMoveDist = Mathf.Min(desiredMoveDist, allowedMoveDist);
            }

            moveStep = finalForward * desiredMoveDist;
        }

        // 8. Soft Suspension Height Spring (Gently hugs surface without snapping)
        Vector3 currentPos = rb.position + moveStep;
        Vector3 contactCenter = center.found ? center.point : ((front.point + back.point) * 0.5f);
        
        float currentHeight = Vector3.Dot(currentPos - contactCenter, currentUp);
        float heightError = surfaceOffset - currentHeight;
        
        Vector3 suspensionCorrection = currentUp * Mathf.Clamp(heightError * suspensionSpeed * dt, -0.1f, 0.1f);
        Vector3 finalPosition = currentPos + suspensionCorrection;

        // 9. Apply Kinematic Physics Updates
        rb.MovePosition(finalPosition);
        rb.MoveRotation(smoothedRot);

        // Keep GroundFitter UpAxisRotation synchronized for any helper scripts
        if (groundFitter != null)
        {
            groundFitter.UpAxisRotation = smoothedRot.eulerAngles.y;
        }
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
    /// Detects vertical walls in front of front legs (Inner corner) and ledges (Outer corner).
    /// </summary>
    private ProbeResult ProbeSurface(Vector3 originPos, Vector3 probeHeading, bool isFront)
    {
        ProbeResult result;
        Vector3 rayOrigin = originPos + currentUp * rayLift;
        RaycastHit hit;

        // 1. Inner Corner (Wall directly ahead of front legs):
        if (isFront && Physics.Raycast(rayOrigin, probeHeading, out hit, probeSpacing * 1.6f, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
            return result;
        }

        // 2. Direct downward cast under this probe:
        if (Physics.Raycast(rayOrigin, -currentUp, out hit, probeLength, walkableLayers, QueryTriggerInteraction.Ignore))
        {
            result.found = true;
            result.point = hit.point;
            result.normal = hit.normal;
            return result;
        }

        // 3. Outer Corner (Ledge drop / Cube top to side):
        Vector3 wrapOrigin = originPos + currentUp * rayLift + probeHeading * 0.2f;
        Vector3 wrapDir = (-currentUp - probeHeading * 0.7f).normalized;
        if (Physics.Raycast(wrapOrigin, wrapDir, out hit, probeLength * 2.0f, walkableLayers, QueryTriggerInteraction.Ignore))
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

        // Draw surface normal & target direction
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(transform.position, currentUp * 0.6f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, dbgTargetDir * 0.6f);

        // Draw forward sweep check
        Gizmos.color = dbgWallHitDetected ? Color.red : Color.blue;
        Gizmos.DrawWireSphere(dbgSweepOrigin + currentForward * wallDetectionDistance, collisionRadius);
        if (dbgWallHitDetected)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(dbgWallHitPoint, 0.06f);
        }
    }
}
