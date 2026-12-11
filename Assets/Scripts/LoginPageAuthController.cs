using System;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoginPageAuthController : MonoBehaviour
{
    [Header("Layers")]
    [SerializeField] private GameObject signupLayer;
    [SerializeField] private GameObject loginLayer;

    [Header("Main Screen Buttons")]
    [SerializeField] private Button openLoginLayerButton;
    [SerializeField] private Button openSignupLayerButton;

    [Header("Sign Up UI")]
    [SerializeField] private TMP_InputField signupNameInput;
    [SerializeField] private TMP_InputField signupEmailInput;
    [SerializeField] private TMP_InputField signupPasswordInput;
    [SerializeField] private TMP_Text signupStatusText;
    [SerializeField] private Button signupSubmitButton;
    [SerializeField] private Button signupDimCloseButton;

    [Header("Log In UI")]
    [SerializeField] private TMP_InputField loginEmailInput;
    [SerializeField] private TMP_InputField loginPasswordInput;
    [SerializeField] private TMP_Text loginStatusText;
    [SerializeField] private Button loginSubmitButton;
    [SerializeField] private Button loginDimCloseButton;

    [Header("Scene Settings")]
    [SerializeField] private string gameSceneName = "LocationGame";

    private FirebaseAuth auth;
    private bool isFirebaseReady;
    private bool isBusy;
    private bool isAuthActionInProgress;
    private bool isTransitioningScene;

    private void Awake()
    {
        if (openLoginLayerButton != null)
            openLoginLayerButton.onClick.AddListener(ShowLoginLayer);

        if (openSignupLayerButton != null)
            openSignupLayerButton.onClick.AddListener(ShowSignupLayer);

        if (signupSubmitButton != null)
            signupSubmitButton.onClick.AddListener(SignUp);

        if (loginSubmitButton != null)
            loginSubmitButton.onClick.AddListener(LogIn);

        if (signupDimCloseButton != null)
            signupDimCloseButton.onClick.AddListener(HideLayers);

        if (loginDimCloseButton != null)
            loginDimCloseButton.onClick.AddListener(HideLayers);

        HideLayers();
        ClearStatusTexts();
    }

    private void Start()
    {
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (this == null) return;

            if (task.IsFaulted || task.IsCanceled || task.Result != DependencyStatus.Available)
            {
                Debug.LogError($"[LoginPageAuthController] Firebase dependencies unavailable: {task.Result} {task.Exception}");
                SetStatus(signupStatusText, "Authentication service unavailable.");
                SetStatus(loginStatusText, "Authentication service unavailable.");
                return;
            }

            auth = FirebaseAuth.DefaultInstance;
            isFirebaseReady = true;
            auth.StateChanged += AuthStateChangedHandler;

            if (auth.CurrentUser != null && !isAuthActionInProgress)
            {
                Debug.Log($"[LoginPageAuthController] Current user is: {auth.CurrentUser.Email}");
                LoadGameScene();
            }
        });
    }

    private void OnDestroy()
    {
        if (auth != null)
        {
            auth.StateChanged -= AuthStateChangedHandler;
        }
    }

    public void ShowSignupLayer()
    {
        if (loginLayer != null) loginLayer.SetActive(false);
        if (signupLayer != null) signupLayer.SetActive(true);
        SetStatus(signupStatusText, string.Empty);
    }

    public void ShowLoginLayer()
    {
        if (signupLayer != null) signupLayer.SetActive(false);
        if (loginLayer != null) loginLayer.SetActive(true);
        SetStatus(loginStatusText, string.Empty);
    }

    public void HideLayers()
    {
        if (signupLayer != null) signupLayer.SetActive(false);
        if (loginLayer != null) loginLayer.SetActive(false);
    }

    public void SignUp()
    {
        if (isBusy) return;
        if (!EnsureFirebaseReady(signupStatusText)) return;

        string playerName = signupNameInput != null ? signupNameInput.text.Trim() : string.Empty;
        string email = signupEmailInput != null ? signupEmailInput.text.Trim() : string.Empty;
        string password = signupPasswordInput != null ? signupPasswordInput.text : string.Empty;

        if (!ValidateInputs(signupStatusText, email, password, requireName: true, playerName: playerName))
            return;

        SetBusy(true, signupSubmitButton);
        isAuthActionInProgress = true;
        SetStatus(signupStatusText, "Creating account...");

        auth.CreateUserWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (this == null) return;

            if (task.IsFaulted)
            {
                Debug.LogWarning($"[LoginPageAuthController] Sign up failed: {task.Exception}");
                SetStatus(signupStatusText, GetAuthErrorMessage(task.Exception, isSignUp: true));
                isAuthActionInProgress = false;
                SetBusy(false, signupSubmitButton);
                return;
            }

            if (task.IsCanceled)
            {
                SetStatus(signupStatusText, "Sign up canceled.");
                isAuthActionInProgress = false;
                SetBusy(false, signupSubmitButton);
                return;
            }

            FirebaseUser newUser = task.Result.User;
            Debug.Log($"[LoginPageAuthController] User Created, UID is {newUser.UserId}");

            newUser.UpdateUserProfileAsync(new UserProfile { DisplayName = playerName });

            var player = new Player(playerName);
            string json = player.ToJson();

            FirebaseDatabase.DefaultInstance
                .RootReference
                .Child("Users")
                .Child(newUser.UserId)
                .SetRawJsonValueAsync(json)
                .ContinueWithOnMainThread(dbTask =>
                {
                    if (this == null) return;

                    if (dbTask.IsFaulted)
                    {
                        Debug.LogError($"[LoginPageAuthController] Failed to save player data: {dbTask.Exception}");
                        SetStatus(signupStatusText, "Account created, but failed to save profile.");
                        isAuthActionInProgress = false;
                        SetBusy(false, signupSubmitButton);
                        return;
                    }

                    if (dbTask.IsCanceled)
                    {
                        SetStatus(signupStatusText, "Saving profile canceled.");
                        isAuthActionInProgress = false;
                        SetBusy(false, signupSubmitButton);
                        return;
                    }

                    LoadGameScene();
                });
        });
    }

    public void LogIn()
    {
        if (isBusy) return;
        if (!EnsureFirebaseReady(loginStatusText)) return;

        string email = loginEmailInput != null ? loginEmailInput.text.Trim() : string.Empty;
        string password = loginPasswordInput != null ? loginPasswordInput.text : string.Empty;

        if (!ValidateInputs(loginStatusText, email, password, requireName: false))
            return;

        SetBusy(true, loginSubmitButton);
        isAuthActionInProgress = true;
        SetStatus(loginStatusText, "Signing in...");

        auth.SignInWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (this == null) return;

            if (task.IsFaulted)
            {
                Debug.LogWarning($"[LoginPageAuthController] Sign in failed: {task.Exception}");
                SetStatus(loginStatusText, GetAuthErrorMessage(task.Exception, isSignUp: false));
                isAuthActionInProgress = false;
                SetBusy(false, loginSubmitButton);
                return;
            }

            if (task.IsCanceled)
            {
                SetStatus(loginStatusText, "Sign in canceled.");
                isAuthActionInProgress = false;
                SetBusy(false, loginSubmitButton);
                return;
            }

            FirebaseUser user = task.Result.User;
            Debug.Log($"[LoginPageAuthController] User Signed In, UID is {user.UserId}");

            FirebaseDatabase.DefaultInstance
                .RootReference
                .Child("Users")
                .Child(user.UserId)
                .GetValueAsync()
                .ContinueWithOnMainThread(dbTask =>
                {
                    if (this == null) return;

                    if (dbTask.IsFaulted)
                    {
                        Debug.LogWarning($"[LoginPageAuthController] Failed to load player data: {dbTask.Exception}");
                        SetStatus(loginStatusText, "Failed to load player data.");
                        isAuthActionInProgress = false;
                        SetBusy(false, loginSubmitButton);
                        return;
                    }

                    if (dbTask.IsCanceled)
                    {
                        SetStatus(loginStatusText, "Loading player data canceled.");
                        isAuthActionInProgress = false;
                        SetBusy(false, loginSubmitButton);
                        return;
                    }

                    if (dbTask.Result.Exists)
                    {
                        var player = Player.FromJson(dbTask.Result.GetRawJsonValue());
                        Debug.Log($"[LoginPageAuthController] Player data loaded: {player.name}");
                    }

                    LoadGameScene();
                });
        });
    }

    private void AuthStateChangedHandler(object sender, EventArgs args)
    {
        if (this == null || auth == null || isAuthActionInProgress || isTransitioningScene)
            return;

        if (auth.CurrentUser != null)
        {
            Debug.Log($"[LoginPageAuthController] Current user is: {auth.CurrentUser.Email}");
            LoadGameScene();
        }
        else
        {
            Debug.Log("[LoginPageAuthController] User is not logged in");
        }
    }

    private bool EnsureFirebaseReady(TMP_Text statusText)
    {
        if (isFirebaseReady && auth != null) return true;

        SetStatus(statusText, "Authentication service is still initializing.");
        return false;
    }

    private bool ValidateInputs(TMP_Text statusText, string email, string password, bool requireName, string playerName = "")
    {
        SetStatus(statusText, string.Empty);

        if (requireName && string.IsNullOrEmpty(playerName))
        {
            SetStatus(statusText, "Please enter a name.");
            return false;
        }

        if (string.IsNullOrEmpty(email))
        {
            SetStatus(statusText, "Please enter an email address.");
            return false;
        }

        if (string.IsNullOrEmpty(password))
        {
            SetStatus(statusText, "Please enter a password.");
            return false;
        }

        if (password.Length < 6)
        {
            SetStatus(statusText, "Password must be at least 6 characters.");
            return false;
        }

        return true;
    }

    private void LoadGameScene()
    {
        if (isTransitioningScene) return;
        isTransitioningScene = true;
        SceneManager.LoadScene(gameSceneName);
    }

    private void ClearStatusTexts()
    {
        SetStatus(signupStatusText, string.Empty);
        SetStatus(loginStatusText, string.Empty);
    }

    private void SetBusy(bool busy, Button activeSubmitButton)
    {
        isBusy = busy;
        if (activeSubmitButton != null)
            activeSubmitButton.interactable = !busy;
    }

    private static void SetStatus(TMP_Text statusText, string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private static string GetAuthErrorMessage(AggregateException exception, bool isSignUp)
    {
        if (exception != null && exception.GetBaseException() is FirebaseException firebaseEx)
        {
            var errorCode = (AuthError)firebaseEx.ErrorCode;
            switch (errorCode)
            {
                case AuthError.MissingEmail:
                    return "Please enter an email address.";
                case AuthError.MissingPassword:
                    return "Please enter a password.";
                case AuthError.InvalidEmail:
                    return "Invalid email address.";
                case AuthError.EmailAlreadyInUse:
                    return "Email address is already in use.";
                case AuthError.WeakPassword:
                    return "Password must be at least 6 characters.";
                case AuthError.WrongPassword:
                    return "Incorrect password.";
                case AuthError.UserNotFound:
                    return "No account found with that email.";
                case AuthError.UserDisabled:
                    return "This account has been disabled.";
                case AuthError.TooManyRequests:
                    return "Too many attempts. Please try again later.";
                case AuthError.NetworkRequestFailed:
                    return "Network error. Please check your connection.";
                default:
                    return string.IsNullOrEmpty(firebaseEx.Message)
                        ? (isSignUp ? "Sign up failed." : "Sign in failed.")
                        : firebaseEx.Message;
            }
        }

        return isSignUp ? "Sign up failed." : "Sign in failed.";
    }
}
