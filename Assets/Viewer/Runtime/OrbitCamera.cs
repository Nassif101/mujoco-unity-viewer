using UnityEngine;
using UnityEngine.InputSystem;

namespace MujocoViewer
{
    public enum ViewerCamera
    {
        Orbit,
        Side,
        Payload,
        Free,
    }

    /// <summary>
    /// The camera that goes with the robot: around it (the right mouse button turns, the wheel zooms), from its left side,
    /// slightly to the rear, or on its panel.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        const float MinPitch = 5f, MaxPitch = 80f;

        [SerializeField] private Transform target;
        [SerializeField] private Transform payloadTarget;

        [Header("Orbit (m, degrees)")]
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.25f, 0f);
        [SerializeField] private float defaultDistanceMeters = 4f;
        [SerializeField] private float minimumDistanceMeters = 1.5f;
        [SerializeField] private float maximumDistanceMeters = 10f;
        [SerializeField] private float defaultPitchDegrees = 24f;
        [SerializeField] private float zoomSensitivity = 0.01f;
        [SerializeField] private float orbitSensitivity = 0.15f;
        [SerializeField] private float positionSmoothTime = 0.08f;
        [SerializeField] private float rotationSharpness = 16f;

        [Header("Side, in the robot's frame")]
        [SerializeField] private Vector3 rearLeftLocalPosition = new Vector3(-1.1f, 0.55f, -0.35f);
        [SerializeField] private Vector3 rearLeftLocalLookAt = new Vector3(0f, 0.02f, 0f);
        [SerializeField] private float rearLeftFieldOfViewDegrees = 70f;

        [Header("Payload, in the panel's frame")]
        [SerializeField] private Vector3 payloadLocalPosition = new Vector3(0f, 0.08f, 0f);
        [SerializeField] private Vector3 payloadLocalEulerAngles = Vector3.zero;
        [SerializeField] private float firstPersonNearClipMeters = 0.03f;

        private Camera view;
        private float nearClip, fieldOfView;
        private float distance, yaw, pitch;
        private Vector3 velocity;
        private ViewerCamera mode;

        public Transform Target => target;
        public Transform PayloadTarget => payloadTarget;

        /// <summary>The mouse does not move the camera: it is over a panel.</summary>
        public bool InputBlocked { get; set; }

        /// <summary>Orbit, Side or Payload.</summary>
        public ViewerCamera Mode
        {
            get => mode;
            set
            {
                mode = value;
                velocity = Vector3.zero;
                if (mode == ViewerCamera.Orbit) Recenter();
            }
        }

        public void Recenter()
        {
            distance = defaultDistanceMeters;
            yaw = 0f;
            pitch = defaultPitchDegrees;
        }

        void Awake()
        {
            view = GetComponent<Camera>();
            nearClip = view.nearClipPlane;
            fieldOfView = view.fieldOfView;
            Mode = ViewerCamera.Orbit;
        }

        // the free camera takes over
        void OnDisable()
        {
            view.nearClipPlane = nearClip;
            view.fieldOfView = fieldOfView;
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || InputBlocked || mode != ViewerCamera.Orbit) return;
            distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * zoomSensitivity, minimumDistanceMeters, maximumDistanceMeters);
            if (!mouse.rightButton.isPressed) return;
            var delta = mouse.delta.ReadValue();
            yaw += delta.x * orbitSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * orbitSensitivity, MinPitch, MaxPitch);
        }

        void LateUpdate()
        {
            if (target == null || payloadTarget == null) return;
            view.nearClipPlane = mode == ViewerCamera.Payload ? firstPersonNearClipMeters : nearClip;
            view.fieldOfView = mode == ViewerCamera.Side ? rearLeftFieldOfViewDegrees : fieldOfView;
            switch (mode)
            {
                case ViewerCamera.Payload:
                    transform.SetPositionAndRotation(payloadTarget.TransformPoint(payloadLocalPosition),
                        payloadTarget.rotation * Quaternion.Euler(payloadLocalEulerAngles));
                    break;
                case ViewerCamera.Side:
                    var from = target.TransformPoint(rearLeftLocalPosition);
                    Follow(from, Quaternion.LookRotation(target.TransformPoint(rearLeftLocalLookAt) - from, target.up));
                    break;
                default:
                    var rotation = Quaternion.Euler(pitch, target.eulerAngles.y + yaw, 0f);
                    Follow(target.position + targetOffset - rotation * Vector3.forward * distance, rotation);
                    break;
            }
        }

        void Follow(Vector3 position, Quaternion rotation)
        {
            transform.position = Vector3.SmoothDamp(transform.position, position, ref velocity, positionSmoothTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime));
        }
    }
}
