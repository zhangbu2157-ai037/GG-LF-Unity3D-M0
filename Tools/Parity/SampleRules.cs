using System;
using GeneGearSim.Canonical;

// The same orders, opponents and measurements run through the public restore
// path for an earlier player. The switch is never compiled into the game.
internal static class SampleRules
{
#if GG_FIRST_FIELD
    internal const string Version=CampaignRun.FirstFieldRules;
#elif GG_SECOND_FIELD
    internal const string Version=CampaignRun.SecondFieldRules;
#elif GG_THIRD_FIELD
    internal const string Version=CampaignRun.ThirdFieldRules;
#else
    internal const string Version=CampaignRun.FrontierRules;
#endif
    internal static CampaignRun Start(string faction,bool endless,uint seed,Deployment plan)
    {
        var battle=CampaignRun.Start(faction,endless,seed,plan);
#if GG_FIRST_FIELD || GG_SECOND_FIELD || GG_THIRD_FIELD
        battle.rules=Version;
        if (!battle.Restore(faction,endless) || battle.Sim.FieldRules!=Version)
            throw new InvalidOperationException("Could not restore "+Version);
#endif
        return battle;
    }
}
