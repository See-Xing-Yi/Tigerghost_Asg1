using UnityEngine;
using UnityEngine.InputSystem;

namespace Mapbox.Example.Scripts.MapInput
{
    public class CameraRotate : MonoBehaviour
    {
        private Vector2 _previousPosition;
        public float Speed = 1;

        private void Update()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.isPressed)
            {
                var touch = touchscreen.primaryTouch;
                UpdateRotation(touch.press.wasPressedThisFrame, true, touch.position.ReadValue());
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                UpdateRotation(
                    mouse.leftButton.wasPressedThisFrame,
                    mouse.leftButton.isPressed,
                    mouse.position.ReadValue());
            }
        }

        private void UpdateRotation(bool pressedThisFrame, bool isPressed, Vector2 currentPosition)
        {
            if (pressedThisFrame)
            {
                _previousPosition = currentPosition;
            }

            if (!isPressed)
            {
                return;
            }

            var delta = currentPosition - _previousPosition;
            transform.Rotate(Vector3.up, delta.x * Speed);
            _previousPosition = currentPosition;
        }
    }
}
