using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 玩家存在标记 + 触发检测体。
    ///
    /// 为什么不用 CharacterController 直接触发 OnTriggerEnter？
    /// CharacterController 本身不是 Rigidbody，部分 Unity 版本/运动方式下
    /// 区域 Trigger 不稳定。本组件在玩家根节点下提供一个
    /// kinematic Rigidbody + trigger SphereCollider，移动时由物理系统稳定
    /// 产生 OnTriggerEnter / OnTriggerExit，不进行任何每帧距离检测。
    ///
    /// 挂载：任一套玩家根节点的子物体 "PlayerPresence"，LocalPosition = (0,0,0)。
    /// CharacterController 仍留在根节点负责防穿墙。
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class PlayerPresence : MonoBehaviour
    {
        [Tooltip("触发球的半径，只用于区域检测，不参与角色碰撞。")]
        [SerializeField, Min(0.1f)] private float triggerRadius = 0.35f;

        [Tooltip("触发球中心相对玩家根节点的高度。一般取胸口高度。")]
        [SerializeField] private float triggerCenterHeight = 1.0f;

        private void Awake()
        {
            SphereCollider sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = triggerRadius;
            sphere.center = new Vector3(0.0f, triggerCenterHeight, 0.0f);

            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }
    }
}
