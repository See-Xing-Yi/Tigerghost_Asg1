using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Google.MiniJSON;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// AR image tracker (v2) that matches scanned reference images against Location IDs
/// in Firebase Realtime Database (or a local JSON template fallback), instantiates
/// post-it note prefabs in order, populates author name and body text, and arranges
/// them in a grid around the AR marker's (0, 0, 0) local origin.
/// </summary>
public class ImageTrackerV2 : MonoBehaviour
{
    [Header("AR & Prefab References")]
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [SerializeField]
    private GameObject postitPrefab;

    [SerializeField]
    private Material currentUserPostItMaterial;

    [Header("Database / JSON Fallback")]
    [Tooltip("If true, reads from localJsonTemplate when Firebase is unavailable or in Editor.")]
    [SerializeField]
    private bool useLocalJsonFallback = true;

    [Tooltip("Optional fallback JSON (e.g. Assets/Resources/JSONStructuring/v1template.json).")]
    [SerializeField]
    private TextAsset localJsonTemplate;

    [Header("Grid Layout Around Marker (0, 0, 0)")]
    [Tooltip("Spacing in meters along local X and Z between adjacent post-it notes.")]
    [SerializeField]
    private Vector2 gridSpacing = new Vector2(0.48f, 0.48f);

    [Tooltip("Fixed column count. Set to 0 for an automatic square-ish grid.")]
    [SerializeField]
    private int maxColumns = 0;

    [Tooltip("Center the grid around the marker's local (0, 0, 0).")]
    [SerializeField]
    private bool centerGridOnMarker = true;

    [Tooltip("Optional local Y height offset above the marker plane.")]
    [SerializeField]
    private float heightOffset = 0.01f;

    [Header("Events")]
    public UnityEvent<string, NoteEntry> onNoteClicked;

    public struct NoteEntry
    {
        public string NoteId;
        public string Uid;
        public string AuthorName;
        public string Text;
        public string PictureUrl;
    }

    // One root container per locationId (referenceImage.name) holding its spawned notes.
    private readonly Dictionary<string, GameObject> locationContainers = new Dictionary<string, GameObject>();
    private readonly HashSet<string> loadingLocations = new HashSet<string>();

    /// <summary>
    /// The Location ID (reference image name) of the most recently tracked marker.
    /// </summary>
    public string MostRecentLocationId { get; private set; }

    private DatabaseReference dbRoot;
    private bool firebaseReady;
    private bool firebaseInitAttempted;

    private async void Start()
    {
        if (trackedImageManager == null)
        {
            trackedImageManager = GetComponent<ARTrackedImageManager>();
        }

        if (trackedImageManager == null)
        {
            Debug.LogError("[ImageTrackerV2] ARTrackedImageManager is not assigned.", this);
            enabled = false;
            return;
        }

        if (postitPrefab == null)
        {
            Debug.LogError("[ImageTrackerV2] postitPrefab is not assigned.", this);
            enabled = false;
            return;
        }

        trackedImageManager.trackablesChanged.AddListener(OnImagesChanged);
        await InitializeFirebaseAsync();
    }

