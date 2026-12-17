using System;
using System.IO;
using EdgeGap.Research.Gmdl;
using UnityEngine;

namespace EdgeGap.Research.Character
{
    /// <summary>
    /// Streams BANIM onto BNC bones using meteor_for_unity coord (YZ swap + wxyz quat).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResearchAmbPlayer : MonoBehaviour
    {
        public string AmbPath;
        public float Scale = 0.05f;
        public int StartFrame = 1;
        public int EndFrame = 65;
        public bool Loop = true;
        public float Fps = 30f;
        public bool PlayOnStart = true;
        /// <summary>
        /// 为 true 时只锁根骨高度（Y），保留动画 XZ 侧移/后退偏移。
        /// </summary>
        public bool LockRootPosition = false;

        [Tooltip("LockRoot 时把动画水平根位移放大（AMB 单位×Scale 后侧移往往只有几厘米）")]
        [Range(1f, 20f)]
        public float RootPlanarAmplify = 10f;

        [SerializeField] Transform[] bones;
        [SerializeField] Transform[] dummies;
        [SerializeField] Vector3[] bindPivotsMeteor;

        AmbReader.Header _header;
        AmbReader.Frame[] _frames;
        float _time;
        bool _ready;
        Vector3 _lockedRootLocalPos;
        bool _hasLockedRoot;
        bool _finishedRaised;

        public bool IsPlaying => _ready;
        public bool IsFinishedNonLoop => _ready && !Loop && _time >= (_frames.Length / Mathf.Max(1f, Fps)) - 1e-3f;

        public event Action OnClipFinished;

        public void Setup(Transform[] boneList, Transform[] dummyList, Vector3[] bindPivots,
            string ambPath, float scale, int start, int end, bool loop)
        {
            bones = boneList;
            dummies = dummyList;
            bindPivotsMeteor = bindPivots;
            AmbPath = ambPath;
            Scale = scale;
            StartFrame = start;
            EndFrame = end;
            Loop = loop;
        }

        void Start()
        {
            if (PlayOnStart) LoadAndPlay();
        }

        /// <summary>切换到一段 AMB 帧区间并立即播放。</summary>
        public void PlayClip(string ambPath, int start, int end, bool loop)
        {
            if (!string.IsNullOrEmpty(ambPath))
                AmbPath = ambPath;
            StartFrame = start;
            EndFrame = end;
            Loop = loop;
            LoadAndPlay();
        }

        public void LoadAndPlay()
        {
            _ready = false;
            _finishedRaised = false;
            if (bones == null || bones.Length == 0 || bones[0] == null)
            {
                var smr = GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null && smr.bones != null && smr.bones.Length > 0)
                    bones = smr.bones;
            }

            if (bones == null || bones.Length == 0 || bones[0] == null)
            {
                Debug.LogWarning("[ResearchAmbPlayer] No bones", this);
                return;
            }

            if (string.IsNullOrEmpty(AmbPath) || !File.Exists(AmbPath))
            {
                Debug.LogWarning("[ResearchAmbPlayer] Missing amb: " + AmbPath, this);
                return;
            }

            try
            {
                _header = AmbReader.ReadHeader(AmbPath);
                Fps = _header.Fps > 0 ? _header.Fps : 30f;
                StartFrame = Mathf.Clamp(StartFrame, 0, _header.FrameCount - 1);
                int end = Mathf.Clamp(EndFrame, StartFrame, _header.FrameCount - 1);
                EndFrame = end;
                _frames = AmbReader.ReadFrameRange(AmbPath, _header, StartFrame, end);
                _time = 0f;
                _ready = _frames != null && _frames.Length > 0;
                if (LockRootPosition && bones[0] != null && !_hasLockedRoot)
                {
                    _lockedRootLocalPos = bones[0].localPosition;
                    _hasLockedRoot = true;
                }
                if (_ready) ApplyFrame(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ResearchAmbPlayer] " + ex.Message, this);
            }
        }

        void Update()
        {
            if (!_ready || _frames == null || _frames.Length == 0) return;
            _time += Time.deltaTime;
            float dur = _frames.Length / Fps;
            if (dur <= 1e-5f) return;

            if (!Loop && _time >= dur)
            {
                ApplyFrame(_frames.Length - 1);
                if (!_finishedRaised)
                {
                    _finishedRaised = true;
                    OnClipFinished?.Invoke();
                }
                return;
            }

            float t = Loop ? Mathf.Repeat(_time, dur) : Mathf.Clamp(_time, 0f, dur - 1e-4f);
            float fi = t * Fps;
            int i0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, _frames.Length - 1);
            int i1 = Mathf.Min(i0 + 1, _frames.Length - 1);
            ApplyBlend(i0, i1, fi - i0);
        }

        void ApplyFrame(int i) => ApplyBlend(i, i, 0f);

        void ApplyBlend(int i0, int i1, float a)
        {
            var f0 = _frames[i0];
            var f1 = _frames[i1];
            int boneCount = Mathf.Min(bones.Length, _header.BoneCount, f0.BoneRotations.Length);

            for (int b = 0; b < boneCount; b++)
            {
                if (bones[b] == null) continue;
                bones[b].localRotation = Quaternion.Slerp(f0.BoneRotations[b], f1.BoneRotations[b], a);

                if (b == 0)
                {
                    Vector3 animPos = Vector3.Lerp(
                        MeteorCoord.ToUnity(f0.RootPosition, Scale),
                        MeteorCoord.ToUnity(f1.RootPosition, Scale), a);
                    if (LockRootPosition && _hasLockedRoot)
                    {
                        // 锁高度；水平位移相对绑定点放大，左右/后退才看得清
                        Vector3 planar = new Vector3(
                            animPos.x - _lockedRootLocalPos.x,
                            0f,
                            animPos.z - _lockedRootLocalPos.z);
                        float amp = Mathf.Max(1f, RootPlanarAmplify);
                        animPos = _lockedRootLocalPos + planar * amp;
                        animPos.y = _lockedRootLocalPos.y;
                    }
                    bones[b].localPosition = animPos;
                }
                else if (bindPivotsMeteor != null && b < bindPivotsMeteor.Length)
                {
                    bones[b].localPosition = MeteorCoord.ToUnity(bindPivotsMeteor[b], Scale);
                }
            }

            if (dummies == null) return;
            int dummyCount = Mathf.Min(dummies.Length, _header.DummyCount, f0.Dummies.Length);
            for (int d = 0; d < dummyCount; d++)
            {
                if (dummies[d] == null) continue;
                dummies[d].localRotation = Quaternion.Slerp(f0.Dummies[d].Rotation, f1.Dummies[d].Rotation, a);
                dummies[d].localPosition = Vector3.Lerp(
                    MeteorCoord.ToUnity(f0.Dummies[d].Position, Scale),
                    MeteorCoord.ToUnity(f1.Dummies[d].Position, Scale), a);
            }
        }
    }
}
