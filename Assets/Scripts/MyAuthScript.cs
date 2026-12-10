using TMPro;
using UnityEngine;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Database;
using UnityEngine.SceneManagement;
using System;
using Firebase;
public class MyAuthScript : MonoBehaviour
{
    [Header("Auth Inputs")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TMP_Text authStatusText;
    public Player player;
    
    public void Start()
    {
        // Register the AuthStateChangedHandler method to the StateChanged event
        FirebaseAuth.DefaultInstance.StateChanged += AuthStateChangedHandler;
    }

    public void AuthStateChangedHandler(object sender, EventArgs args)
    {
        // Check if user is already logged in
        if (FirebaseAuth.DefaultInstance.CurrentUser != null)
        {
            Debug.Log($"Current user is: {FirebaseAuth.DefaultInstance.CurrentUser.Email}");

            // If user is already logged in, switch immediately to the game scene
            SceneManager.LoadScene("GameScene");
        }
        else
        {
            Debug.Log("User is not logged in");
        }
    }
    // youd make this private for security reasons
    private void InputCheck()
    {
        // clear the error message
        authStatusText.text = "";
        // else if barrage of checking
        if (emailInput.text.Length == 0)
        {
            authStatusText.text = "Please enter an email address";
            return;
        }
        else if (passwordInput.text.Length == 0)
        {
            authStatusText.text = "Please enter a password";
            return;
        }
        else if (passwordInput.text.Length < 6)
        {
            authStatusText.text = "Password must be at least 6 characters";
            return;
        }
    }
    public void SignUp()
    {
        InputCheck();
        FirebaseAuth
        .DefaultInstance
        .CreateUserWithEmailAndPasswordAsync(emailInput.text, passwordInput.text)
        .ContinueWithOnMainThread(task =>
        {
             if (task.IsFaulted)
            {
                // Handle the error
                Debug.Log(task.Exception);

                var firebaseException = task.Exception.GetBaseException() as FirebaseException;
                var errorCode = (AuthError)firebaseException.ErrorCode;

                switch (errorCode)
                {
                    case AuthError.MissingEmail:
                        authStatusText.text = "Please enter an email address.";
                        break;
                    case AuthError.MissingPassword:
                        authStatusText.text = "Please enter a password.";
                        break;
                    case AuthError.WrongPassword:
                        authStatusText.text = "Incorrect password.";
                        break;
                    case AuthError.InvalidEmail:
                        authStatusText.text = "Invalid email address.";
                        break;
                    case AuthError.EmailAlreadyInUse:
                        authStatusText.text = "Email address is already in use.";
                        break;
                    default:
                        authStatusText.text = "Unknown error occurred.";
                        break;
                    
                }
            }
            else if (task.IsCanceled)
            {
                Debug.Log("Sign up canceled");
                authStatusText.text = "Sign up canceled";
            }
            else if (task.IsCompleted)
            {
                var authResult = task.Result;
                Debug.Log($"User Created, UID is {authResult.User.UserId}");
                var player = new Player("Unchanged", 10, Vector3.zero);
                var json = JsonUtility.ToJson(player);
                FirebaseDatabase
                .DefaultInstance
                .GetReference("player")
                .Child(authResult.User.UserId) //use the UID as the child
                .SetRawJsonValueAsync(json);
            }
        });
    }

    public void LogIn()
    {
        InputCheck();
        FirebaseAuth
        .DefaultInstance
        .SignInWithEmailAndPasswordAsync(emailInput.text, passwordInput.text)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.Log("Sign in failed");
                Debug.Log(task.Exception);
                authStatusText.text = "Sign in failed: " + task.Exception.Message;
            }
            else if (task.IsCanceled)
            {
                Debug.Log("Sign in canceled");
                authStatusText.text = "Sign in canceled";
            }
            else if (task.IsCompleted)
            {
                var authResult = task.Result;
                Debug.Log($"User Signed In, UID is {authResult.User.UserId}");

                // load the player data from the database
                FirebaseDatabase
                .DefaultInstance
                .GetReference("player")
                .Child(authResult.User.UserId) //use the UID as the child
                .GetValueAsync()
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted)
                    {
                        Debug.Log("Failed to load player data");
                        Debug.Log(task.Exception);
                        authStatusText.text = "Failed to load player data: " + task.Exception.Message;
                    }
                    else if (task.IsCanceled)
                    {
                        Debug.Log("Loading player data canceled");
                        authStatusText.text = "Loading player data canceled";
                    }
                    else if (task.IsCompleted)
                    {
                        var json = task.Result.GetRawJsonValue();
                        var player = JsonUtility.FromJson<Player>(json);
                        Debug.Log($"Player data loaded: {player.name}");
                        SceneManager.LoadScene("GameScene");
                    }
                });
            }
        });
    }

    public void ForgotPassword()
    {
        // Clear error message
        authStatusText.text = "";

        // Check that user entered an email
        if (emailInput.text.Length == 0)
        {
            authStatusText.text = "Please enter an email address";
            return;
        }

        FirebaseAuth.DefaultInstance
            .SendPasswordResetEmailAsync(emailInput.text)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    // Handle the error
                    Debug.LogError(task.Exception);
                    authStatusText.text = task.Exception.Message;
                }
                else if (task.IsCanceled)
                {
                    Debug.LogError("Forgot password was cancelled");
                    authStatusText.text = "Forgot password was cancelled";
                }
                else
                {
                    // Successfully sent password reset email
                    authStatusText.text = "Please check your email for steps to reset your password";
                }
            });
            
    }
     public void SignOut()
    {
        FirebaseAuth.DefaultInstance.SignOut();
        SceneManager.LoadScene("LoginScene");
    }
}
    
