using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Handles vertical swipe-up gestures on the post-it RectTransform.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PostItSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField]
    private float swipeUpThreshold = 150f;

    [SerializeField]
    private float flyOffDistance = 1200f;

    [SerializeField]
    private float snapBackDuration = 0.2f;

    [SerializeField]
    private float flyOffDuration = 0.25f;

    public event Action OnSwipedUp;

    private RectTransform rectTransform;
    private Canvas parentCanvas;
    private Vector2 initialAnchoredPosition;
    private bool initialPositionCaptured;
    private Vector2 dragStartLocalPoint;
    private bool isInteractable = true;
    private Coroutine activeAnimation;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();
        CaptureInitialPosition();
    }

    private void OnEnable()
    {
        CaptureInitialPosition();
        ResetPosition();
    }

    public void Configure(float threshold, float flyDistance, float snapDuration, float flyDuration)
    {
        swipeUpThreshold = threshold;
        flyOffDistance = flyDistance;
        snapBackDuration = snapDuration;
        flyOffDuration = flyDuration;
    }

    public void SetInteractable(bool interactable)
    {
        isInteractable = interactable;
    }

    public void ResetPosition()
    {
        if (activeAnimation != null)
        {
            StopCoroutine(activeAnimation);
            activeAnimation = null;
        }

        if (rectTransform != null && initialPositionCaptured)
        {
            rectTransform.anchoredPosition = initialAnchoredPosition;
        }

        isInteractable = true;
    }

    public void SnapBack()
    {
        if (activeAnimation != null)
        {
            StopCoroutine(activeAnimation);
        }

        activeAnimation = StartCoroutine(AnimateToPosition(initialAnchoredPosition, snapBackDuration, () =>
        {
            isInteractable = true;
        }));
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!isInteractable) return;

        CaptureInitialPosition();

        if (activeAnimation != null)
        {
            StopCoroutine(activeAnimation);
            activeAnimation = null;
        }

        TryGetLocalPoint(eventData, out dragStartLocalPoint);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isInteractable) return;

        if (!TryGetLocalPoint(eventData, out Vector2 currentLocalPoint)) return;

        float deltaY = Mathf.Max(0f, currentLocalPoint.y - dragStartLocalPoint.y);
        rectTransform.anchoredPosition = new Vector2(initialAnchoredPosition.x, initialAnchoredPosition.y + deltaY);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isInteractable) return;

        float draggedUp = rectTransform.anchoredPosition.y - initialAnchoredPosition.y;
        if (draggedUp >= swipeUpThreshold)
        {
            isInteractable = false;
            Vector2 targetPos = new Vector2(initialAnchoredPosition.x, initialAnchoredPosition.y + flyOffDistance);
            activeAnimation = StartCoroutine(AnimateToPosition(targetPos, flyOffDuration, () =>
            {
                OnSwipedUp?.Invoke();
            }));
        }
        else
        {
            SnapBack();
        }
    }

    private void CaptureInitialPosition()
    {
        if (!initialPositionCaptured && rectTransform != null)
        {
            initialAnchoredPosition = rectTransform.anchoredPosition;
            initialPositionCaptured = true;
        }
    }

    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 localPoint)
    {
        RectTransform parentRect = rectTransform.parent as RectTransform;
        if (parentRect == null)
        {
            localPoint = Vector2.zero;
            return false;
        }

        Camera eventCamera = null;
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            eventCamera = parentCanvas.worldCamera;
        }

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            eventData.position,
            eventCamera,
            out localPoint);
    }

    private IEnumerator AnimateToPosition(Vector2 target, float duration, Action onComplete)
    {
        Vector2 start = rectTransform.anchoredPosition;
        float elapsed = 0f;

        if (duration <= 0f)
        {
            rectTransform.anchoredPosition = target;
            activeAnimation = null;
            onComplete?.Invoke();
            yield break;
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            rectTransform.anchoredPosition = Vector2.LerpUnclamped(start, target, eased);
            yield return null;
        }

        rectTransform.anchoredPosition = target;
        activeAnimation = null;
        onComplete?.Invoke();
    }
}
