using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controls the LocationGame UI: MainUI (recallButton, nameplate), RetraceUI
/// (visited locations list & count), and ProfileUI (display/update name, status, logout).
/// </summary>
public class LocationGameUIController : MonoBehaviour
{
    [Header("Main UI")]
    [SerializeField] private Button recallButton;
    [SerializeField] private Button nameplateButton;
    [SerializeField] private TMP_Text nameplateUsernameText;

    [Header("Retrace UI")]
    [SerializeField] private GameObject retraceUIRoot;
    [SerializeField] private Button retraceCloseButton;
    [SerializeField] private TMP_Text locationText;
    [SerializeField] private TMP_Text locationCountText;

    [Header("Profile UI")]
    [SerializeField] private GameObject profileUIRoot;
    [SerializeField] private Button profileCloseButton;
    [SerializeField] private Button logoutButton;
    [SerializeField] private TMP_Text profileNameText;
    [SerializeField] private TMP_InputField nameInputField;
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text statusText;

    [Header("Scene Settings")]
    [SerializeField] private string loginSceneName = "loginPage";

    private readonly Dictionary<string, string> waypointNameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private string currentUserName = "Guest";
    private bool isFirebaseReady;
    private bool isUpdatingName;

    private void Awake()
    {
        LoadWaypointNames();

        if (recallButton != null)
            recallButton.onClick.AddListener(OpenRetraceUI);

        if (retraceCloseButton != null)
            retraceCloseButton.onClick.AddListener(CloseRetraceUI);

        if (nameplateButton != null)
            nameplateButton.onClick.AddListener(OpenProfileUI);

        if (profileCloseButton != null)
            profileCloseButton.onClick.AddListener(CloseProfileUI);

        if (continueButton != null)
            continueButton.onClick.AddListener(HandleContinueNameChange);

        if (logoutButton != null)
            logoutButton.onClick.AddListener(HandleLogout);

        if (retraceUIRoot != null)
            retraceUIRoot.SetActive(false);

        if (profileUIRoot != null)
            profileUIRoot.SetActive(false);

        SetStatusText(string.Empty);
        ApplyUserNameToUI(currentUserName);
    }

    private async void Start()
    {
        await EnsureFirebaseReadyAsync();
        if (this == null) return;

        await LoadCurrentUserNameAsync();
    }

    private void OnDestroy()
    {
        if (recallButton != null)
            recallButton.onClick.RemoveListener(OpenRetraceUI);

        if (retraceCloseButton != null)
            retraceCloseButton.onClick.RemoveListener(CloseRetraceUI);

        if (nameplateButton != null)
            nameplateButton.onClick.RemoveListener(OpenProfileUI);

        if (profileCloseButton != null)
            profileCloseButton.onClick.RemoveListener(CloseProfileUI);

        if (continueButton != null)
            continueButton.onClick.RemoveListener(HandleContinueNameChange);

        if (logoutButton != null)
            logoutButton.onClick.RemoveListener(HandleLogout);
    }

    public void OpenRetraceUI()
    {
        if (profileUIRoot != null)
            profileUIRoot.SetActive(false);

        if (retraceUIRoot != null)
            retraceUIRoot.SetActive(true);

        _ = RefreshRetraceUIAsync();
    }

    public void CloseRetraceUI()
    {
        if (retraceUIRoot != null)
            retraceUIRoot.SetActive(false);
    }

    public void OpenProfileUI()
    {
        if (retraceUIRoot != null)
            retraceUIRoot.SetActive(false);

        if (profileUIRoot != null)
            profileUIRoot.SetActive(true);

        SetStatusText(string.Empty);
        if (nameInputField != null)
            nameInputField.text = string.Empty;

        ApplyUserNameToUI(currentUserName);
        _ = LoadCurrentUserNameAsync();
    }

    public void CloseProfileUI()
    {
        if (profileUIRoot != null)
            profileUIRoot.SetActive(false);
    }

    private void HandleContinueNameChange()
    {
        if (isUpdatingName) return;
        _ = UpdateUserNameAsync();
    }

    private void HandleLogout()
    {
        try
        {
            FirebaseAuth.DefaultInstance?.SignOut();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocationGameUIController] SignOut failed: {ex.Message}", this);
        }

