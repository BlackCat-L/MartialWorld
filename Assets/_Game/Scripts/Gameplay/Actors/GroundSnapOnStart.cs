using UnityEngine;

namespace EdgeGap.Gameplay.Actors
{
    /// <summary>
    /// 开局贴地。优先「di」地面顶面，避免站到背景高墙顶或钻进地网。
    /// </summary>
    public sealed class GroundSnapOnStart : MonoBehaviour
    {
        [SerializeField] float rayStartHeight = 40f;
        [SerializeField] float skin = 0.08f;
        [SerializeField] float minNormalY = 0.55f;
        [SerializeField] float streetMaxY = 8f;
        [SerializeField] LayerMask mask = ~0;

        void Start()
        {
            Snap();
        }

        public void Snap()
        {
            // 1) 优先 WalkableFloor 盒顶面（专门给 CharacterController 站的）
            var floor = GameObject.Find("WalkableFloor");
            if (floor != null)
            {
                var box = floor.GetComponent<BoxCollider>();
                if (box != null)
                {
                    ApplyY(box.bounds.max.y);
                    return;
                }
            }

            // 2) 有 di 用其 bounds 顶面
            var di = GameObject.Find("di");
            if (di != null)
            {
                var rend = di.GetComponent<Renderer>();
                if (rend != null)
                {
                    ApplyY(rend.bounds.max.y);
                    return;
                }
            }

            // 2) 射线：只认低空街面
            Vector3 origin = transform.position + Vector3.up * rayStartHeight;
            var hits = Physics.RaycastAll(origin, Vector3.down, rayStartHeight + 80f, mask,
                QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return;

            float bestY = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider != null && hit.collider.transform.IsChildOf(transform))
                    continue;
                if (hit.normal.y < minNormalY)
                    continue;
                if (hit.point.y > streetMaxY)
                    continue;
                if (hit.point.y >= bestY)
                    continue;
                bestY = hit.point.y;
                found = true;
            }

            if (found)
                ApplyY(bestY);
        }

        void ApplyY(float groundY)
        {
            var cc = GetComponent<CharacterController>();
            float bottomWorld = 0f;
            if (cc != null)
            {
                // CC 尺寸是本地值，世界底部要乘 lossyScale
                float sy = Mathf.Abs(transform.lossyScale.y);
                float bottomLocal = cc.center.y - cc.height * 0.5f + cc.skinWidth;
                bottomWorld = bottomLocal * sy;
            }

            Vector3 p = transform.position;
            // 多抬一点，避免第一帧 CharacterController 已经穿进地面后 isGrounded=false 直坠
            p.y = groundY - bottomWorld + skin + 0.12f;
            transform.position = p;

            if (cc != null)
            {
                cc.enabled = false;
                cc.enabled = true;
            }
        }
    }
}
