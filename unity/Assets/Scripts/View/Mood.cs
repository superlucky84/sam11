using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sam11.View
{
    /// <summary>해, 하늘, 안개, 화면 보정. 늦은 오후의 따뜻한 빛을 쓴다.</summary>
    public static class Mood
    {
        /// <summary>햇빛이 나아가는 방향</summary>
        public static readonly Quaternion Sun = Quaternion.Euler(33, 62, 0);

        public static void Set(Light sun, Material sky, Volume volume)
        {
            sun.type = LightType.Directional;
            sun.transform.rotation = Sun;
            sun.color = new Color(1f, .83f, .62f);
            sun.intensity = 3.3f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.fog = false;

            void Linear(string name, float r, float g, float b) => Shader.SetGlobalVector(name, new Vector4(r, g, b, 1));
            Linear("_SkyTop", .165f, .290f, .470f);
            Linear("_SkyHorizon", .640f, .590f, .490f);
            Linear("_SkySun", .900f, .560f, .260f);
            Linear("_AmbientUp", .430f, .520f, .640f);
            Linear("_AmbientSide", .330f, .335f, .330f);
            Linear("_AmbientDown", .160f, .135f, .095f);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = .28f;
            bloom.scatter.value = .62f;
            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = .28f;
            color.contrast.value = 6f;
            color.saturation.value = -6f;
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = .22f;
            vignette.smoothness.value = .5f;
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            Follow(120);
        }

        private const float NearShadow = 260, FarShade = 1500;

        /// <summary>멀리 물러날수록 안개를 옅게 하고 그림자를 멀리까지 드리운다. 나라의 색도 이때 입힌다 (RQ-34).</summary>
        public static void Follow(float distance)
        {
            float far = Mathf.Max(1, distance / 300), wide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 9, far));
            // 성을 들여다보는 거리에서는 보고 있는 성까지 안개가 끼지 않는다.
            float clear = Mathf.InverseLerp(130, 340, distance) * Mathf.InverseLerp(4500, 1800, distance);
            Shader.SetGlobalVector("_HazeParams", new Vector4(.0021f / far * (1 - .72f * wide), .022f / far, Mathf.Lerp(130f * far, distance * 1.05f, clear), .93f));
            Shader.SetGlobalVector("_RealmFade", new Vector4(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(900, 2300, distance)), Mathf.Max(2.5f, distance * .0019f), 0, 0));
            // 멀리서는 그림자를 다시 그리지 않고 미리 계산해 둔 것을 쓴다 (Continent.Shade).
            Shader.SetGlobalFloat("_FarShadeUse", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FarShade * .55f, FarShade, distance)));
            if (RenderSettings.sun != null) RenderSettings.sun.shadows = distance > FarShade ? LightShadows.None : LightShadows.Soft;
            Shadows(Mathf.Max(NearShadow, Mathf.Min(distance, FarShade) * 1.9f));
        }

        /// <summary>설정 파일의 값을 바꾸므로 장면을 닫을 때 되돌린다.</summary>
        public static void Reset() => Shadows(NearShadow);

        private static void Shadows(float reach)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline && Mathf.Abs(pipeline.shadowDistance - reach) > 1) pipeline.shadowDistance = reach;
        }
    }
}
