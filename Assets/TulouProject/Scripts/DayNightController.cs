using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tulou
{
    /// <summary>
    /// 全场景共用的昼夜切换控制器。VR 与键鼠都通过同一个 UGUI Button 触发。
    ///
    /// 使用两盏方向光：
    /// - 白天：太阳光 + 暖色环境光；
    /// - 夜晚：月光 + 冷色环境光；
    /// - 过渡使用协程，只在切换的几秒内更新，不产生每帧常驻开销。
    ///
    /// 建议场景使用 Built-in 渲染管线；如使用 URP，环境光和雾仍需在
    /// Lighting 设置中允许，或改用 Volume 方案。
    /// </summary>
    [DisallowMultipleComponent]
    public class DayNightController : MonoBehaviour
    {
        [Header("灯光")]
        [SerializeField] private Light sunLight;

        [Tooltip("可选。用于夜晚的月光方向光。")]
        [SerializeField] private Light moonLight;

        [Header("天空盒（可选）")]
        [SerializeField] private Material daySkybox;
        [SerializeField] private Material nightSkybox;

        [Header("环境光")]
        [SerializeField] private bool controlAmbient = true;
        [SerializeField] private Color dayAmbient = new Color(0.48f, 0.55f, 0.62f, 1.0f);
        [SerializeField] private Color nightAmbient = new Color(0.08f, 0.10f, 0.16f, 1.0f);

        [Header("雾（可选）")]
        [SerializeField] private bool controlFog;
        [SerializeField] private Color dayFog = new Color(0.62f, 0.68f, 0.72f, 1.0f);
        [SerializeField] private Color nightFog = new Color(0.035f, 0.05f, 0.09f, 1.0f);
        [SerializeField, Range(0.0f, 0.05f)] private float dayFogDensity = 0.0035f;
        [SerializeField, Range(0.0f, 0.05f)] private float nightFogDensity = 0.009f;

        [Header("白天参数")]
        [SerializeField] private Color daySunColor = new Color(1.0f, 0.93f, 0.80f, 1.0f);
        [SerializeField, Min(0.0f)] private float daySunIntensity = 1.15f;
        [SerializeField] private Vector3 daySunEuler = new Vector3(48.0f, -32.0f, 0.0f);

        [Header("夜晚参数")]
        [SerializeField] private Color nightSunColor = new Color(0.55f, 0.65f, 0.90f, 1.0f);
        [SerializeField, Min(0.0f)] private float nightSunIntensity = 0.03f;
        [SerializeField] private Color nightMoonColor = new Color(0.62f, 0.73f, 1.0f, 1.0f);
        [SerializeField, Min(0.0f)] private float nightMoonIntensity = 0.32f;
        [SerializeField] private Vector3 nightMoonEuler = new Vector3(52.0f, 148.0f, 0.0f);

        [Header("过渡")]
        [SerializeField, Min(0.1f)] private float transitionDuration = 2.5f;

        public bool IsNight { get; private set; }

        /// <summary>昼夜状态发生变化时触发，参数 true 表示夜晚。</summary>
        public event Action<bool> StateChanged;

        private Coroutine transitionRoutine;

        private void Start()
        {
            ApplyImmediate(false);
        }

        /// <summary>给 UGUI Button 的 onClick 使用。</summary>
        public void Toggle()
        {
            SetNight(!IsNight);
        }

        /// <summary>切换到指定昼夜状态；重复点击会从当前光强重新过渡。</summary>
        public void SetNight(bool night)
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }

            IsNight = night;
            StateChanged?.Invoke(IsNight);
            transitionRoutine = StartCoroutine(TransitionRoutine(night));
        }

        private void ApplyImmediate(bool night)
        {
            IsNight = night;

            if (sunLight != null)
            {
                sunLight.enabled = true;
                sunLight.color = night ? nightSunColor : daySunColor;
                sunLight.intensity = night ? nightSunIntensity : daySunIntensity;
                sunLight.transform.rotation = Quaternion.Euler(night ? nightMoonEuler : daySunEuler);
            }

            if (moonLight != null)
            {
                moonLight.enabled = night;
                moonLight.color = nightMoonColor;
                moonLight.intensity = night ? nightMoonIntensity : 0.0f;
                moonLight.transform.rotation = Quaternion.Euler(nightMoonEuler);
            }

            if (controlAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = night ? nightAmbient : dayAmbient;
            }

            if (controlFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = night ? nightFog : dayFog;
                RenderSettings.fogDensity = night ? nightFogDensity : dayFogDensity;
            }

            ApplySkybox(night);
        }

        private IEnumerator TransitionRoutine(bool night)
        {
            float elapsed = 0.0f;
            float duration = Mathf.Max(0.1f, transitionDuration);

            float startSun = sunLight != null ? sunLight.intensity : 0.0f;
            float targetSun = night ? nightSunIntensity : daySunIntensity;
            float startMoon = moonLight != null ? moonLight.intensity : 0.0f;
            float targetMoon = night && moonLight != null ? nightMoonIntensity : 0.0f;
            Color startAmbient = RenderSettings.ambientLight;
            Color targetAmbient = night ? nightAmbient : dayAmbient;
            Color startFog = RenderSettings.fogColor;
            Color targetFog = night ? nightFog : dayFog;
            float startFogDensity = RenderSettings.fogDensity;
            float targetFogDensity = night ? nightFogDensity : dayFogDensity;

            // 过渡期间两盏灯都开启，避免某一盏突然熄灭。
            if (sunLight != null) sunLight.enabled = true;
            if (moonLight != null) moonLight.enabled = true;

            if (sunLight != null)
            {
                sunLight.color = night ? nightSunColor : daySunColor;
                sunLight.transform.rotation = Quaternion.Euler(night ? nightMoonEuler : daySunEuler);
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(elapsed / duration));

                if (sunLight != null)
                {
                    sunLight.intensity = Mathf.Lerp(startSun, targetSun, t);
                }

                if (moonLight != null)
                {
                    moonLight.intensity = Mathf.Lerp(startMoon, targetMoon, t);
                    moonLight.color = nightMoonColor;
                }

                if (controlAmbient)
                {
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = Color.Lerp(startAmbient, targetAmbient, t);
                }

                if (controlFog)
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    RenderSettings.fogColor = Color.Lerp(startFog, targetFog, t);
                    RenderSettings.fogDensity = Mathf.Lerp(startFogDensity, targetFogDensity, t);
                }

                yield return null;
            }

            IsNight = night;
            if (sunLight != null)
            {
                sunLight.intensity = targetSun;
            }

            if (moonLight != null)
            {
                moonLight.intensity = targetMoon;
                moonLight.enabled = night;
            }

            if (controlAmbient)
            {
                RenderSettings.ambientLight = targetAmbient;
            }

            if (controlFog)
            {
                RenderSettings.fogColor = targetFog;
                RenderSettings.fogDensity = targetFogDensity;
            }

            ApplySkybox(night);
            transitionRoutine = null;
        }

        private void ApplySkybox(bool night)
        {
            Material target = night ? nightSkybox : daySkybox;
            if (target != null)
            {
                RenderSettings.skybox = target;
            }
        }

        private void OnDisable()
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
        }
    }
}
