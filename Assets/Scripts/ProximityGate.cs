using System;
using System.Collections;
using Mapbox.BaseModule.Map;
using Mapbox.BaseModule.Utilities;
using Mapbox.Example.Scripts.Map;
using UnityEngine;
using UnityEngine.UI;

public class ProximityGate : MonoBehaviour
{
    [SerializeField] private MapboxMapBehaviour mapBehaviour;
    [SerializeField] private Transform player;
    [SerializeField] private Button scanButton;
    [SerializeField] private float exitBufferMeters = 5f;

    private Waypoint[] waypoints;
    private MapboxMap map;
    private double playerLat;
    private double playerLon;
    private bool hasPlayerPosition;
    private Waypoint active;

    public Waypoint ActiveWaypoint => active;

    public void SetPlayerPosition(double lat, double lon)
    {
        playerLat = lat;
        playerLon = lon;
        hasPlayerPosition = true;
    }

    private void Start()
    {
        if (scanButton == null)
        {
            Debug.LogError("ProximityGate requires a scan button.", this);
            enabled = false;
            return;
        }

        scanButton.gameObject.SetActive(false);
        waypoints = Resources.LoadAll<Waypoint>("Waypoints");
        if (waypoints.Length == 0)
        {
            Debug.LogError("No waypoint assets found in Assets/Resources/Waypoints.", this);
        }

        if (mapBehaviour != null)
        {
            mapBehaviour.Initialized += OnMapInitialized;
        }
        else if (player != null)
        {
            Debug.LogError("Assign a MapboxMapBehaviour to read the player's Transform.", this);
        }

        StartCoroutine(Tick());
    }

    private void OnMapInitialized(MapboxMap initializedMap)
    {
        map = initializedMap;
        mapBehaviour.Initialized -= OnMapInitialized;
    }

    private IEnumerator Tick()
    {
        var wait = new WaitForSeconds(1f);
        while (true)
        {
            if (player != null && map != null)
            {
                var mapRoot = mapBehaviour.UnityContext.MapRoot;
                var playerPosition = mapRoot.InverseTransformPoint(player.position);
                var coordinate = map.MapInformation.ConvertPositionToLatLng(playerPosition);
                SetPlayerPosition(coordinate.Latitude, coordinate.Longitude);
            }

            if (hasPlayerPosition)
            {
                Evaluate();
            }

            yield return wait;
        }
    }

    private void Evaluate()
    {
        if (active != null)
        {
            if (Distance(active) > active.radiusMeters + exitBufferMeters)
            {
                active = null;
            }
        }
        else
        {
            double best = double.MaxValue;
            foreach (var waypoint in waypoints)
            {
                if (waypoint == null)
                {
                    continue;
                }

                double distance = Distance(waypoint);
                if (distance <= waypoint.radiusMeters && distance < best)
                {
                    best = distance;
                    active = waypoint;
                }
            }
        }

        scanButton.gameObject.SetActive(active != null);
    }

    private double Distance(Waypoint waypoint) =>
        Haversine(playerLat, playerLon, waypoint.latitude, waypoint.longitude);

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000;
        double dLat = Rad(lat2 - lat1), dLon = Rad(lon2 - lon1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Asin(Math.Sqrt(a));
    }

    private static double Rad(double degrees) => degrees * Math.PI / 180.0;

    private void OnDestroy()
    {
        if (mapBehaviour != null)
        {
            mapBehaviour.Initialized -= OnMapInitialized;
        }
    }
}