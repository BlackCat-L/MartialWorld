using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Research-only plaintext SKC (Character Skin Export) reader.
    /// </summary>
    public static class SkcReader
    {
        static readonly Regex VertRegex = new Regex(
            @"^v\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+vt\s+([-\d.]+)\s+([-\d.]+)\s+Bones\s+(\d+)\s+(.*)$",
            RegexOptions.Compiled);

        public const int MaxBoneWeights = 4;

        public sealed class Model
        {
            public List<Skin> Skins = new List<Skin>();
        }

        public sealed class Skin
        {
            public string Name;
            public List<MaterialInfo> Materials = new List<MaterialInfo>();
            public List<Vertex> Vertices = new List<Vertex>();
            public List<Triangle> Triangles = new List<Triangle>();
        }

        public sealed class MaterialInfo
        {
            public string Texture;
            public float Opacity = 1f;
            public string Option = "NONE";
            public bool TwoSide;
        }

        public struct Vertex
        {
            public Vector3 Position;
            public Vector2 Uv;
            public SkinWeight Weight;
        }

        public struct SkinWeight
        {
            public int Count;
            public int I0, I1, I2, I3;
            public float W0, W1, W2, W3;
        }

        public struct Triangle
        {
            public int MaterialIndex;
            public int I0, I1, I2;
        }

        public static Model Read(string path)
        {
            var lines = File.ReadAllLines(path);
            var model = new Model();
            Skin skin = null;
            string mode = null;
            MaterialInfo mat = null;

            for (int li = 0; li < lines.Length; li++)
            {
                string raw = lines[li];
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                if (line.StartsWith("Static Skin ", StringComparison.Ordinal))
                {
                    skin = new Skin { Name = line.Substring("Static Skin ".Length).Trim() };
                    model.Skins.Add(skin);
                    mode = null;
                    mat = null;
                    continue;
                }

                if (skin == null)
                    continue;

                if (line == "Material")
                {
                    mat = new MaterialInfo();
                    skin.Materials.Add(mat);
                    mode = "mat";
                    continue;
                }

                if (line.StartsWith("Vertices:", StringComparison.Ordinal))
                {
                    mode = "v";
                    mat = null;
                    continue;
                }

                if (line.StartsWith("Triangles:", StringComparison.Ordinal))
                {
                    mode = "f";
                    continue;
                }

                if (mode == "mat" && mat != null)
                {
                    if (line.StartsWith("Texture", StringComparison.Ordinal))
                        mat.Texture = line.Substring(7).Trim();
                    else if (line.StartsWith("Opacity", StringComparison.Ordinal))
                        mat.Opacity = ParseFloat(line.Substring(7));
                    else if (line.StartsWith("Option", StringComparison.Ordinal))
                        mat.Option = line.Substring(6).Trim();
                    else if (line.StartsWith("TwoSide", StringComparison.Ordinal))
                        mat.TwoSide = line.IndexOf("TRUE", StringComparison.OrdinalIgnoreCase) >= 0;
                    continue;
                }

                if (mode == "v" && line.StartsWith("v ", StringComparison.Ordinal))
                {
                    var m = VertRegex.Match(line);
                    if (!m.Success)
                        continue;
                    skin.Vertices.Add(new Vertex
                    {
                        Position = new Vector3(
                            ParseFloat(m.Groups[1].Value),
                            ParseFloat(m.Groups[2].Value),
                            ParseFloat(m.Groups[3].Value)),
                        Uv = new Vector2(
                            ParseFloat(m.Groups[4].Value),
                            ParseFloat(m.Groups[5].Value)),
                        Weight = ParseWeights(int.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture),
                            m.Groups[7].Value)
                    });
                    continue;
                }

                if (mode == "f" && line.StartsWith("f ", StringComparison.Ordinal))
                {
                    // f 3 matIdx i0 i1 i2
                    var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 6) continue;
                    skin.Triangles.Add(new Triangle
                    {
                        MaterialIndex = int.Parse(p[2], CultureInfo.InvariantCulture),
                        I0 = int.Parse(p[3], CultureInfo.InvariantCulture),
                        I1 = int.Parse(p[4], CultureInfo.InvariantCulture),
                        I2 = int.Parse(p[5], CultureInfo.InvariantCulture)
                    });
                }
            }

            return model;
        }

        public static Vector3 ToUnity(Vector3 meteor, float scale)
        {
            return MeteorCoord.ToUnity(meteor, scale);
        }

        static SkinWeight ParseWeights(int count, string rest)
        {
            var parts = rest.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var bw = new SkinWeight();
            int pairs = Mathf.Min(count, MaxBoneWeights);
            float sum = 0f;
            for (int i = 0; i < pairs; i++)
            {
                int idx = int.Parse(parts[i * 2], CultureInfo.InvariantCulture);
                float w = ParseFloat(parts[i * 2 + 1]);
                sum += w;
                switch (i)
                {
                    case 0: bw.I0 = idx; bw.W0 = w; break;
                    case 1: bw.I1 = idx; bw.W1 = w; break;
                    case 2: bw.I2 = idx; bw.W2 = w; break;
                    case 3: bw.I3 = idx; bw.W3 = w; break;
                }
            }

            bw.Count = pairs;
            if (sum > 1e-6f && Mathf.Abs(sum - 1f) > 1e-3f)
            {
                bw.W0 /= sum; bw.W1 /= sum; bw.W2 /= sum; bw.W3 /= sum;
            }

            if (bw.Count == 0)
            {
                bw.Count = 1;
                bw.I0 = 0;
                bw.W0 = 1f;
            }

            return bw;
        }

        static float ParseFloat(string s)
        {
            return float.Parse(s.Trim(), CultureInfo.InvariantCulture);
        }
    }
}
