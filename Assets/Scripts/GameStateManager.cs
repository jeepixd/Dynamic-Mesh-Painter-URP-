using System;
using UnityEngine;

/// <summary>
/// Centralized game state manager that toggles between Movement and Painting modes.
/// 
/// Architecture:
/// - Owns the canonical GameState enum and a static Action event.
/// - Listens for the 'F' key and broadcasts state changes.
/// - All gameplay systems subscribe to OnGameStateChanged rather than polling input directly.
/// 
/// Usage:
///   Attach to a persistent GameObject in your scene (e.g., "GameManager").
///   Other scripts subscribe via GameStateManager.OnGameStateChanged in OnEnable/OnDisable.
/// </summary>
public class GameStateManager : MonoBehaviour
{
    // ─────────────────────────────────────────────
    //  Game State Enum
    // ─────────────────────────────────────────────

    /// <summary>
    /// The two distinct gameplay modes the player can toggle between.
    /// </summary>
    public enum GameState
    {
        Movement,
        Painting
    }

    // ─────────────────────────────────────────────
    //  Event
    // ─────────────────────────────────────────────

    /// <summary>
    /// Fired whenever the game state changes. Subscribers receive the new state.
    /// Subscribe in OnEnable, unsubscribe in OnDisable for clean lifecycle management.
    /// </summary>
    public static event Action<GameState> OnGameStateChanged;

    // ─────────────────────────────────────────────
    //  Singleton Access
    // ─────────────────────────────────────────────

    /// <summary>
    /// Singleton instance for read access to CurrentState. Not required for event subscription.
    /// </summary>
    public static GameStateManager Instance { get; private set; }

    // ─────────────────────────────────────────────
    //  Inspector
    // ─────────────────────────────────────────────

    [Header("Configuration")]
    [Tooltip("The key used to toggle between Movement and Painting modes.")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F;

    [Tooltip("The state the game starts in.")]
    [SerializeField] private GameState initialState = GameState.Movement;

    // ─────────────────────────────────────────────
    //  Public Read-Only State
    // ─────────────────────────────────────────────

    /// <summary>
    /// The current active game state.
    /// </summary>
    public GameState CurrentState { get; private set; }

    // ─────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────

    private void Awake()
    {
        // Lightweight singleton — warn if duplicated, don't destroy.
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[GameStateManager] Duplicate instance on '{gameObject.name}' — destroying.");
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        // Set initial state and notify all listeners that have already subscribed.
        CurrentState = initialState;
        OnGameStateChanged?.Invoke(CurrentState);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ─────────────────────────────────────────────
    //  Input Handling
    // ─────────────────────────────────────────────

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            ToggleState();
        }
    }

    // ─────────────────────────────────────────────
    //  State Toggle
    // ─────────────────────────────────────────────

    /// <summary>
    /// Toggles to the opposite state and fires the event.
    /// Can also be called from UI buttons or other systems.
    /// </summary>
    public void ToggleState()
    {
        CurrentState = CurrentState == GameState.Movement
            ? GameState.Painting
            : GameState.Movement;

        Debug.Log($"[GameStateManager] State changed -> {CurrentState}");
        OnGameStateChanged?.Invoke(CurrentState);
    }

    /// <summary>
    /// Forces a specific state and fires the event (idempotent — no event if already in that state).
    /// </summary>
    public void SetState(GameState newState)
    {
        if (CurrentState == newState) return;

        CurrentState = newState;
        Debug.Log($"[GameStateManager] State set -> {CurrentState}");
        OnGameStateChanged?.Invoke(CurrentState);
    }
}
