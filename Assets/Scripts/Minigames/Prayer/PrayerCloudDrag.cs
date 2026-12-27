using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrossTheLine.Minigames
{
    [RequireComponent(typeof(Button))]
    public sealed class PrayerCloudDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform answerArea;
        public Action dropped;
        RectTransform rect;
        Vector2 origin;
        int pointer;
        bool moving;

        public void OnBeginDrag(PointerEventData e)
        {
            if (moving || e.button != PointerEventData.InputButton.Left || !GetComponent<Button>().IsInteractable()) return;
            rect = (RectTransform)transform;
            pointer = e.pointerId;
            moving = true;
            origin = rect.anchoredPosition;
            e.eligibleForClick = false;
            rect.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!moving || pointer != e.pointerId) return;
            var parent = (RectTransform)rect.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var point))
                rect.anchoredPosition = new Vector2(Mathf.Clamp(point.x, -120, 120), Mathf.Clamp(point.y, -216, 216));
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!moving || pointer != e.pointerId) return;
            OnDisable();
            if (RectTransformUtility.RectangleContainsScreenPoint(answerArea, e.position, e.pressEventCamera))
                dropped?.Invoke();
        }

        void OnDisable()
        {
            if (moving) rect.anchoredPosition = origin;
            moving = false;
        }
    }
}