    private void OnDestroy()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImagesChanged);
        }
    }

    private async Task InitializeFirebaseAsync()
    {
        if (firebaseInitAttempted) return;
        firebaseInitAttempted = true;

        try
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (status == DependencyStatus.Available)
            {
                dbRoot = FirebaseDatabase.DefaultInstance.RootReference;
                firebaseReady = true;
                Debug.Log("[ImageTrackerV2] Firebase Realtime Database ready.");
            }
            else
            {
                Debug.LogWarning($"[ImageTrackerV2] Firebase dependencies unavailable: {status}. Using JSON fallback if enabled.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ImageTrackerV2] Firebase initialization failed: {ex.Message}. Using JSON fallback if enabled.");
        }
    }

    private void OnImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage trackedImage in eventArgs.added)
        {
            HandleTrackedImage(trackedImage);
        }

        foreach (ARTrackedImage trackedImage in eventArgs.updated)
        {
            HandleTrackedImage(trackedImage);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> removed in eventArgs.removed)
        {
            HideLocationNotes(removed.Value);
        }
    }

    private void HandleTrackedImage(ARTrackedImage trackedImage)
    {
        if (trackedImage == null) return;

        string locationId = trackedImage.referenceImage.name;
        if (string.IsNullOrEmpty(locationId)) return;

        if (trackedImage.trackingState == TrackingState.Tracking)
        {
            MostRecentLocationId = locationId;
            ShowOrSpawnLocationNotes(trackedImage, locationId);
        }
        else
        {
            HideLocationNotes(trackedImage);
        }
    }

    private void HideLocationNotes(ARTrackedImage trackedImage)
    {
        if (trackedImage == null) return;

        string locationId = trackedImage.referenceImage.name;
        if (string.IsNullOrEmpty(locationId)) return;

        if (locationContainers.TryGetValue(locationId, out GameObject container) && container != null)
        {
            container.transform.SetParent(null);
            container.SetActive(false);
        }
    }

    private async void ShowOrSpawnLocationNotes(ARTrackedImage trackedImage, string locationId)
    {
        // Already spawned: re-attach to the marker if needed and activate.
        if (locationContainers.TryGetValue(locationId, out GameObject existingContainer) && existingContainer != null)
        {
            AttachContainerToMarker(existingContainer, trackedImage.transform);
            existingContainer.SetActive(true);
            return;
        }

        // Prevent duplicate concurrent fetches while tracking updates arrive every frame.
        if (loadingLocations.Contains(locationId)) return;
        loadingLocations.Add(locationId);

        try
        {
            List<NoteEntry> notes = await FetchNotesForLocationAsync(locationId);
            if (this == null || trackedImage == null) return;

            GameObject container = new GameObject($"Notes_{locationId}");
            AttachContainerToMarker(container, trackedImage.transform);

            SpawnNotesInGrid(container.transform, notes);

            bool stillTracking = trackedImage.trackingState == TrackingState.Tracking;
            container.SetActive(stillTracking);
            if (!stillTracking)
            {
                container.transform.SetParent(null);
            }

            locationContainers[locationId] = container;
        }
        finally
        {
            loadingLocations.Remove(locationId);
        }
    }

    private static void AttachContainerToMarker(GameObject container, Transform markerTransform)
    {
        if (container.transform.parent != markerTransform)
        {
            container.transform.SetParent(markerTransform, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;
        }
    }

    private async Task<List<NoteEntry>> FetchNotesForLocationAsync(string locationId)
    {
        if (firebaseReady && dbRoot != null)
        {
            try
            {
                List<NoteEntry> firebaseNotes = await FetchNotesFromFirebaseAsync(locationId);
                if (firebaseNotes.Count > 0 || !useLocalJsonFallback)
                {
                    return firebaseNotes;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ImageTrackerV2] Firebase fetch failed for '{locationId}': {ex.Message}");
            }
        }

        if (useLocalJsonFallback && localJsonTemplate != null)
        {
            return ParseNotesFromJson(localJsonTemplate.text, locationId);
        }

        return new List<NoteEntry>();
    }

    private async Task<List<NoteEntry>> FetchNotesFromFirebaseAsync(string locationId)
    {
        var notes = new List<NoteEntry>();
        DataSnapshot notesSnapshot = await dbRoot.Child("Location").Child(locationId).Child("Notes").GetValueAsync();

        if (!notesSnapshot.Exists)
        {
            Debug.Log($"[ImageTrackerV2] No notes found in Firebase for location '{locationId}'.");
            return notes;
        }

        // Preserve key order (e.g., N1, N2, ...).
        var orderedChildren = new List<DataSnapshot>(notesSnapshot.Children);
        orderedChildren.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

        var userNameCache = new Dictionary<string, string>();

        foreach (DataSnapshot noteSnap in orderedChildren)
        {
            string uid = noteSnap.Child("uid").Value?.ToString() ?? string.Empty;
            string body = noteSnap.Child("text").Value?.ToString() ?? string.Empty;
            string pictureUrl = noteSnap.Child("pictureUrl").Value?.ToString() ?? string.Empty;

            string authorName = await ResolveUserNameAsync(uid, userNameCache);

            notes.Add(new NoteEntry
            {
                NoteId = noteSnap.Key,
                Uid = uid,
                AuthorName = authorName,
                Text = body,
                PictureUrl = pictureUrl
            });
        }

        return notes;
    }

    private async Task<string> ResolveUserNameAsync(string uid, Dictionary<string, string> cache)
    {
        if (string.IsNullOrEmpty(uid)) return "Unknown";
        if (cache.TryGetValue(uid, out string cached)) return cached;

        string resolved = uid;
        try
        {
            DataSnapshot nameSnap = await dbRoot.Child("Users").Child(uid).Child("name").GetValueAsync();
            if (nameSnap.Exists && nameSnap.Value != null)
            {
                resolved = nameSnap.Value.ToString();
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ImageTrackerV2] Could not read Users/{uid}/name: {ex.Message}");
        }

        cache[uid] = resolved;
        return resolved;
    }

    private static List<NoteEntry> ParseNotesFromJson(string jsonText, string locationId)
    {
        var result = new List<NoteEntry>();
        if (string.IsNullOrEmpty(jsonText)) return result;

        if (!(Json.Deserialize(jsonText) is Dictionary<string, object> root)) return result;

        Dictionary<string, object> usersDict = root.TryGetValue("Users", out object usersObj)
            ? usersObj as Dictionary<string, object>
            : null;

        if (!root.TryGetValue("Location", out object locObj) || !(locObj is Dictionary<string, object> locationsDict))
            return result;

        if (!locationsDict.TryGetValue(locationId, out object targetLocObj) || !(targetLocObj is Dictionary<string, object> targetLoc))
        {
            Debug.LogWarning($"[ImageTrackerV2] Location '{locationId}' not found in local JSON.");
            return result;
        }

        if (!targetLoc.TryGetValue("Notes", out object notesObj) || !(notesObj is Dictionary<string, object> notesDict))
            return result;

        var noteIds = new List<string>(notesDict.Keys);
        noteIds.Sort(string.CompareOrdinal);

        foreach (string noteId in noteIds)
        {
            if (!(notesDict[noteId] is Dictionary<string, object> noteData)) continue;

            string uid = noteData.TryGetValue("uid", out object uidObj) ? uidObj?.ToString() ?? string.Empty : string.Empty;
            string text = noteData.TryGetValue("text", out object textObj) ? textObj?.ToString() ?? string.Empty : string.Empty;
            string pic = noteData.TryGetValue("pictureUrl", out object picObj) ? picObj?.ToString() ?? string.Empty : string.Empty;

            string authorName = uid;
            if (usersDict != null && !string.IsNullOrEmpty(uid) &&
                usersDict.TryGetValue(uid, out object userObj) &&
                userObj is Dictionary<string, object> userData &&
                userData.TryGetValue("name", out object nameObj) && nameObj != null)
            {
                authorName = nameObj.ToString();
            }

            result.Add(new NoteEntry
            {
                NoteId = noteId,
                Uid = uid,
                AuthorName = string.IsNullOrEmpty(authorName) ? "Unknown" : authorName,
                Text = text,
                PictureUrl = pic
            });
        }

        return result;
    }

    private void SpawnNotesInGrid(Transform parent, List<NoteEntry> notes)
    {
        int count = notes.Count;
        if (count == 0) return;

        string currentUserUid = GetCurrentUserUid();
        int cols = maxColumns > 0 ? Mathf.Min(maxColumns, count) : Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt((float)count / cols);

        for (int i = 0; i < count; i++)
        {
            NoteEntry note = notes[i];
            GameObject noteObj = Instantiate(postitPrefab, parent);
            noteObj.name = $"PostIt_{note.NoteId}_{note.AuthorName}";

            if (!string.IsNullOrEmpty(currentUserUid) &&
                string.Equals(note.Uid, currentUserUid, StringComparison.Ordinal))
            {
                Renderer noteRenderer = noteObj.GetComponent<Renderer>();
                if (currentUserPostItMaterial == null)
                {
                    Debug.LogWarning("[ImageTrackerV2] Current-user post-it material is not assigned.", this);
                }
                else if (noteRenderer == null)
                {
                    Debug.LogWarning($"[ImageTrackerV2] No Renderer found on current-user note {noteObj.name}.", noteObj);
                }
                else
                {
                    noteRenderer.sharedMaterial = currentUserPostItMaterial;
                }
            }

            int col = i % cols;
            int row = i / cols;

            float x = centerGridOnMarker
                ? (col - (cols - 1) * 0.5f) * gridSpacing.x
                : col * gridSpacing.x;

            float z = centerGridOnMarker
                ? ((rows - 1) * 0.5f - row) * gridSpacing.y
                : -row * gridSpacing.y;

            noteObj.transform.localPosition = new Vector3(x, heightOffset, z);
            noteObj.transform.localRotation = postitPrefab.transform.localRotation;

            PopulatePostItUI(noteObj, note);
        }
    }

    private static string GetCurrentUserUid()
    {
        try
        {
            return FirebaseAuth.DefaultInstance?.CurrentUser?.UserId ?? string.Empty;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ImageTrackerV2] Could not read the current Firebase user: {ex.Message}");
            return string.Empty;
        }
    }

    private void PopulatePostItUI(GameObject noteObj, NoteEntry note)
    {
        TMP_Text nameText = FindChildText(noteObj.transform, "Canvas/nameText");
        if (nameText != null)
        {
            nameText.text = note.AuthorName;
        }
        else
        {
            Debug.LogWarning($"[ImageTrackerV2] Could not find 'Canvas/nameText' on {noteObj.name}.", noteObj);
        }

        TMP_Text bodyText = FindChildText(noteObj.transform, "Canvas/bodyText");
        if (bodyText != null)
        {
            bodyText.text = note.Text;
        }
        else
        {
            Debug.LogWarning($"[ImageTrackerV2] Could not find 'Canvas/bodyText' on {noteObj.name}.", noteObj);
        }

        Transform buttonTransform = noteObj.transform.Find("Canvas/Button");
        if (buttonTransform != null && buttonTransform.TryGetComponent(out Button button))
        {
            NoteEntry captured = note;
            button.onClick.AddListener(() =>
            {
                Debug.Log($"[ImageTrackerV2] Clicked note {captured.NoteId} by {captured.AuthorName}");
                onNoteClicked?.Invoke(captured.NoteId, captured);
            });
        }
    }

    private static TMP_Text FindChildText(Transform root, string relativePath)
    {
        Transform target = root.Find(relativePath);
        return target != null ? target.GetComponent<TMP_Text>() : null;
    }

    /// <summary>
    /// Clears cached spawned notes for a location and immediately re-fetches from the database
    /// if the marker is currently being tracked.
    /// </summary>
    public void RefreshLocation(string locationId)
    {
        if (string.IsNullOrEmpty(locationId)) return;

        if (locationContainers.TryGetValue(locationId, out GameObject container))
        {
            if (container != null) Destroy(container);
            locationContainers.Remove(locationId);
        }

        if (trackedImageManager == null) return;

        foreach (ARTrackedImage trackedImage in trackedImageManager.trackables)
        {
            if (trackedImage != null &&
                trackedImage.trackingState == TrackingState.Tracking &&
                trackedImage.referenceImage.name == locationId)
            {
                ShowOrSpawnLocationNotes(trackedImage, locationId);
                break;
            }
        }
    }
}
