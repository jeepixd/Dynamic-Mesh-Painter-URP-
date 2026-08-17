using UnityEngine;
using static GameStateManager;

/// <summary>
/// Modular movement listener that responds to GameStateManager state changes.
/// 
/// Architecture:
/// - Subscribes to GameStateManager.OnGameStateChanged in OnEnable / OnDisable.
/// - Controls LizardController execution and temporarily disables the root CapsuleCollider during Painting mode
///   so mouse raycasts can cleanly reach the child MeshCollider for texture painting.
/// 
/// When Movement state activates:  Enables LizardController and CapsuleCollider.
/// When Painting state activates:  Disables LizardController and CapsuleCollider (character stays fixed and paintable).
/// </summary>
[RequireComponent(typeof(LizardController))]
public class LizardMovementController : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  References
    // ─────────────────────────────────────────────

    private LizardController lizardController;
    private CapsuleCollider capsuleCollider;
    private Rigidbody rb;

    // ─────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────

    private void Awake()
    {
        lizardController = GetComponent<LizardController>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        GameStateManager.OnGameStateChanged += HandleGameStateChanged;
    }

    private void OnDisable()
    {
        GameStateManager.OnGameStateChanged -= HandleGameStateChanged;
    }

    // ─────────────────────────────────────────────
    //  State Change Handler
    // ─────────────────────────────────────────────

    /// <summary>
    /// Reacts to game state changes by enabling or disabling movement and collision.
    /// </summary>
    private void HandleGameStateChanged(GameState newState)
    {
        switch (newState)
        {
            case GameState.Movement:
                EnableMovement();
                break;

            case GameState.Painting:
                DisableMovement();
                break;
        }
    }

    // ─────────────────────────────────────────────
    //  Movement & Collision Control
    // ─────────────────────────────────────────────

    private void EnableMovement()
    {
        // Restore CapsuleCollider for physical locomotion
        if (capsuleCollider != null)
        {
            capsuleCollider.enabled = true;
        }

        if (lizardController != null)
        {
            lizardController.enabled = true;
            Debug.Log("[LizardMovementController] Movement and CapsuleCollider ENABLED.");
        }
    }

    private void DisableMovement()
    {
        if (lizardController != null)
        {
            lizardController.enabled = false;
            Debug.Log("[LizardMovementController] Movement DISABLED.");
        }

        // Disable CapsuleCollider during painting so it does not block paint raycasts to the MeshCollider
        if (capsuleCollider != null)
        {
            capsuleCollider.enabled = false;
        }

        // Clear any residual velocities
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
}
