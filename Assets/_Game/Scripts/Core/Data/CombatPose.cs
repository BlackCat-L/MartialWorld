using System;
using EdgeGap.Core.Timeline;
using UnityEngine;

namespace EdgeGap.Core.Data
{
    [Serializable]
    public struct HitBoxProfile
    {
        public Vector3 size;
        public Vector3 offset;
        public float rotationDeg;
    }

    [Serializable]
    public class AttackWindow
    {
        public int start = 4;
        public int end = 10;
        public AttackType type = AttackType.Melee;
        public string bone = "weapon";
        public HitBoxProfile box = new HitBoxProfile
        {
            size = new Vector3(0.4f, 0.4f, 1.2f),
            offset = new Vector3(0f, 0f, 0.6f)
        };
        public float damage = 15f;
        public int hitstunFrames = 8;
        public float knockback = 2f;
        public int maxTargets = 0;
        public bool oncePerTarget = true;
    }

    [CreateAssetMenu(menuName = "EdgeGap/Combat Pose", fileName = "Pose_")]
    public sealed class CombatPose : ScriptableObject
    {
        public string poseId = "blade.light_01";
        public string displayName = "Light Slash";
        public WeaponFamily family = WeaponFamily.Blade;
        public AnimationClip animClip;
        public int clipFps = 30;

        public FrameRange total = new FrameRange { start = 0, end = 18 };
        public FrameRange action = new FrameRange { start = 3, end = 12 };
        public FrameRange nextPoseWindow = new FrameRange { start = 10, end = 16 };

        public AttackWindow[] attackWindows = { new AttackWindow() };
        public string linkPoseId;
        public bool groundOk = true;
        public bool airOk;

        public float DurationSeconds => total.ToSeconds(clipFps);
    }
}
