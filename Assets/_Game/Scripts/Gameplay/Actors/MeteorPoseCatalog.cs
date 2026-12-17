using System.IO;
using EdgeGap.Core.Data;
using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// 流星 Pose 编号 → AMB 帧区间（对照 P0.POS + 社区 Pose 表）。
    /// source0 = Common/character.amb；source1 = 角色 p*.amb。
    /// </summary>
    public static class MeteorPoseCatalog
    {
        public enum Dir
        {
            Idle = 0,
            Forward = 1,
            Right = 2,
            Left = 3,
            Back = 4
        }

        public struct PoseFrames
        {
            public int poseId;
            public int source; // 0 shared, 1 character
            public int start;
            public int end;
            public bool loop;

            public ResearchAnimFsm.ClipRef ToClip(string sharedAmb, string characterAmb)
            {
                string path = source == 1 ? characterAmb : sharedAmb;
                if (string.IsNullOrEmpty(path))
                    path = sharedAmb ?? characterAmb;
                return new ResearchAnimFsm.ClipRef
                {
                    ambPath = path,
                    start = start,
                    end = end,
                    loop = loop
                };
            }
        }

        // —— 待机 / 持武姿态 ——
        public static readonly PoseFrames Idle = new PoseFrames
            { poseId = 0, source = 1, start = 1, end = 65, loop = true };
        public static readonly PoseFrames StanceDagger = new PoseFrames
            { poseId = 5, source = 0, start = 7442, end = 7490, loop = true };
        public static readonly PoseFrames StanceBlade = new PoseFrames
            { poseId = 8, source = 0, start = 7542, end = 7590, loop = true };
        public static readonly PoseFrames StanceSword = new PoseFrames
            { poseId = 6, source = 0, start = 7492, end = 7540, loop = true };
        public static readonly PoseFrames StanceSpear = new PoseFrames
            { poseId = 7, source = 0, start = 291, end = 351, loop = true };

        // —— 四向走（Pose 140–143）——
        public static readonly PoseFrames WalkForward = new PoseFrames
            { poseId = 140, source = 1, start = 218, end = 308, loop = true };
        public static readonly PoseFrames WalkRight = new PoseFrames
            { poseId = 141, source = 0, start = 927, end = 986, loop = true };
        public static readonly PoseFrames WalkLeft = new PoseFrames
            { poseId = 142, source = 0, start = 999, end = 1056, loop = true };
        public static readonly PoseFrames WalkBack = new PoseFrames
            { poseId = 143, source = 0, start = 1071, end = 1136, loop = true };

        // —— 刀 AAA ——
        public static readonly PoseFrames BladeA = new PoseFrames
            { poseId = 295, source = 0, start = 5747, end = 5790, loop = false };
        public static readonly PoseFrames BladeAA = new PoseFrames
            { poseId = 296, source = 0, start = 5814, end = 5850, loop = false };
        public static readonly PoseFrames BladeAAA = new PoseFrames
            { poseId = 297, source = 0, start = 5858, end = 5940, loop = false };

        // —— 匕首 AAA（帧取 ATKPose / P0 对齐）——
        public static readonly PoseFrames DaggerA = new PoseFrames
            { poseId = 248, source = 0, start = 8955, end = 8999, loop = false };
        public static readonly PoseFrames DaggerAA = new PoseFrames
            { poseId = 249, source = 0, start = 9024, end = 9061, loop = false };
        public static readonly PoseFrames DaggerAAA = new PoseFrames
            { poseId = 250, source = 0, start = 9070, end = 9109, loop = false };

        // —— 暗器轻（兼容旧白盒）——
        public static readonly PoseFrames HiddenA = new PoseFrames
            { poseId = 200, source = 0, start = 3511, end = 3533, loop = false };

        // —— 受击 ——
        public static readonly PoseFrames HurtFront = new PoseFrames
            { poseId = 91, source = 0, start = 1712, end = 1719, loop = false };
        public static readonly PoseFrames HurtBack = new PoseFrames
            { poseId = 94, source = 0, start = 1765, end = 1772, loop = false };
        public static readonly PoseFrames HurtLeft = new PoseFrames
            { poseId = 93, source = 0, start = 1748, end = 1755, loop = false };
        public static readonly PoseFrames HurtRight = new PoseFrames
            { poseId = 92, source = 0, start = 1731, end = 1738, loop = false };

        public static PoseFrames StanceFor(WeaponFamily family)
        {
            switch (family)
            {
                case WeaponFamily.Dagger: return StanceDagger;
                case WeaponFamily.Blade: return StanceBlade;
                case WeaponFamily.Sword: return StanceSword;
                case WeaponFamily.Spear: return StanceSpear;
                default: return Idle;
            }
        }

        public static PoseFrames LightAttackFor(WeaponFamily family, int comboStep = 0)
        {
            comboStep = Mathf.Clamp(comboStep, 0, 2);
            switch (family)
            {
                case WeaponFamily.Dagger:
                    if (comboStep == 1) return DaggerAA;
                    if (comboStep == 2) return DaggerAAA;
                    return DaggerA;
                case WeaponFamily.Blade:
                    if (comboStep == 1) return BladeAA;
                    if (comboStep == 2) return BladeAAA;
                    return BladeA;
                case WeaponFamily.Hidden:
                    return HiddenA;
                default:
                    return BladeA;
            }
        }

        public static PoseFrames WalkFor(Dir dir)
        {
            switch (dir)
            {
                case Dir.Right: return WalkRight;
                case Dir.Left: return WalkLeft;
                case Dir.Back: return WalkBack;
                default: return WalkForward;
            }
        }

        /// <summary>按局部 MoveX/MoveY 选主方向（阈值内视为 Idle）。</summary>
        public static Dir ResolveDir(float moveX, float moveY, float deadzone = 0.2f)
        {
            if (moveX * moveX + moveY * moveY < deadzone * deadzone)
                return Dir.Idle;
            if (Mathf.Abs(moveY) >= Mathf.Abs(moveX))
                return moveY >= 0f ? Dir.Forward : Dir.Back;
            return moveX >= 0f ? Dir.Right : Dir.Left;
        }

        public static string FindSharedAmb()
        {
            string[] candidates =
            {
                Path.Combine(Application.dataPath, "Art/流星素材/01-美术/模型-角色骨骼皮肤/Common/character.amb"),
                Path.GetFullPath("Assets/Art/流星素材/01-美术/模型-角色骨骼皮肤/Common/character.amb")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                    return candidates[i];
            }
            return null;
        }
    }
}
