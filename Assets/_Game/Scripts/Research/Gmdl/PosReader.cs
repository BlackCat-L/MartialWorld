using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EdgeGap.Research.Gmdl
{
    /// <summary>
    /// Research-only Pose table reader (.pos / character.act Pose blocks).
    /// source 0 = Common/character.amb, source 1 = character p*.amb.
    /// </summary>
    public static class PosReader
    {
        static readonly Regex PoseHeader = new Regex(
            @"^Pose\s+(\d+)",
            RegexOptions.Compiled | RegexOptions.Multiline);

        public sealed class Pose
        {
            public int Id;
            public int Source;
            public int Start;
            public int End;
            public int LoopStart = -1;
            public int LoopEnd = -1;
            public bool Loop => LoopStart >= 0 && LoopEnd >= LoopStart;
        }

        public static List<Pose> Read(string path)
        {
            string text = File.ReadAllText(path);
            var poses = new List<Pose>();
            var matches = PoseHeader.Matches(text);
            for (int i = 0; i < matches.Count; i++)
            {
                int start = matches[i].Index;
                int end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
                string block = text.Substring(start, end - start);
                var pose = new Pose { Id = int.Parse(matches[i].Groups[1].Value, CultureInfo.InvariantCulture) };
                pose.Source = ReadInt(block, "source", 0);
                pose.Start = ReadInt(block, "Start", 0);
                pose.End = ReadInt(block, "End", pose.Start);
                pose.LoopStart = ReadInt(block, "LoopStart", -1);
                pose.LoopEnd = ReadInt(block, "LoopEnd", -1);
                poses.Add(pose);
            }

            return poses;
        }

        static int ReadInt(string block, string key, int fallback)
        {
            var m = Regex.Match(block, key + @"\s+(-?\d+)", RegexOptions.IgnoreCase);
            if (!m.Success) return fallback;
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }
}
