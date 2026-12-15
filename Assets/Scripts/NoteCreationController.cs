using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using TMPro;
using UnityEngine;

/// <summary>
/// Controls the NoteCreation UI: displays the current user's name (or fallback),
/// listens for post-it swipe-up gestures, writes new notes to Firebase Realtime Database,
/// and triggers a fresh snapshot in ImageTrackerV2.
/// </summary>
public class NoteCreationController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField]
    private ImageTrackerV2 imageTracker;

    [SerializeField]
    private MainUIController mainUIController;

    [Tooltip("Root GameObject of NoteCreation UI. Defaults to this GameObject if left empty.")]
    [SerializeField]
    private GameObject noteCreationRoot;

    [Tooltip("Optional MainUI root fallback if MainUIController is not assigned.")]
    [SerializeField]
    private GameObject mainUIRoot;

    [Header("Note UI Elements")]
    [SerializeField]
    private TMP_Text nameDisplay;

    [SerializeField]
    private TMP_InputField noteInputField;

    [SerializeField]
    private RectTransform postItRect;

    [SerializeField]
    private UnityEngine.UI.Button backButton;

    [Header("Swipe Settings")]
    [SerializeField]
    private float swipeUpThreshold = 150f;

    [SerializeField]
    private float flyOffDistance = 1200f;

    [SerializeField]
    private float snapBackDuration = 0.2f;

    [SerializeField]
    private float flyOffDuration = 0.25f;

    [Header("Fallback / Debug")]
    [Tooltip("Name shown in NameDisplay when no user name is available.")]
    [SerializeField]
    private string fallbackDisplayName = "debugEditor";

    [Tooltip("UID written to the database when no Firebase user is signed in.")]
    [SerializeField]
    private string fallbackUid = "1";

    [Tooltip("User name stored under Users/{fallbackUid}/name when no Firebase user is signed in.")]
    [SerializeField]
    private string fallbackDbUserName = "editor";

    [Tooltip("Optional Location ID fallback for Editor testing if no AR marker has been scanned yet.")]
    [SerializeField]
    private string fallbackLocationId = "";

    private PostItSwipeHandler swipeHandler;
    private bool isSubmitting;

    private void Awake()
    {
        if (noteCreationRoot == null)
        {
            noteCreationRoot = gameObject;
        }

        if (postItRect != null)
        {
            swipeHandler = postItRect.GetComponent<PostItSwipeHandler>();
            if (swipeHandler == null)
            {
                swipeHandler = postItRect.gameObject.AddComponent<PostItSwipeHandler>();
            }

            swipeHandler.Configure(swipeUpThreshold, flyOffDistance, snapBackDuration, flyOffDuration);
            swipeHandler.OnSwipedUp += HandlePostItSwipedUp;
        }
        else
        {
            Debug.LogWarning("[NoteCreationController] postItRect is not assigned.", this);
        }

        if (backButton != null)
        {
            backButton.onClick.AddListener(ReturnToMainUI);
        }
    }

    private void OnEnable()
    {
        isSubmitting = false;
        if (swipeHandler != null)
        {
            swipeHandler.ResetPosition();
        }

        _ = RefreshNameDisplayAsync();
    }

    private void OnDestroy()
    {
        if (swipeHandler != null)
        {
            swipeHandler.OnSwipedUp -= HandlePostItSwipedUp;
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(ReturnToMainUI);
        }
    }

    /// <summary>
    /// Closes NoteCreation and returns to MainUI without posting.
    /// </summary>
    public void ReturnToMainUI()
    {
        if (mainUIController != null)
        {
            mainUIController.CloseNoteCreation();
            return;
        }

        if (noteCreationRoot != null)
        {
            noteCreationRoot.SetActive(false);
        }

        if (mainUIRoot != null)
        {
            mainUIRoot.SetActive(true);
        }
    }

    private async Task RefreshNameDisplayAsync()
    {
        if (nameDisplay == null) return;

        nameDisplay.text = fallbackDisplayName;

        FirebaseUser currentUser = GetCurrentUserSafe();
        if (currentUser == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(currentUser.DisplayName))
        {
            nameDisplay.text = currentUser.DisplayName;
            return;
        }

        try
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (status != DependencyStatus.Available) return;

            DataSnapshot snap = await FirebaseDatabase.DefaultInstance.RootReference
                .Child("Users")
                .Child(currentUser.UserId)
                .Child("name")
                .GetValueAsync();

            if (this == null || nameDisplay == null) return;

            if (snap.Exists && snap.Value != null)
            {
                string dbName = snap.Value.ToString();
                if (!string.IsNullOrWhiteSpace(dbName))
                {
                    nameDisplay.text = dbName;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[NoteCreationController] Failed to fetch user name: {ex.Message}", this);
        }
    }

    private void HandlePostItSwipedUp()
    {
        if (isSubmitting) return;
        _ = SubmitPostItAsync();
    }

    private async Task SubmitPostItAsync()
    {
        isSubmitting = true;

        try
        {
            string noteText = noteInputField != null ? noteInputField.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(noteText))
            {
                Debug.LogWarning("[NoteCreationController] Cannot post an empty note.", this);
                swipeHandler?.SnapBack();
                return;
            }

            string locationId = imageTracker != null && !string.IsNullOrEmpty(imageTracker.MostRecentLocationId)
                ? imageTracker.MostRecentLocationId
                : fallbackLocationId;

            if (string.IsNullOrEmpty(locationId))
            {
                Debug.LogWarning("[NoteCreationController] No scanned marker Location ID found.", this);
                swipeHandler?.SnapBack();
                return;
            }

            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (status != DependencyStatus.Available)
            {
                Debug.LogError($"[NoteCreationController] Firebase unavailable: {status}", this);
                swipeHandler?.SnapBack();
                return;
            }

            DatabaseReference dbRoot = FirebaseDatabase.DefaultInstance.RootReference;
            FirebaseUser currentUser = GetCurrentUserSafe();
            string uid = currentUser != null ? currentUser.UserId : fallbackUid;

            if (currentUser == null)
            {
                await TryEnsureFallbackUserInDatabaseAsync(dbRoot, uid, fallbackDbUserName);
            }

            var noteData = new Dictionary<string, object>
            {
                { "uid", uid },
                { "text", noteText },
                { "pictureUrl", string.Empty }
            };

            DatabaseReference newNoteRef = dbRoot
                .Child("Location")
                .Child(locationId)
                .Child("Notes")
                .Push();

            await newNoteRef.SetValueAsync(noteData);
            await TryRecordLocationTouchedAsync(dbRoot, uid, locationId);

            if (this == null) return;

            Debug.Log($"[NoteCreationController] Posted note '{newNoteRef.Key}' to Location/{locationId} as uid '{uid}'.");

            if (imageTracker != null)
            {
                imageTracker.RefreshLocation(locationId);
            }

            if (noteInputField != null)
            {
                noteInputField.text = string.Empty;
            }

            swipeHandler?.ResetPosition();
            ReturnToMainUI();
        }
        catch (Exception ex)
        {
            string details = ex.InnerException != null
                ? $"{ex.Message} -> {ex.InnerException.Message}"
                : ex.Message;
            Debug.LogError($"[NoteCreationController] Failed to post note: {details}", this);
            swipeHandler?.SnapBack();
        }
        finally
        {
            isSubmitting = false;
        }
    }

    private static async Task TryRecordLocationTouchedAsync(DatabaseReference dbRoot, string uid, string locationId)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(locationId)) return;

        try
        {
            await dbRoot
                .Child("Users")
                .Child(uid)
                .Child("lidsTouched")
                .Child(locationId)
                .SetValueAsync(true);
        }
        catch (Exception ex)
        {
            string details = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            Debug.LogWarning($"[NoteCreationController] Could not update Users/{uid}/lidsTouched/{locationId} ({details}).");
        }
    }

    private static async Task TryEnsureFallbackUserInDatabaseAsync(DatabaseReference dbRoot, string uid, string userName)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(userName)) return;

        try
        {
            DatabaseReference nameRef = dbRoot.Child("Users").Child(uid).Child("name");
            DataSnapshot existing = await nameRef.GetValueAsync();
            if (!existing.Exists || existing.Value == null || string.IsNullOrWhiteSpace(existing.Value.ToString()))
            {
                await nameRef.SetValueAsync(userName);
            }
        }
        catch (Exception ex)
        {
            string details = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            Debug.LogWarning($"[NoteCreationController] Could not read/write Users/{uid}/name ({details}). Proceeding to post note.");
        }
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
