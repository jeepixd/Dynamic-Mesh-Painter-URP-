using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// Trigger volume that switches Cinemachine camera priorities between
/// World-Aligned (stable horizon) and Surface-Aligned (rotates with walls/ceilings) camera modes.
/// </summary>
public class CameraModeTrigger : MonoBehaviour
{
    [Header("Cinemachine Cameras")]
    [Tooltip("The Surface-Aligned Cinemachine Camera (boosted inside trigger).")]
    public CinemachineCamera surfaceAlignedCamera;

    [Tooltip("The default World-Aligned Cinemachine Camera (optional reference).")]
    public CinemachineCamera worldAlignedCamera;

    [Header("Priority Settings")]
    [Tooltip("Priority given to Surface-Aligned camera when player enters the trigger volume.")]
    public int surfaceActivePriority = 20;

    [Tooltip("Priority given to Surface-Aligned camera when player exits the trigger volume.")]
    public int surfaceInactivePriority = 5;

    [Tooltip("Default priority for World-Aligned camera.")]
    public int worldDefaultPriority = 10;

    [Header("Player Detection")]
    [Tooltip("Tag used to identify the player.")]
    public string playerTag = "Player";

    private void Reset()
    {
        // Automatically add and configure a BoxCollider as trigger when added in Editor
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            col = gameObject.AddComponent<BoxCollider>();
        }
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Awake()
    {
        // Ensure any attached collider is configured as a trigger
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }

        // Initialize default camera priorities
        if (surfaceAlignedCamera != null)
        {
            surfaceAlignedCamera.Priority.Value = surfaceInactivePriority;
        }

        if (worldAlignedCamera != null)
        {
            worldAlignedCamera.Priority.Value = worldDefaultPriority;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
        {
            if (surfaceAlignedCamera != null)
            {
                surfaceAlignedCamera.Priority.Value = surfaceActivePriority;
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            if (surfaceAlignedCamera != null)
            {
                surfaceAlignedCamera.Priority.Value = surfaceInactivePriority;
            }

            if (worldAlignedCamera != null)
            {
                worldAlignedCamera.Priority.Value = worldDefaultPriority;
            }
        }
    }

    private bool IsPlayer(Collider other)
    {
        if (other.CompareTag(playerTag)) return true;
        if (other.GetComponentInParent<LizardController>() != null) return true;
        return false;
    }
}