        if (!string.IsNullOrWhiteSpace(loginSceneName))
        {
            SceneManager.LoadScene(loginSceneName);
        }
    }

    private async Task<bool> EnsureFirebaseReadyAsync()
    {
        if (isFirebaseReady) return true;

        try
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            isFirebaseReady = status == DependencyStatus.Available;
            if (!isFirebaseReady)
            {
                Debug.LogWarning($"[LocationGameUIController] Firebase unavailable: {status}", this);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocationGameUIController] Firebase init failed: {ex.Message}", this);
            isFirebaseReady = false;
        }

        return isFirebaseReady;
    }

    private async Task LoadCurrentUserNameAsync()
    {
        if (!await EnsureFirebaseReadyAsync() || this == null)
        {
            ApplyUserNameToUI(currentUserName);
            return;
        }

        FirebaseUser user = GetCurrentUserSafe();
        if (user == null)
        {
            ApplyUserNameToUI("Guest");
            return;
        }

        string resolvedName = !string.IsNullOrWhiteSpace(user.DisplayName)
            ? user.DisplayName
            : (!string.IsNullOrWhiteSpace(user.Email) ? user.Email : "Player");

        try
        {
            DataSnapshot snap = await FirebaseDatabase.DefaultInstance
                .RootReference
                .Child("Users")
                .Child(user.UserId)
                .Child("name")
                .GetValueAsync();

            if (this == null) return;

            if (snap.Exists && snap.Value != null)
            {
                string dbName = snap.Value.ToString();
                if (!string.IsNullOrWhiteSpace(dbName))
                {
                    resolvedName = dbName;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocationGameUIController] Failed to load user name: {ex.Message}", this);
        }

        ApplyUserNameToUI(resolvedName);
    }

    private async Task UpdateUserNameAsync()
    {
        string newName = nameInputField != null ? nameInputField.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(newName))
        {
            SetStatusText("Please enter a name.");
            return;
        }

        isUpdatingName = true;
        if (continueButton != null)
            continueButton.interactable = false;

        SetStatusText("Updating name...");

        try
        {
            if (!await EnsureFirebaseReadyAsync() || this == null)
            {
                SetStatusText("Database unavailable.");
                return;
            }

            FirebaseUser user = GetCurrentUserSafe();
            if (user == null)
            {
                SetStatusText("Not signed in.");
                return;
            }

            await user.UpdateUserProfileAsync(new UserProfile { DisplayName = newName });
            await FirebaseDatabase.DefaultInstance
                .RootReference
                .Child("Users")
                .Child(user.UserId)
                .Child("name")
                .SetValueAsync(newName);

            if (this == null) return;

            ApplyUserNameToUI(newName);
            if (nameInputField != null)
                nameInputField.text = string.Empty;

            SetStatusText("Name updated!");
        }
        catch (Exception ex)
        {
            if (this == null) return;
            Debug.LogWarning($"[LocationGameUIController] Failed to update name: {ex.Message}", this);
            SetStatusText("Failed to update name.");
        }
        finally
        {
            isUpdatingName = false;
            if (this != null && continueButton != null)
                continueButton.interactable = true;
        }
    }

    private async Task RefreshRetraceUIAsync()
    {
        if (locationCountText != null)
            locationCountText.text = "0";

        if (locationText != null)
            locationText.text = "Loading...";

        if (!await EnsureFirebaseReadyAsync() || this == null)
        {
            if (locationText != null)
                locationText.text = "Unable to load locations.";
            return;
        }

        FirebaseUser user = GetCurrentUserSafe();
        if (user == null)
        {
            if (locationText != null)
                locationText.text = "Not signed in.";
            return;
        }

        try
        {
            DatabaseReference dbRoot = FirebaseDatabase.DefaultInstance.RootReference;
            DataSnapshot touchedSnap = await dbRoot
                .Child("Users")
                .Child(user.UserId)
                .Child("lidsTouched")
                .GetValueAsync();

            if (this == null) return;

            var visitedIds = new List<string>();
            if (touchedSnap.Exists)
            {
                foreach (DataSnapshot child in touchedSnap.Children)
                {
                    if (child.Value != null && Convert.ToBoolean(child.Value))
                    {
                        visitedIds.Add(child.Key);
                    }
                }
            }

            var locationNames = new List<string>(visitedIds.Count);
            foreach (string lid in visitedIds)
            {
                string displayName = await ResolveLocationNameAsync(dbRoot, lid);
                if (this == null) return;
                locationNames.Add(displayName);
            }

            if (locationCountText != null)
                locationCountText.text = locationNames.Count.ToString();

            if (locationText != null)
            {
                locationText.text = locationNames.Count > 0
                    ? string.Join("\n", locationNames)
                    : "No locations visited yet.";
            }
        }
        catch (Exception ex)
        {
            if (this == null) return;
            Debug.LogWarning($"[LocationGameUIController] Failed to load retrace locations: {ex.Message}", this);
            if (locationText != null)
                locationText.text = "Failed to load locations.";
        }
    }

    private async Task<string> ResolveLocationNameAsync(DatabaseReference dbRoot, string locationId)
    {
        try
        {
            DataSnapshot nameSnap = await dbRoot
                .Child("Location")
                .Child(locationId)
                .Child("name")
                .GetValueAsync();

            if (nameSnap.Exists && nameSnap.Value != null)
            {
                string dbName = nameSnap.Value.ToString();
                if (!string.IsNullOrWhiteSpace(dbName))
                {
                    return dbName;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LocationGameUIController] Could not read Location/{locationId}/name: {ex.Message}", this);
        }

        if (waypointNameMap.TryGetValue(locationId, out string wpName) && !string.IsNullOrWhiteSpace(wpName))
        {
            return wpName;
        }

        return locationId;
    }

    private void LoadWaypointNames()
    {
        waypointNameMap.Clear();
        Waypoint[] waypoints = Resources.LoadAll<Waypoint>("Waypoints");
        foreach (Waypoint wp in waypoints)
        {
            if (wp == null || string.IsNullOrWhiteSpace(wp.id) || string.IsNullOrWhiteSpace(wp.displayName))
                continue;

            waypointNameMap[wp.id] = wp.displayName;
            if (int.TryParse(wp.id, out int numericId))
            {
                waypointNameMap[numericId.ToString("D2")] = wp.displayName;
                waypointNameMap[numericId.ToString()] = wp.displayName;
            }
        }
    }

    private void ApplyUserNameToUI(string userName)
    {
        currentUserName = string.IsNullOrWhiteSpace(userName) ? "Guest" : userName;

        if (nameplateUsernameText != null)
            nameplateUsernameText.text = currentUserName;

        if (profileNameText != null)
            profileNameText.text = currentUserName;
    }

    private void SetStatusText(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private static FirebaseUser GetCurrentUserSafe()
    {
        try
        {
            return FirebaseAuth.DefaultInstance?.CurrentUser;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
