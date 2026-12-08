using UnityEngine;

[CreateAssetMenu(menuName = "Waypoint")]
public class Waypoint : ScriptableObject
{
    public string id;            // e.g. "library-door"; also the marker image name in Phase 2
    public string displayName;
    public double latitude, longitude;   // double, not float: floats lose metres
    public float radiusMeters = 25f;
    public string markerImageName;
}