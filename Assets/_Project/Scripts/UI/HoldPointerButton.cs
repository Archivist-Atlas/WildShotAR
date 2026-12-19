using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Detects instant press-down and continuous hold states on mobile UI trigger buttons
    /// so automatic weapons (UZI 9mm, AK-47) fire continuously while the finger is held down.
    /// </summary>
    public class HoldPointerButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }
        public event Action OnPressedDown;
        public event Action<bool> OnHoldChanged;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsHeld)
            {
                IsHeld = true;
                OnPressedDown?.Invoke();
                OnHoldChanged?.Invoke(true);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ReleaseHold();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ReleaseHold();
        }

        private void OnDisable()
        {
            ReleaseHold();
        }

        private void ReleaseHold()
        {
            if (IsHeld)
            {
                IsHeld = false;
                OnHoldChanged?.Invoke(false);
            }
        }
    }
}
