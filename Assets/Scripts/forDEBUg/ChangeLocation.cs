using UnityEngine;
using Mapbox.BaseModule.Map;
using Mapbox.BaseModule.Utilities;

public class ChangeLocation : MonoBehaviour
{
    [SerializeField] private MapBehaviourCore Core;
    [SerializeField] private string initialLocation = "1.3521, 103.8198";

    private MapboxMap _map;
    private string _pendingLocation;

    private void Awake()
    {
        if (Core == null)
        {
            Debug.LogError("ChangeLocation requires a MapBehaviourCore.", this);
            return;
        }

        _pendingLocation = initialLocation;
        Core.Initialized += OnMapInitialized;
    }

    private void OnMapInitialized(MapboxMap map)
    {
        _map = map;
        Core.Initialized -= OnMapInitialized;

        if (!string.IsNullOrWhiteSpace(_pendingLocation))
        {
            ChangeLocationTo(_pendingLocation);
        }
    }

    public void ChangeLocationTo(string location) // e.g., "1.3521, 103.8198"
    {
        if (_map == null)
        {
            _pendingLocation = location;
            return;
        }

        _map.ChangeView(Conversions.StringToLatLon(location));
        _pendingLocation = null;
    }

    private void OnDestroy()
    {
        if (Core != null)
        {
            Core.Initialized -= OnMapInitialized;
        }
    }
}
