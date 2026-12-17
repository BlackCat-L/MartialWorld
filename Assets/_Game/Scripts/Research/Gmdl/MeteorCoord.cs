using UnityEngine;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Meteor (Z-up, RH) → Unity (Y-up, LH) matching meteor_for_unity (Joe/WeeirJoe):
    /// position (x,y,z) → (x,z,y); quaternion file (w,x,y,z) → Unity (-x,-z,-y,w).
    /// </summary>
    public static class MeteorCoord
    {
        public static Vector3 ToUnity(Vector3 meteor, float scale)
        {
            return new Vector3(meteor.x, meteor.z, meteor.y) * scale;
        }

        /// <summary>Meteor BNC/AMB quaternion components stored as w,x,y,z.</summary>
        public static Quaternion ToUnityQuat(float w, float x, float y, float z)
        {
            return new Quaternion(-x, -z, -y, w);
        }
    }
}
