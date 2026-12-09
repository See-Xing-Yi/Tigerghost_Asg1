using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls the MainUI canvas: opening NoteCreation and toggling MainUI visibility
/// while keeping the hide/unhide button accessible.
/// </summary>
public class MainUIController : MonoBehaviour
{
    [Header("UI Roots")]
    [Tooltip("Root GameObject of MainUI. Defaults to this GameObject if left empty.")]
    [SerializeField]
    private GameObject mainUIRoot;

    [Tooltip("Root GameObject of the NoteCreation UI.")]
    [SerializeField]
    private GameObject noteCreationUI;

    [Header("Buttons")]
    [SerializeField]
    private UnityEngine.UI.Button addNoteButton;

    [Tooltip("Parent object containing hideUI and unhideUI buttons (kept visible when MainUI is hidden).")]
    [SerializeField]
    private GameObject hideButtonRoot;

    [SerializeField]
    private UnityEngine.UI.Button hideUIButton;

    [SerializeField]
    private UnityEngine.UI.Button unhideUIButton;

    [Header("Optional Explicit Hide Targets")]
    [Tooltip("If empty, all direct children of MainUI except hideButtonRoot are hidden/shown.")]
    [SerializeField]
    private GameObject[] elementsToHide;

    private readonly List<GameObject> resolvedHideTargets = new List<GameObject>();

    private void Awake()
    {
        if (mainUIRoot == null)
        {
            mainUIRoot = gameObject;
        }

        ResolveHideTargets();

        if (addNoteButton != null)
        {
            addNoteButton.onClick.AddListener(OpenNoteCreation);
        }

        if (hideUIButton != null)
        {
            hideUIButton.onClick.AddListener(HideMainUIElements);
        }

        if (unhideUIButton != null)
        {
            unhideUIButton.onClick.AddListener(ShowMainUIElements);
        }
    }

    private void Start()
    {
        SetHideToggleState(isHidden: false);
    }

    private void OnDestroy()
    {
        if (addNoteButton != null)
        {
            addNoteButton.onClick.RemoveListener(OpenNoteCreation);
        }

        if (hideUIButton != null)
        {
            hideUIButton.onClick.RemoveListener(HideMainUIElements);
        }

        if (unhideUIButton != null)
        {
            unhideUIButton.onClick.RemoveListener(ShowMainUIElements);
        }
    }

    /// <summary>
    /// Shows the NoteCreation UI and hides MainUI.
    /// </summary>
    public void OpenNoteCreation()
    {
        if (noteCreationUI != null)
        {
            noteCreationUI.SetActive(true);
        }
        else
        {
            Debug.LogWarning("[MainUIController] noteCreationUI is not assigned.", this);
        }

        if (mainUIRoot != null)
        {
            mainUIRoot.SetActive(false);
        }
    }

    /// <summary>
    /// Hides the NoteCreation UI and shows MainUI.
    /// </summary>
    public void CloseNoteCreation()
    {
        if (noteCreationUI != null)
        {
            noteCreationUI.SetActive(false);
        }

        if (mainUIRoot != null)
        {
            mainUIRoot.SetActive(true);
        }
    }

    /// <summary>
    /// Hides all MainUI elements except hideButtonRoot and switches to the unhide button.
    /// </summary>
    public void HideMainUIElements()
    {
        SetHideToggleState(isHidden: true);
    }

    /// <summary>
    /// Restores all MainUI elements and switches back to the hide button.
    /// </summary>
    public void ShowMainUIElements()
    {
        SetHideToggleState(isHidden: false);
    }

    private void ResolveHideTargets()
    {
        resolvedHideTargets.Clear();

        if (elementsToHide != null && elementsToHide.Length > 0)
        {
            foreach (GameObject target in elementsToHide)
            {
                if (target != null && target != hideButtonRoot)
                {
                    resolvedHideTargets.Add(target);
                }
            }
            return;
        }

        if (mainUIRoot == null) return;

        Transform rootTransform = mainUIRoot.transform;
        for (int i = 0; i < rootTransform.childCount; i++)
        {
            GameObject child = rootTransform.GetChild(i).gameObject;
            if (IsPartOfHideButton(child)) continue;
            resolvedHideTargets.Add(child);
        }
    }

    private bool IsPartOfHideButton(GameObject candidate)
    {
        if (hideButtonRoot != null && candidate == hideButtonRoot) return true;
        if (hideUIButton != null && candidate.transform == hideUIButton.transform) return true;
        if (unhideUIButton != null && candidate.transform == unhideUIButton.transform) return true;
        return false;
    }

    private void SetHideToggleState(bool isHidden)
    {
        foreach (GameObject target in resolvedHideTargets)
        {
            if (target != null)
            {
                target.SetActive(!isHidden);
            }
        }

        if (hideButtonRoot != null)
        {
            hideButtonRoot.SetActive(true);
        }

        if (hideUIButton != null)
        {
            hideUIButton.gameObject.SetActive(!isHidden);
        }

        if (unhideUIButton != null)
        {
            unhideUIButton.gameObject.SetActive(isHidden);
        }
    }
}
