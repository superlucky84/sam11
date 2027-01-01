using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sam11.View
{
    /// <summary>해, 하늘, 안개, 화면 보정. 늦은 오후의 따뜻한 빛을 쓴다.</summary>
    public static class Mood
    {
        public static void Set(Light sun, Material sky, Volume volume)
        {
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(33, 62, 0);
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
            Shader.SetGlobalVector("_HazeParams", new Vector4(.0021f, .022f, 130f, .93f));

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
        }
    }
}
