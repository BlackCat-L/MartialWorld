using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Research-only BANIM (.amb) reader.
    /// Layout (Meteor FUN_00574460 / FUN_00574190):
    /// BANIM + boneCount + dummyCount + frameCount + fps(int→float)
    /// then per frame: int(-1) + int(frameIndex) + bone0(pos3+quat4) + bone1..N(quat4)
    /// + per dummy: char[5] parentTag + pos3 + quat4  → stride = FrameStride(bones,dummies).
    /// </summary>
    public static class AmbReader
    {
        public const int HeaderBytes = 21;
        public const int FrameHeaderBytes = 8;
        public const int Bone0Bytes = 28;
        public const int BoneQuatBytes = 16;
        public const int DummyBytes = 33; // 5 + 12 + 16

        public sealed class Header
        {
            public int BoneCount;
            public int DummyCount;
            public int FrameCount;
            public float Fps = 30f;
            public int Stride;
        }

        public sealed class Bank
        {
            public Header Info;
            public Frame[] Frames;
            public int BoneCount => Info.BoneCount;
            public int DummyCount => Info.DummyCount;
            public int FrameCount => Info.FrameCount;
            public float Fps => Info.Fps;
        }

        public sealed class Frame
        {
            public Vector3 RootPosition;
            public Quaternion[] BoneRotations;
            public DummyKey[] Dummies;
        }

        public sealed class DummyKey
        {
            public string ParentTag;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        public static int FrameStride(int boneCount, int dummyCount)
        {
            return FrameHeaderBytes
                   + Bone0Bytes
                   + Math.Max(0, boneCount - 1) * BoneQuatBytes
                   + dummyCount * DummyBytes;
        }

        public static Header ReadHeader(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var br = new BinaryReader(fs))
            {
                var magic = Encoding.ASCII.GetString(br.ReadBytes(5));
                if (magic != "BANIM")
                    throw new InvalidDataException("Not a BANIM file: " + path);
                var h = new Header
                {
                    BoneCount = br.ReadInt32(),
                    DummyCount = br.ReadInt32(),
                    FrameCount = br.ReadInt32(),
                    Fps = br.ReadInt32()
                };
                if (h.Fps <= 0) h.Fps = 30f;
                h.Stride = FrameStride(h.BoneCount, h.DummyCount);
                long expected = HeaderBytes + (long)h.FrameCount * h.Stride;
                if (fs.Length < expected)
                    throw new InvalidDataException(
                        $"AMB truncated: {path} size={fs.Length} expected>={expected}");
                return h;
            }
        }

        /// <summary>Load entire bank into memory (fine for p*.amb; avoid for character.amb).</summary>
        public static Bank Read(string path)
        {
            var h = ReadHeader(path);
            return new Bank
            {
                Info = h,
                Frames = ReadFrameRange(path, h, 0, h.FrameCount - 1)
            };
        }

        /// <summary>Inclusive frame slice — streams from disk, no full-file alloc.</summary>
        public static Frame[] ReadFrameRange(string path, int start, int end)
        {
            var h = ReadHeader(path);
            return ReadFrameRange(path, h, start, end);
        }

        public static Frame[] ReadFrameRange(string path, Header h, int start, int end)
        {
            start = Mathf.Clamp(start, 0, h.FrameCount - 1);
            end = Mathf.Clamp(end, start, h.FrameCount - 1);
            int n = end - start + 1;
            var frames = new Frame[n];

            using (var fs = File.OpenRead(path))
            using (var br = new BinaryReader(fs))
            {
                long baseOff = HeaderBytes + (long)start * h.Stride;
                fs.Seek(baseOff, SeekOrigin.Begin);
                for (int i = 0; i < n; i++)
                    frames[i] = ReadOneFrame(br, h.BoneCount, h.DummyCount);
            }

            return frames;
        }

        static Frame ReadOneFrame(BinaryReader br, int boneCount, int dummyCount)
        {
            int sentinel = br.ReadInt32();
            br.ReadInt32(); // frame index
            if (sentinel != -1)
                throw new InvalidDataException("AMB bad sentinel: " + sentinel);

            var frame = new Frame
            {
                BoneRotations = new Quaternion[boneCount],
                Dummies = new DummyKey[dummyCount]
            };

            float px = br.ReadSingle();
            float py = br.ReadSingle();
            float pz = br.ReadSingle();
            // Keep Meteor space; AmbPlayer applies MeteorCoord.ToUnity(+scale).
            frame.RootPosition = new Vector3(px, py, pz);
            frame.BoneRotations[0] = ReadQuat(br);

            for (int b = 1; b < boneCount; b++)
                frame.BoneRotations[b] = ReadQuat(br);

            for (int d = 0; d < dummyCount; d++)
            {
                var tagBytes = br.ReadBytes(5);
                int len = 0;
                while (len < 5 && tagBytes[len] != 0) len++;
                string tag = Encoding.ASCII.GetString(tagBytes, 0, len);
                float dx = br.ReadSingle();
                float dy = br.ReadSingle();
                float dz = br.ReadSingle();
                var dq = ReadQuat(br);
                frame.Dummies[d] = new DummyKey
                {
                    ParentTag = tag,
                    Position = new Vector3(dx, dy, dz),
                    Rotation = dq
                };
            }

            return frame;
        }

        static Quaternion ReadQuat(BinaryReader br)
        {
            // Meteor AMB stores w,x,y,z
            float w = br.ReadSingle();
            float x = br.ReadSingle();
            float y = br.ReadSingle();
            float z = br.ReadSingle();
            return MeteorCoord.ToUnityQuat(w, x, y, z);
        }
    }
}
