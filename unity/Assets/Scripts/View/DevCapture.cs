using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>
    /// 개발용. 실행할 때 준 인자대로 화면을 찍고 초당 프레임 수를 잰 뒤 끝낸다.
    /// -shot 저장경로 -view x,z,회전,거리 -select 장수 -density 배율 -size 가로x세로 -seconds 초
    /// </summary>
    public sealed class DevCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (Value("-density") is string density) Battlefield.Density = float.Parse(density);
            if (Value("-size") is string size)
            {
                int[] wh = size.Split('x').Select(int.Parse).ToArray();
                Screen.SetResolution(wh[0], wh[1], FullScreenMode.Windowed);
            }
            if (Value("-shot") != null) DontDestroyOnLoad(new GameObject("DevCapture").AddComponent<DevCapture>().gameObject);
        }

        private static string Value(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private IEnumerator Start()
        {
            yield return null;
            var field = FindFirstObjectByType<Battlefield>();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string shot = Value("-shot");
            string[] views = (Value("-view") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (Value("-select") is string officer) field.SelectByCommander(officer);
            float seconds = float.Parse(Value("-seconds") ?? "3");
            for (int i = 0; i < Mathf.Max(1, views.Length); i++)
            {
                if (views.Length > 0)
                {
                    float[] v = views[i].Split(',').Select(float.Parse).ToArray();
                    field.Rig.Look(new Vector3(v[0], 0, v[1]), v[2], v[3], true);
                }
                yield return new WaitForSecondsRealtime(1.5f);
                var frames = new List<float>();
                float end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    frames.Add(Time.unscaledDeltaTime);
                }
                frames.Sort();
                Debug.Log($"[측정] 시점 {i} 병사 {field.Soldiers} {Screen.width}x{Screen.height} " +
                          $"평균 {frames.Count / frames.Sum():0.0} FPS, 느린 1% {1 / frames[(int)(frames.Count * .99f)]:0.0} FPS");
                ScreenCapture.CaptureScreenshot(views.Length > 1 ? shot.Replace(".png", $"_{i}.png") : shot);
                yield return null;
                yield return new WaitForSecondsRealtime(.5f);
            }
            Application.Quit();
        }
    }
}
