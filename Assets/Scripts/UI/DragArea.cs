using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RuneMathMage.UI
{
    /// <summary>Vùng bấm giữ rồi kéo: báo độ dời ngang (tính theo bề ngang màn hình, 1 = kéo hết màn hình).</summary>
    public class DragArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action onBegin, onEnd;
        public Action<float> onDrag;

        public void OnBeginDrag(PointerEventData e) => onBegin?.Invoke();
        public void OnDrag(PointerEventData e) => onDrag?.Invoke(e.delta.x / Mathf.Max(1f, Screen.width));
        public void OnEndDrag(PointerEventData e) => onEnd?.Invoke();
        void OnDisable() => onEnd?.Invoke();
    }
}
