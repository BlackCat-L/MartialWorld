using UnityEngine;

namespace EdgeGap.Research.Character
{
    /// <summary>
    /// Play-mode / edit-mode preview helper: cycles AnimationClips on a legacy Animation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResearchAnimPreview : MonoBehaviour
    {
        public AnimationClip[] Clips;
        public int ClipIndex;
        public bool PlayOnStart = true;
        public KeyCode NextKey = KeyCode.N;
        public KeyCode PrevKey = KeyCode.B;

        Animation _anim;

        void Awake()
        {
            _anim = GetComponent<Animation>();
            if (_anim == null)
                _anim = gameObject.AddComponent<Animation>();
            _anim.playAutomatically = false;
        }

        void Start()
        {
            if (PlayOnStart)
                PlayCurrent();
        }

        void Update()
        {
            if (Clips == null || Clips.Length == 0) return;
            if (Input.GetKeyDown(NextKey))
            {
                ClipIndex = (ClipIndex + 1) % Clips.Length;
                PlayCurrent();
            }
            else if (Input.GetKeyDown(PrevKey))
            {
                ClipIndex = (ClipIndex - 1 + Clips.Length) % Clips.Length;
                PlayCurrent();
            }
        }

        public void PlayCurrent()
        {
            if (_anim == null || Clips == null || Clips.Length == 0) return;
            ClipIndex = Mathf.Clamp(ClipIndex, 0, Clips.Length - 1);
            var clip = Clips[ClipIndex];
            if (clip == null) return;

            if (_anim.GetClip(clip.name) == null)
                _anim.AddClip(clip, clip.name);
            _anim.wrapMode = clip.wrapMode;
            _anim.Play(clip.name);
            Debug.Log($"[ResearchAnim] {name} → {clip.name} ({ClipIndex + 1}/{Clips.Length})", this);
        }
    }
}
