using Mapbox.BaseModule.Data.Vector2d;
using Mapbox.BaseModule.Map;
using Mapbox.Example.Scripts.Map;
using UnityEngine;

public class WaypointManager : MonoBehaviour
{
    [SerializeField] private MapboxMapBehaviour MapBehaviour;
    [SerializeField] private Transform Marker;
    [SerializeField] private ProximityGate proximityGate;

    private void Awake()
    {
        if (proximityGate == null)
        {
            proximityGate = GetComponent<ProximityGate>();
        }

        if (MapBehaviour != null)
        {
            MapBehaviour.Initialized += OnMapReady;
        }
    }

    private void Start()
    {
        if (MapBehaviour == null)
        {
            Debug.LogError("WaypointManager requires a MapboxMapBehaviour.", this);
        }
    }

    private void OnMapReady(MapboxMap map)
    {
        MapBehaviour.Initialized -= OnMapReady;

        if (Marker == null)
        {
            Debug.LogError("WaypointManager requires a marker prefab.", this);
            return;
        }

        var waypoints = Resources.LoadAll<Waypoint>("Waypoints");
        if (waypoints.Length == 0)
        {
            Debug.LogError("No waypoint assets found in Assets/Resources/Waypoints.", this);
            return;
        }

        var mapRoot = MapBehaviour.UnityContext.MapRoot;
        foreach (var waypoint in waypoints)
        {
            if (waypoint == null)
            {
                Debug.LogError("A waypoint asset could not be loaded.", this);
                continue;
            }

            var coord = new LatitudeLongitude(waypoint.latitude, waypoint.longitude);
            var localPosition = map.MapInformation.ConvertLatLngToPosition(coord);

            var marker = Instantiate(Marker, mapRoot, false);
            marker.localPosition = localPosition;

            var waypointMarker = marker.GetComponent<WaypointMarker>();
            if (waypointMarker != null)
            {
                waypointMarker.Initialize(waypoint, proximityGate);
            }
        }
    }

    private void OnDestroy()
    {
        if (MapBehaviour != null)
        {
            MapBehaviour.Initialized -= OnMapReady;
        }
    }
}
