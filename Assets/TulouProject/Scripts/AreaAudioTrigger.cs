using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Tulou
{
    /// <summary>
    /// 区域环境音触发器。
    ///
    /// 场景中有多个区域时（天井、祖堂），用 priority 处理重叠：
    /// 玩家同时位于天井 Sphere 和祖堂 Box 内时，priority 更高的祖堂音效生效，
    /// 离开祖堂后自动恢复天井环境音。整个过程只依赖 OnTriggerEnter/Exit，
    /// 不做任何每帧距离检测。
    ///
    /// 挂载：区域空物体，需有：
    /// - Collider（Is Trigger = true）
    /// - AudioSource（Play On Awake = false, Loop = true, Spatial Blend = 0）
    /// - 本脚本
    ///
    /// 玩家的 PlayerPresence 子物体提供 kinematic Rigidbody + trigger，
    /// 保证 CharacterController 移动时也能稳定触发。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    public class AreaAudioTrigger : MonoBehaviour
    {
        private static readonly List<AreaAudioTrigger> ActiveZones =
            new List<AreaAudioTrigger>(8);

        [Header("音频")]
        [Tooltip("区域环境音；也可直接在 AudioSource.clip 中指定。")]
        [SerializeField] private AudioClip clip;

        [Tooltip("播放音量。")]
        [SerializeField, Range(0.0f, 1.0f)] private float volume = 0.55f;

        [Header("区域")]
        [Tooltip("数值越大优先级越高。祖堂建议 10，天井建议 0。")]
        [SerializeField] private int priority = 0;

        [Header("淡入淡出")]
        [SerializeField, Min(0.0f)] private float fadeIn = 1.2f;
        [SerializeField, Min(0.0f)] private float fadeOut = 0.8f;

        private AudioSource source;
        private bool playerInside;
        private Coroutine fadeRoutine;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0.0f;
            source.volume = 0.0f;
            source.Stop();

            if (clip != null)
            {
                source.clip = clip;
            }

            if (source.clip == null)
            {
                Debug.LogWarning("[AreaAudioTrigger] 区域没有设置 AudioClip，将不会发声。", this);
            }

            Collider zoneCollider = GetComponent<Collider>();
            if (zoneCollider == null)
            {
                Debug.LogError("[AreaAudioTrigger] 区域物体缺少 Collider。", this);
                enabled = false;
                return;
            }

            zoneCollider.isTrigger = true;
        }

        private void OnEnable()
        {
            if (!ActiveZones.Contains(this))
            {
                ActiveZones.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveZones.Remove(this);
            playerInside = false;
            StopFade();

            if (source != null)
            {
                source.Stop();
                source.volume = 0.0f;
            }

            RefreshZones();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other) || playerInside)
            {
                return;
            }

            playerInside = true;
            RefreshZones();
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            playerInside = false;
            RefreshZones();
        }

        private static bool IsPlayer(Collider other)
        {
            // 只认 PlayerPresence，避免 CharacterController 或其他碰撞体误触发。
            return other != null && other.GetComponentInParent<PlayerPresence>() != null;
        }

        /// <summary>在所有区域中选出当前“应该发声”的唯一区域。</summary>
        private static void RefreshZones()
        {
            // 清理已销毁对象，正常运行时这个循环几乎为空。
            for (int i = ActiveZones.Count - 1; i >= 0; i--)
            {
                if (ActiveZones[i] == null)
                {
                    ActiveZones.RemoveAt(i);
                }
            }

            AreaAudioTrigger best = null;
            int bestPriority = int.MinValue;

            foreach (AreaAudioTrigger zone in ActiveZones)
            {
                if (zone.playerInside &&
                    zone.source != null &&
                    zone.source.clip != null &&
                    zone.priority > bestPriority)
                {
                    best = zone;
                    bestPriority = zone.priority;
                }
            }

            foreach (AreaAudioTrigger zone in ActiveZones)
            {
                if (zone == best)
                {
                    zone.PlayZone();
                }
                else
                {
                    zone.StopZone();
                }
            }
        }

        private void PlayZone()
        {
            if (source == null || source.clip == null)
            {
                return;
            }

            if (!source.isPlaying)
            {
                source.volume = 0.0f;
                source.Play();
            }

            StartFade(volume, fadeIn, false);
        }

        private void StopZone()
        {
            if (source == null || !source.isPlaying)
            {
                return;
            }

            StartFade(0.0f, fadeOut, true);
        }

        private void StartFade(float target, float duration, bool stopAtEnd)
        {
            StopFade();

            if (duration <= 0.01f)
            {
                source.volume = target;
                if (stopAtEnd)
                {
                    source.Stop();
                    source.volume = 0.0f;
                }
                return;
            }

            fadeRoutine = StartCoroutine(FadeRoutine(target, duration, stopAtEnd));
        }

        private IEnumerator FadeRoutine(float target, float duration, bool stopAtEnd)
        {
            float start = source.volume;
            float elapsed = 0.0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                source.volume = Mathf.Lerp(start, target, t);
                yield return null;
            }

            source.volume = target;
            if (stopAtEnd)
            {
                source.Stop();
                source.volume = 0.0f;
            }

            fadeRoutine = null;
        }

        private void StopFade()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }
        }
    }
}
