using UnityEngine;

namespace MujocoViewer
{
    /// <summary>A joint of the shown robot: the link turns about <c>axis</c> from its rest rotation, by its joint's angle.</summary>
    [DisallowMultipleComponent]
    public sealed class ViewJoint : MonoBehaviour
    {
        [SerializeField] private string jointName = "";
        [SerializeField] private Vector3 axis = Vector3.right;
        [SerializeField] private Quaternion rest = Quaternion.identity;

        public string JointName => jointName;

        /// <summary>The angle set last (rad).</summary>
        public float Angle { get; private set; }

        public void SetAngle(float radians)
        {
            if (!float.IsFinite(radians)) return;
            Angle = (float)System.Math.IEEERemainder(radians, 2 * System.Math.PI);
            transform.localRotation = rest * Quaternion.AngleAxis(Angle * Mathf.Rad2Deg, axis);
        }
    }
}
