using System;
using System.Collections;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>앱을 켜면 화면 높이의 80%인 창을 가운데에 띄운다 (DC-36).</summary>
    public sealed class WindowStart : MonoBehaviour
    {
        private const float Share = .8f, Shape = 1.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            // 시험에서 크기를 직접 정하면 그대로 둔다.
            if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-size") >= 0) return;
            DontDestroyOnLoad(new GameObject("창").AddComponent<WindowStart>().gameObject);
        }

        private IEnumerator Start()
        {
            DisplayInfo screen = Screen.mainWindowDisplayInfo;
            int height = Mathf.RoundToInt(screen.height * Share), width = Mathf.RoundToInt(Mathf.Min(height * Shape, screen.width * .94f));
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            // 창 크기는 다음 프레임부터 바뀐다.
            for (int i = 0; i < 30 && (Screen.width != width || Screen.height != height); i++) yield return null;
            yield return null;
            RectInt area = screen.workArea;
            yield return Screen.MoveMainWindowTo(screen, new Vector2Int(area.x + (area.width - width) / 2, area.y + (area.height - height) / 2));
            Debug.Log($"[창] 화면 {screen.width}x{screen.height} 쓸 수 있는 곳 {area} 창 {Screen.width}x{Screen.height} 자리 {Screen.mainWindowPosition}");
            Destroy(gameObject);
        }
    }
}
