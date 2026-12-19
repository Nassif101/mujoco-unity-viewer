using System;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// Poses of the map frame (x forward, y left, z up, yaw counterclockwise) in Unity's: the origins are the same, map x is
    /// Unity z, map y is Unity -x, map z is Unity y.
    /// </summary>
    public static class MapPose
    {
        public static Vector3 ToUnityPosition(double x, double y, double z) => new Vector3((float)-y, (float)z, (float)x);

        /// <summary>The rotation whose forward axis points along the heading <paramref name="yaw"/>.</summary>
        public static Quaternion ToUnityRotation(double yaw) => Quaternion.Euler(0f, (float)(-yaw * 180.0 / Math.PI), 0f);

        /// <summary>The rotation Rz(yaw) Ry(pitch) Rx(roll). A positive pitch lowers the front, a positive roll the right side.</summary>
        public static Quaternion ToUnityRotation(double roll, double pitch, double yaw)
        {
            double cr = Math.Cos(roll), sr = Math.Sin(roll);
            double cp = Math.Cos(pitch), sp = Math.Sin(pitch);
            double cy = Math.Cos(yaw), sy = Math.Sin(yaw);
            // the turned x and z axes: the first and third columns of the rotation
            var forward = ToUnityPosition(cy * cp, sy * cp, -sp);
            var up = ToUnityPosition(cy * sp * cr + sy * sr, sy * sp * cr - cy * sr, cp * cr);
            return Quaternion.LookRotation(forward, up);
        }
    }
}
