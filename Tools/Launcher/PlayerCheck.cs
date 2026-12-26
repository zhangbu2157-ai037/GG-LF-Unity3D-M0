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
        for (int i = 0; i < 12; ++i) yield return null;
        yield return new WaitForEndOfFrame();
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
