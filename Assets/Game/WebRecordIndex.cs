using System;
using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;

// Input is the exact value of gg_lawn_saves_v1. Never load scripts, read browser data or interpret run payloads.
public static class WebRecordIndex
{
    public const int TextLimit=262144;

    [Serializable] sealed class Store
    {
        public int version=0;
        public Entry[] saves=null;
    }
    [Serializable] sealed class Entry
    {
        public string id=null, name=null;
        public int lawn=0;
        public Progress progress=null;
        public Runs runs=null;
        public Pending run=null;
    }
    [Serializable] sealed class Progress
    {
        public Scores best=null;
        public Counts wins=null,waves=null,fails=null;
    }
    [Serializable] sealed class Counts
    {
        public int plant=0,human=0,third=0,chaos=0;
        public int[] Values() => new[]{plant,human,third,chaos};
    }
    [Serializable] sealed class Scores
    {
        public long plant=0,human=0,third=0,chaos=0;
        public long[] Values() => new[]{plant,human,third,chaos};
    }
    [Serializable] sealed class Pending
    {
        public string factionId=null,phase=null;
        public int wave=0;
        public int Reached(string key) =>
            factionId==key && (phase=="prep" || phase=="wave") && wave>0 ? wave : 0;
    }
    [Serializable] sealed class Runs
    {
        public Pending plant=null,human=null,third=null,chaos=null;
        public Pending[] Values() => new[]{plant,human,third,chaos};
    }

    public static bool TryRead(string json,out WebHistory[] result,out string reason)
    {
        result=Array.Empty<WebHistory>();
        reason="只接受 Web 版 gg_lawn_saves_v1 的 JSON 内容。";
        if (string.IsNullOrWhiteSpace(json) || json.Length>TextLimit) return false;
        json=json.Trim();
        if (json[0]!='{' || json[json.Length-1]!='}') return false;
        Store store;
        try { store=JsonUtility.FromJson<Store>(json); }
        catch (ArgumentException) { return false; }
        if (store==null || store.version!=1 || store.saves==null) return false;
        if (store.saves.Length<1 || store.saves.Length>256)
        { reason="请提供含 1 至 256 名守备者的档案索引。"; return false; }
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lawns=new HashSet<int>();
        var rows=new List<WebHistory>();
        foreach(var entry in store.saves)
        {
            reason="Web 档案缺少必要字段，记录无效或存在重名。";
            if (entry==null || string.IsNullOrWhiteSpace(entry.id) || !ids.Add(entry.id) ||
                !names.Add(entry.name?.Trim()) || !lawns.Add(entry.lawn) || entry.progress==null) return false;
            var stats=entry.progress;
            if (stats.best==null && stats.wins==null && stats.waves==null && stats.fails==null) return false;
            var info=new WebHistory {
                name=entry.name?.Trim(),lawn=entry.lawn,
                scores=stats.best?.Values() ?? new long[4],
                wins=stats.wins?.Values() ?? new int[4],reached=stats.waves?.Values() ?? new int[4],
                fails=stats.fails?.Values() ?? new int[4],pending=new int[4]
            };
            var live=entry.runs?.Values();
            for(int i=0;i<4;i++)
            {
                string key=ResearchLedger.Protocols[i];
                int wave=live?[i]?.Reached(key) ?? 0;
                info.pending[i]=wave>0 ? wave : (entry.run?.Reached(key) ?? 0);
            }
            if (!info.Valid()) return false;
            rows.Add(info);
        }
        result=rows.ToArray(); reason="";
        return true;
    }
}
