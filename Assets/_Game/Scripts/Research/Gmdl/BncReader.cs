using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Research-only plaintext BNC (Character Bone Export) reader.
    /// </summary>
    public static class BncReader
    {
        public sealed class Skeleton
        {
            public readonly List<Bone> Bones = new List<Bone>();
            public readonly List<Bone> Dummies = new List<Bone>();

            public Bone FindByName(string name)
            {
                for (int i = 0; i < Bones.Count; i++)
                    if (string.Equals(Bones[i].Name, name, StringComparison.OrdinalIgnoreCase))
                        return Bones[i];
                for (int i = 0; i < Dummies.Count; i++)
                    if (string.Equals(Dummies[i].Name, name, StringComparison.OrdinalIgnoreCase))
                        return Dummies[i];
                return null;
            }
        }

        public sealed class Bone
        {
            public string Name;
            public string ParentName;
            public Vector3 Pivot;
            public Quaternion Rotation;
            public bool IsDummy;
            public int Index;
        }

        public static Skeleton Read(string path)
        {
            var skel = new Skeleton();
            Bone cur = null;
            foreach (var raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                if (line.StartsWith("bone ", StringComparison.OrdinalIgnoreCase))
                {
                    cur = new Bone
                    {
                        Name = line.Substring(5).Trim(),
                        IsDummy = false,
                        Index = skel.Bones.Count,
                        Rotation = Quaternion.identity
                    };
                    skel.Bones.Add(cur);
                    continue;
                }

                if (line.StartsWith("Dummey ", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Dummy ", StringComparison.OrdinalIgnoreCase))
                {
                    int sp = line.IndexOf(' ');
                    cur = new Bone
                    {
                        Name = line.Substring(sp + 1).Trim(),
                        IsDummy = true,
                        Index = skel.Dummies.Count,
                        Rotation = Quaternion.identity
                    };
                    skel.Dummies.Add(cur);
                    continue;
                }

                if (cur == null)
                    continue;

                if (line.StartsWith("parent ", StringComparison.OrdinalIgnoreCase))
                {
                    cur.ParentName = line.Substring(7).Trim();
                    if (string.Equals(cur.ParentName, "NULL", StringComparison.OrdinalIgnoreCase))
                        cur.ParentName = null;
                }
                else if (line.StartsWith("pivot ", StringComparison.OrdinalIgnoreCase))
                {
                    var p = SplitFloats(line.Substring(6), 3);
                    cur.Pivot = new Vector3(p[0], p[1], p[2]);
                }
                else if (line.StartsWith("quaternion ", StringComparison.OrdinalIgnoreCase))
                {
                    var q = SplitFloats(line.Substring(11), 4);
                    // Meteor stores w x y z → Unity (-x,-z,-y,w)
                    cur.Rotation = MeteorCoord.ToUnityQuat(q[0], q[1], q[2], q[3]);
                }
            }

            return skel;
        }

        static float[] SplitFloats(string s, int expect)
        {
            var parts = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var r = new float[expect];
            for (int i = 0; i < expect && i < parts.Length; i++)
                r[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            return r;
        }
    }
}
