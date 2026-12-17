using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Research-only reader for Meteor GMDL V1.00 (.gmb).
    /// Private learning use — do not ship redistributable original art.
    /// </summary>
    public static class GmdlReader
    {
        public sealed class Model
        {
            public List<string> Textures = new List<string>();
            public List<ShaderInfo> Shaders = new List<ShaderInfo>();
            /// <summary>Per texture-slot shader → texture index (may be -1).</summary>
            public List<int> TextureMap = new List<int>();
            public List<GmdlObject> Objects = new List<GmdlObject>();
        }

        public sealed class ShaderInfo
        {
            public string Name;
            public byte Flag;
            public string Blend;
            public float Opaque;
        }

        public sealed class GmdlObject
        {
            public string Name;
            public List<Vertex> Vertices = new List<Vertex>();
            public List<Face> Faces = new List<Face>();
        }

        public struct Vertex
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Color32 Color;
            public Vector2 Uv;
        }

        public struct Face
        {
            public int ShaderIndex;
            public int I0, I1, I2;
            public Vector3 Normal;
        }

        public static Model Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            return Read(bytes);
        }

        public static Model Read(byte[] data)
        {
            if (data == null || data.Length < 14)
                throw new InvalidDataException("GMB too small.");

            string magic = Encoding.ASCII.GetString(data, 0, 10);
            if (magic != "GMDL V1.00")
                throw new InvalidDataException("Not GMDL V1.00: " + magic);

            int off = 10;
            int ntex = ReadU32(data, ref off);
            var model = new Model();
            for (int i = 0; i < ntex; i++)
                model.Textures.Add(ReadString(data, ref off));

            int nsh = ReadU32(data, ref off);
            ReadI32(data, ref off); // unk (0 or -1)

            // Shader block: name + flag + blend + opaque.
            // All but the LAST shader also carry an int32 texture index
            // (may be -1). sn01 is nsh=ntex+1; sn02/sn04/sn08… can be +2..+5.
            for (int i = 0; i < nsh; i++)
            {
                var sh = new ShaderInfo
                {
                    Name = ReadString(data, ref off),
                    Flag = data[off++]
                };
                sh.Blend = ReadString(data, ref off);
                sh.Opaque = ReadF32(data, ref off);
                model.Shaders.Add(sh);

                if (i < nsh - 1)
                    model.TextureMap.Add(ReadI32(data, ref off));
            }

            int nobj = ReadU32(data, ref off);
            ReadI32(data, ref off); // pad
            ReadU32(data, ref off); // total verts
            ReadU32(data, ref off); // total faces

            for (int oi = 0; oi < nobj; oi++)
            {
                var obj = new GmdlObject { Name = ReadString(data, ref off) };
                int vc = ReadU32(data, ref off);
                int fc = ReadU32(data, ref off);
                for (int v = 0; v < vc; v++)
                {
                    var vert = new Vertex
                    {
                        Position = ReadVec3(data, ref off),
                        Normal = ReadVec3(data, ref off),
                        Color = new Color32(data[off], data[off + 1], data[off + 2], data[off + 3]),
                        Uv = default
                    };
                    off += 4;
                    vert.Uv = new Vector2(ReadF32(data, ref off), ReadF32(data, ref off));
                    obj.Vertices.Add(vert);
                }

                for (int f = 0; f < fc; f++)
                {
                    obj.Faces.Add(new Face
                    {
                        ShaderIndex = ReadI32(data, ref off),
                        I0 = ReadI32(data, ref off),
                        I1 = ReadI32(data, ref off),
                        I2 = ReadI32(data, ref off),
                        Normal = ReadVec3(data, ref off)
                    });
                }

                model.Objects.Add(obj);
            }

            if (off != data.Length)
                Debug.LogWarning($"[GmdlReader] Trailing bytes: {data.Length - off} (off={off}, size={data.Length})");

            return model;
        }

        /// <summary>
        /// Meteor scene meshes are typically Z-up world space. Convert to Unity Y-up.
        /// </summary>
        public static Vector3 ToUnity(Vector3 meteor, float scale)
        {
            return new Vector3(meteor.x, meteor.z, meteor.y) * scale;
        }

        static string ReadString(byte[] data, ref int off)
        {
            int len = ReadU32(data, ref off);
            if (len < 0 || len > 512 || off + len > data.Length)
                throw new InvalidDataException($"Bad string at {off}, len={len}");
            string s = Encoding.ASCII.GetString(data, off, len);
            off += len;
            return s;
        }

        static int ReadU32(byte[] data, ref int off)
        {
            int v = BitConverter.ToInt32(data, off);
            off += 4;
            return v;
        }

        static int ReadI32(byte[] data, ref int off) => ReadU32(data, ref off);

        static float ReadF32(byte[] data, ref int off)
        {
            float v = BitConverter.ToSingle(data, off);
            off += 4;
            return v;
        }

        static Vector3 ReadVec3(byte[] data, ref int off)
        {
            float x = ReadF32(data, ref off);
            float y = ReadF32(data, ref off);
            float z = ReadF32(data, ref off);
            return new Vector3(x, y, z);
        }
    }
}
