using System.Collections.Generic;
using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 猪圈里的猪：让 Pig_01/02/03 在各自猪圈范围内一直活动。
    /// 状态机：走走停停 → 低头吃食 → 甩尾，循环往复。
    /// 腿部绕自身 Z 轴前后摆动，头部绕 Z 轴低头。
    ///
    /// 挂载：场景里一个常驻物体（场景生成器会自动加在模型下面）。
    /// </summary>
    [DisallowMultipleComponent]
    public class PenPigMotion : MonoBehaviour
    {
        [Header("活动参数")]
        [Tooltip("走路速度（米/秒）。")]
        [SerializeField, Min(0.05f)] private float walkSpeed = 0.32f;

        [Tooltip("每头猪离出生点最远走多远（米），保证不走出猪圈。")]
        [SerializeField, Min(0.2f)] private float wanderRadius = 0.85f;

        [Tooltip("一次走路的时长范围（秒）。")]
        [SerializeField] private Vector2 walkDuration = new Vector2(2.5f, 5.0f);

        [Tooltip("一次吃食的时长范围（秒）。")]
        [SerializeField] private Vector2 eatDuration = new Vector2(2.5f, 5.0f);

        [Tooltip("腿的摆动幅度（度）。")]
        [SerializeField, Range(0f, 40f)] private float legSwing = 22f;

        private class PigState
        {
            public Transform root;
            public Vector3 home;
            public Transform head;
            public readonly List<Transform> legs = new List<Transform>();
            public Transform tail;
            public Vector3 target;
            public float timer;
            public float phase;
            public bool eating;
            public float eatBlend;
        }

        private readonly List<PigState> pigs = new List<PigState>();

        private void Awake()
        {
            Transform searchRoot = transform.parent != null ? transform.parent : transform;
            Transform[] all = searchRoot.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("Pig_") || t.childCount == 0)
                {
                    continue;
                }
                if (t.name.Length > 6 && (t.name.Contains("Leg") || t.name.Contains("Body")))
                {
                    continue;
                }
                if (!t.name.StartsWith("Pig_") || !char.IsDigit(t.name[4]))
                {
                    continue;
                }
                pigs.Add(CreateState(t));
            }

            if (pigs.Count == 0)
            {
                Debug.LogWarning("[Tulou] 没找到 Pig_01/02/03 节点，猪不会动。", this);
            }
        }

        private PigState CreateState(Transform root)
        {
            PigState pig = new PigState
            {
                root = root,
                home = root.position,
                target = root.position,
                timer = Random.Range(0.5f, 2.0f),
            };

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root)
                {
                    continue;
                }
                if (child.name.Contains("Head"))
                {
                    pig.head = child;
                }
                else if (child.name.Contains("Tail"))
                {
                    pig.tail = child;
                }
                else if (child.name.Contains("Leg"))
                {
                    pig.legs.Add(child);
                }
            }
            return pig;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (PigState pig in pigs)
            {
                if (pig.root == null)
                {
                    continue;
                }

                pig.timer -= dt;
                if (pig.timer <= 0f)
                {
                    StartNextAction(pig);
                }

                if (pig.eating)
                {
                    DoEat(pig, dt);
                }
                else
                {
                    DoWalk(pig, dt);
                }

                // 尾巴一直甩
                if (pig.tail != null)
                {
                    pig.tail.localRotation = Quaternion.Euler(0f, 0f,
                        Mathf.Sin(Time.time * 6f + pig.phase) * 22f);
                }
            }
        }

        private void StartNextAction(PigState pig)
        {
            pig.eating = !pig.eating ? Random.value < 0.4f : false;
            if (pig.eating)
            {
                pig.timer = Random.Range(eatDuration.x, eatDuration.y);
                return;
            }

            pig.timer = Random.Range(walkDuration.x, walkDuration.y);
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 t = pig.home + new Vector3(offset.x, 0f, offset.y);
            t.y = pig.home.y;
            pig.target = t;
        }

        private void DoWalk(PigState pig, float dt)
        {
            pig.eatBlend = Mathf.MoveTowards(pig.eatBlend, 0f, dt * 3f);

            Vector3 flat = pig.target - pig.root.position;
            flat.y = 0f;
            float distance = flat.magnitude;

            if (distance > 0.08f)
            {
                Vector3 dir = flat / distance;
                pig.root.position = Vector3.MoveTowards(
                    pig.root.position, pig.target, walkSpeed * dt);

                // 猪的模型朝 +X，转到移动方向
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up)
                                  * Quaternion.Euler(0f, -90f, 0f);
                pig.root.rotation = Quaternion.Slerp(pig.root.rotation, look, dt * 4f);
                pig.phase += dt * 7f;
            }
            else
            {
                pig.phase += dt * 1.2f;
            }

            float swing = Mathf.Sin(pig.phase) * legSwing * (1f - pig.eatBlend);
            for (int i = 0; i < pig.legs.Count; i++)
            {
                float sign = (i % 2 == 0) ? 1f : -1f;
                pig.legs[i].localRotation = Quaternion.Euler(0f, 0f, swing * sign);
            }

            if (pig.head != null)
            {
                pig.head.localRotation = Quaternion.Euler(0f, 0f, 4f * pig.eatBlend);
            }
        }

        private void DoEat(PigState pig, float dt)
        {
            pig.eatBlend = Mathf.MoveTowards(pig.eatBlend, 1f, dt * 3f);

            for (int i = 0; i < pig.legs.Count; i++)
            {
                pig.legs[i].localRotation = Quaternion.Lerp(
                    pig.legs[i].localRotation, Quaternion.identity, dt * 6f);
            }

            if (pig.head != null)
            {
                float chew = Mathf.Sin(Time.time * 5f) * 3f;
                pig.head.localRotation = Quaternion.Euler(0f, 0f, -34f * pig.eatBlend + chew);
            }
        }
    }
}
