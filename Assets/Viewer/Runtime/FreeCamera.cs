using UnityEngine;
using UnityEngine.InputSystem;

namespace MujocoViewer
{
    /// <summary>
    /// A camera to fly: W A S D move it, Q and E lower and raise it, Shift makes it four times as fast, the wheel sets its
    /// speed (0.5 to 20 m/s); the right mouse button, or Control and the left one, turns it. It also flies while the
    /// simulation is paused.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FreeCamera : MonoBehaviour
    {
        [SerializeField] private float speed = 3f;
        [SerializeField] private float lookDegreesPerPixel = 0.15f;
        private float yaw, pitch;

        /// <summary>The mouse is over a panel: it turns nothing and sets no speed.</summary>
        public bool InputBlocked { get; set; }

        void OnEnable()
        {
            var e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180 ? e.x - 360 : e.x;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || GUIUtility.keyboardControl != 0) return;  // typing in a text field
            if (mouse != null && !InputBlocked)
            {
                var scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0) speed = Mathf.Clamp(speed * (scroll > 0 ? 1.25f : 0.8f), 0.5f, 20f);
                if (mouse.rightButton.isPressed || (keyboard.ctrlKey.isPressed && mouse.leftButton.isPressed))
                {
                    var d = mouse.delta.ReadValue();
                    yaw += d.x * lookDegreesPerPixel;
                    pitch = Mathf.Clamp(pitch - d.y * lookDegreesPerPixel, -89f, 89f);
                    transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                }
            }
            var move = Vector3.zero;
            if (keyboard.wKey.isPressed) move += Vector3.forward;
            if (keyboard.sKey.isPressed) move += Vector3.back;
            if (keyboard.dKey.isPressed) move += Vector3.right;
            if (keyboard.aKey.isPressed) move += Vector3.left;
            if (keyboard.eKey.isPressed) move += Vector3.up;
            if (keyboard.qKey.isPressed) move += Vector3.down;
            var rate = speed * (keyboard.shiftKey.isPressed ? 4f : 1f);
            transform.position += transform.rotation * move.normalized * (rate * Time.unscaledDeltaTime);
        }
    }
}
