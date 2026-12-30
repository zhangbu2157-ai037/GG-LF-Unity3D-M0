using System;
using System.Collections.Generic;
using UnityEngine;

// All card, category and assistant portraits share the Blender contact sheet.
#if UNITY_6000_7_OR_NEWER
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
public static class ArtMap
{
    static Texture2D atlas;
    static readonly Dictionary<string,Sprite> Cache=new Dictionary<string,Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void NewSession()
    {
        Cache.Clear();
        atlas=null;
    }

    public static Sprite CardIcon(string cardId) => Load(cardId);
    public static Sprite CategoryIcon(string categoryId) => Load("cat_"+categoryId);
    public static Sprite Assistant => Load("adjutant");

    static Sprite Load(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Cache.TryGetValue(key,out var icon) && icon) return icon;
        int i=Array.IndexOf(CardInsignia.Keys,key);
        if (i<0) return null;
        if (!atlas) atlas=Resources.Load<Texture2D>("Art/DeckAtlas");
        if (!atlas) return null;
        int w=atlas.width/CardInsignia.Columns, h=atlas.height/CardInsignia.Rows;
        var rect=new Rect((i%CardInsignia.Columns)*w,atlas.height-(i/CardInsignia.Columns+1)*h,w,h);
        icon=Sprite.Create(atlas,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        icon.name=key;
        Cache[key]=icon;
        return icon;
    }
}
