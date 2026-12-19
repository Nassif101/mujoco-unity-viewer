using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// The shown robot: its base at x, y and yaw, its arm's joints, and its wheels turning with the measured speed as a
    /// skid-steer base's do. It only shows; nothing of it goes back to the simulation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RobotView : MonoBehaviour
    {
        [SerializeField] private float wheelRadius = 0.14f;
        [SerializeField] private float track = 3.0f;  // the effective one: the wheels slip sideways in a turn
        [SerializeField] private Transform payloadAnchor;
        [SerializeField] private ViewJoint[] arm = new ViewJoint[6];
        [SerializeField] private ViewJoint[] leftWheels = new ViewJoint[0];
        [SerializeField] private ViewJoint[] rightWheels = new ViewJoint[0];

        /// <summary>The arm's joints, from the base to the wrist.</summary>
        public ViewJoint[] Arm => arm;
        public int Wheels => leftWheels.Length + rightWheels.Length;

        /// <summary>The carried panel.</summary>
        public Transform Panel => payloadAnchor != null ? payloadAnchor.Find("PayloadPanel") : null;

        public void Apply(in RobotSample s, float dt)
        {
            transform.SetPositionAndRotation(MapPose.ToUnityPosition(s.X, s.Y, 0), MapPose.ToUnityRotation(s.Yaw));
            for (var i = 0; i < arm.Length && i < s.Joints.Length; ++i) arm[i].SetAngle((float)s.Joints[i]);
            if (!(dt > 0)) return;
            var left = (float)((s.V - s.Omega * track / 2) / wheelRadius * dt);
            var right = (float)((s.V + s.Omega * track / 2) / wheelRadius * dt);
            foreach (var w in leftWheels) w.SetAngle(w.Angle + left);
            foreach (var w in rightWheels) w.SetAngle(w.Angle + right);
        }

        /// <summary>Poses the robot at a planned state: x, y, yaw and the six joints.</summary>
        public void Apply(double[] state)
        {
            var joints = new double[6];
            for (var j = 0; j < 6; ++j) joints[j] = state[3 + j];
            Apply(new RobotSample(0, state[0], state[1], state[2], 0, 0, joints), 0f);
        }
    }
}
