using System;
using UnityEngine;

namespace EdgeGap.Core.Timeline
{
    [Serializable]
    public struct FrameRange
    {
        public int start;
        public int end;

        public int Length => Mathf.Max(0, end - start + 1);

        public bool Contains(int frame) => frame >= start && frame <= end;

        public float ToSeconds(int clipFps)
        {
            int fps = Mathf.Max(1, clipFps);
            return Length / (float)fps;
        }
    }
}
