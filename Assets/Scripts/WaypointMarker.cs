using UnityEngine;

/// <summary>
/// Controls a waypoint marker on the map: toggles between closeEnoughWaypoint
/// and notCloseEnoughWaypoint visuals based on player proximity, and billboards to the camera.
/// </summary>
public class WaypointMarker : MonoBehaviour
{
    [SerializeField] private GameObject closeEnoughWaypoint;
    [SerializeField] private GameObject notCloseEnoughWaypoint;
    [SerializeField] private Camera targetCamera;

    private Waypoint waypoint;
    private ProximityGate proximityGate;
    private bool? lastState;

    public void Initialize(Waypoint targetWaypoint, ProximityGate gate)
    {
        waypoint = targetWaypoint;
        proximityGate = gate;
        lastState = null;
        UpdateVisual();
    }

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        SetCloseEnough(false);
    }

    private void Update()
    {
        UpdateVisual();
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera != null)
        {
            transform.rotation = targetCamera.transform.rotation;
        }
    }

    private void UpdateVisual()
    {
        bool isCloseEnough = proximityGate != null && proximityGate.IsWithinRange(waypoint);
        if (lastState.HasValue && lastState.Value == isCloseEnough)
        {
            return;
        }

        lastState = isCloseEnough;
        SetCloseEnough(isCloseEnough);
    }

    public void SetCloseEnough(bool isCloseEnough)
    {
        if (closeEnoughWaypoint != null)
        {
            closeEnoughWaypoint.SetActive(isCloseEnough);
        }

        if (notCloseEnoughWaypoint != null)
        {
            notCloseEnoughWaypoint.SetActive(!isCloseEnough);
        }
    }
}
