using System.Collections.Generic;
using UnityEngine;

// 美术可替换映射（占位版，待评审）：卡牌/分类 id -> Resources 图标路径。
// 图标在 Assets/Resources/Art/Placeholder/<cardId>.png（14 张借用旧工程素材，
// 其余由 Tools/Art/gen_card_icons.py 同风格程序化补齐）。推翻美术只换图/改此表。
public static class ArtMap
{
    private static readonly Dictionary<string, Texture2D> Cache =
        new Dictionary<string, Texture2D>();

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
        Texture2D tex;
        if (Cache.TryGetValue(key, out tex)) return tex;
        string path;
        if (!Overrides.TryGetValue(key, out path))
            path = "Art/Placeholder/" + key;
        tex = Resources.Load<Texture2D>(path);
        Cache[key] = tex; // 缺图缓存 null，按键退回纯文字
        return tex;
    }
}
