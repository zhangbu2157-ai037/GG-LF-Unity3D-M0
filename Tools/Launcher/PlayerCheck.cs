using System;
using System.Collections;
using System.IO;
using UnityEngine;

// 只有构建验收命令会启用，正常启动时不会截屏、退出或写入测试数据。
public sealed class PlayerCheck : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void VerifyIfRequested()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-gglf-check") >= 0)
        {
            Application.runInBackground = true;
            new GameObject("Player check").AddComponent<PlayerCheck>();
        }
    }

    private IEnumerator Start()
    {
        double first=Time.realtimeSinceStartupAsDouble;
        for (int i = 0; i < 12; ++i) yield return null;
        yield return new WaitForEndOfFrame();
        double steady=Time.realtimeSinceStartupAsDouble;
        using (var process=System.Diagnostics.Process.GetCurrentProcess())
        {
            var elapsed=(DateTime.UtcNow-process.StartTime.ToUniversalTime()).TotalMilliseconds;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Launcher timing processMs={0:F1} firstMs={1:F1} steadyMs={2:F1} brightness={3} version={4}",
                elapsed,first*1000,steady*1000,DisplayBrightness.Read(),Application.version));
        }
        bool ready = Camera.main != null && GameObject.Find("BoardView3D") == null &&
                     GameObject.Find("FactionLogo_plant") != null &&
                     GameObject.Find("FactionLogo_chaos") != null && GameObject.Find("UIDocument") != null;
        var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        frame.Apply();
        File.WriteAllBytes(Path.Combine(Application.temporaryCachePath, "LawnFragmentsCheck.png"), frame.EncodeToPNG());
        Debug.Log("Launcher check ready=" + ready + " " + Application.temporaryCachePath);
        Application.Quit(ready ? 0 : 1);
    }
}
