using UnityEngine;
using Jeevsan.DynamicMeshPainter;
using static GameStateManager;

/// <summary>
/// Modular painting listener that responds to GameStateManager state changes.
/// 
/// Architecture:
/// - Subscribes to GameStateManager.OnGameStateChanged in OnEnable / OnDisable.
/// - Unlocks and shows the mouse cursor in Painting mode, keeping mouse hover active until switched back.
/// - Delegates to StandalonePaintController for actual painting and hover indicator logic.
/// 
/// When Painting state activates:  Enables StandalonePaintController, unlocks mouse cursor (hover permanently on).
/// When Movement state activates:  Disables StandalonePaintController, locks mouse cursor for gameplay.
/// </summary>
[RequireComponent(typeof(StandalonePaintController))]
public class DynamicMeshPainter : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  References
    // ─────────────────────────────────────────────

    private StandalonePaintController paintController;

    // ─────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────

    private void Awake()
    {
        paintController = GetComponent<StandalonePaintController>();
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
    /// Reacts to game state changes by enabling or disabling the paint system.
    /// </summary>
    private void HandleGameStateChanged(GameState newState)
    {
        switch (newState)
        {
            case GameState.Painting:
                EnablePainting();
                break;

            case GameState.Movement:
                DisablePainting();
                break;
        }
    }

    // ─────────────────────────────────────────────
    //  Painting Control
    // ─────────────────────────────────────────────

    private void EnablePainting()
    {
        // Unlock and display the cursor so mouse hover is active and never hidden while painting
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (paintController != null)
        {
            paintController.enabled = true;
            Debug.Log("[DynamicMeshPainter] Painting ENABLED (Mouse hover & raycast active).");
        }
    }

    private void DisablePainting()
    {
        // Lock cursor when returning to movement mode
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (paintController != null)
        {
            paintController.enabled = false;
            Debug.Log("[DynamicMeshPainter] Painting DISABLED.");
        }
    }
}
