using System.Collections.Generic;
using UnityEngine;

// 美术可替换映射（占位版，待评审）：卡牌/分类 id -> Resources 图标路径。
// 图标在 Assets/Resources/Art/Placeholder/<cardId>.png（14 张借用旧工程素材，
// 其余由 Tools/Art/gen_card_icons.py 同风格程序化补齐）。推翻美术只换图/改此表。
public static class ArtMap
{
    private static readonly Dictionary<string, Texture2D> Cache =
        new Dictionary<string, Texture2D>();
    private static readonly HashSet<string> Missing = new HashSet<string>();

    // 关闭 Domain Reload 时静态缓存跨 Play 残留，而运行时纹理已被销毁：
    // 每次进入 Play 前清缓存，避免拿到已销毁的 Texture2D。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCacheOnPlay()
    {
        Cache.Clear();
        Missing.Clear();
    }

    // 特殊映射（默认同名）；正式美术入库时在此改指向
    private static readonly Dictionary<string, string> Overrides =
        new Dictionary<string, string>();

    public static Texture2D CardIcon(string cardId)
    {
        return Load(cardId);
    }

    public static Texture2D CategoryIcon(string categoryId)
    {
        return Load("cat_" + categoryId);
    }

    private static Texture2D Load(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Missing.Contains(key)) return null;
        Texture2D tex;
        if (Cache.TryGetValue(key, out tex) && tex != null) return tex;
        Cache.Remove(key); // 缓存纹理已被销毁（二次 Play），重新加载
        string path;
        if (!Overrides.TryGetValue(key, out path))
            path = "Art/Placeholder/" + key;
        tex = Resources.Load<Texture2D>(path);
        if (tex != null) Cache[key] = tex;
        else Missing.Add(key); // 缺图记入 Missing，按键退回纯文字
        return tex;
    }
}
