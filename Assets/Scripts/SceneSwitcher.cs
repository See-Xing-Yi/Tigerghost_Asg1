using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// General-purpose scene switcher that can be attached to any UI Button (or invoked via UnityEvent).
/// </summary>
public class SceneSwitcher : MonoBehaviour
{
    [Tooltip("Exact name of the scene to load (must be added to Build Settings / Build Profiles).")]
    [SerializeField]
    private string sceneName;

    [Tooltip("Optional Button reference. If left empty, checks for a Button on this GameObject.")]
    [SerializeField]
    private UnityEngine.UI.Button targetButton;

    private void Awake()
    {
        if (targetButton == null)
        {
            targetButton = GetComponent<UnityEngine.UI.Button>();
        }

        if (targetButton != null)
        {
            targetButton.onClick.AddListener(SwitchScene);
        }
    }

    private void OnDestroy()
    {
        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(SwitchScene);
        }
    }

    /// <summary>
    /// Loads the configured scene by name.
    /// </summary>
    public void SwitchScene()
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("[SceneSwitcher] sceneName is empty.", this);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }
}
