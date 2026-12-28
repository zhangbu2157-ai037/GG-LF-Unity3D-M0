using UnityEngine;

namespace GeneGearView
{
    // Per-model tuning, evaluated once on binding. Attack and impact affect separate layers.
    internal readonly struct UnitMotion
    {
        public readonly float IdleRate, Sway, Spin, AttackSpeed, Force, Flinch, Gait;

        UnitMotion(float seconds, float sway, float spin, float attackSpeed, float force, float flinch, float gait = 1f)
        {
            IdleRate = 2f * Mathf.PI / seconds;
            Sway = sway;
            Spin = spin;
            AttackSpeed = attackSpeed;
            Force = force;
            Flinch = flinch;
            Gait = gait;
        }

        public static UnitMotion For(string id)
        {
            switch (id)
            {
                //                         period, sway, spin, speed, force, hit, stride
                case "sym_amp":          return new(6.2f, .32f, 0,    .82f, .58f, .61f);
                case "sym_converter":    return new(7.3f, .14f, .16f, .88f, .62f, .56f);
                case "sym_core":         return new(8.4f, .10f, 0,    .68f, .40f, .35f);
                case "sym_rooter":       return new(6.8f, .25f, 0,    .84f, .55f, .52f);
                case "sprout":           return new(5.4f, .42f, 0,   1.00f,1.00f, .88f);
                case "devourer":         return new(6.6f, .29f, 0,   1.16f,1.08f, .75f);
                case "wood_wall":        return new(8.0f, .15f, 0,    .70f, .36f, .32f);
                case "weaver":           return new(6.0f, .26f, .28f, .85f, .55f, .72f);
                case "multi_shooter":    return new(6.4f, .19f, 0,   1.00f,1.00f, .69f);
                case "spore_reclaimer":  return new(5.6f, .34f, 0,    .94f, .75f, .77f, .89f);

                case "ark_oil":          return new(7.2f, .24f, 0,    .86f, .50f, .38f);
                case "ark_accel":        return new(6.2f, .18f, .19f, .93f, .62f, .52f);
                case "ark_amp":          return new(6.9f, .13f, .32f, .90f, .51f, .47f);
                case "ark_guard":        return new(7.4f, .11f, .21f, .79f, .56f, .37f);
                case "ark_infantry":     return new(4.8f, .45f, 0,   1.00f,1.00f, .91f,1.08f);
                case "ark_wall":         return new(9.0f, .04f, 0,    .72f, .26f, .30f);
                case "ark_sniper":       return new(6.1f, .18f, 0,    .76f,1.23f, .67f, .92f);
                case "ark_rad":          return new(5.8f, .22f, .26f, .71f, .80f, .65f, .85f);
                case "ark_shieldman":    return new(6.7f, .24f, 0,    .80f,1.17f, .47f, .80f);
                case "arc_scatterer":    return new(5.2f, .36f, 0,   1.14f, .87f, .81f,1.02f);

                case "space_accumulator":return new(7.6f, .21f, .23f, .80f, .68f, .56f);
                case "protocol_tower":   return new(7.0f, .12f, .20f,1.00f, .43f, .39f);
                case "curvature_amp":    return new(6.4f, .17f, .22f, .95f, .55f, .50f);
                case "gravity_controller": return new(8.2f,.14f, .16f, .91f, .38f, .36f);
                case "observer":         return new(5.9f, .32f, .34f,1.00f,1.00f, .90f);
                case "gravity_well":     return new(7.9f, .25f, .18f, .72f,1.09f, .61f);
                case "chrono_anchor":    return new(7.1f, .19f, .21f, .76f, .88f, .45f);
                case "overclock":        return new(5.5f, .29f, .35f,1.16f, .73f, .76f);
                case "phase_anchor":     return new(6.5f, .18f, 0,   1.02f, .84f, .58f);

                case "chaos_infinite_energy":     return new(6.1f,.22f,.25f,.85f,.71f,.48f);
                case "chaos_singularity_device":  return new(8.1f,.14f,.17f,.64f,.92f,.35f);
                case "chaos_curvature_collector": return new(7.2f,.18f,.29f,.75f,.65f,.40f);

                case "gene_lab":         return new(7.8f,.24f,.08f,.72f,.62f,.50f);
                case "silicon_foundry":  return new(8.2f,.13f,.19f,.93f,.84f,.38f);
                case "parasite":         return new(5.9f,.32f,0,1.11f,1.18f,.86f,.74f);
                case "fission":          return new(4.5f,.35f,0,1.17f,.86f,.96f,1.21f);
                case "mimic":            return new(7.3f,.24f,.27f,.9f,1f,.83f);
                case "commander":        return new(6.9f,.2f,0,.73f,.77f,.63f,.7f);
                case "capacitor":        return new(5.6f,.3f,0,1.12f,1.33f,.45f,1.25f);
                case "mender":           return new(6.3f,.28f,.22f,.88f,.71f,.78f);
                case "shade":            return new(8f,.14f,0,1.35f,1.2f,.93f,.96f);
                case "wing":             return new(5.3f,.37f,.12f,1.2f,1.08f,.81f,1.13f);
                case "crawler":          return new(4.4f, .43f, 0,   1.23f, .82f,1.00f,1.18f);
                case "biter":            return new(4.9f, .38f, 0,   1.10f,1.11f, .86f,1.05f);
                case "gearhost":         return new(5.8f, .28f, .17f, .91f, .94f, .62f, .94f);
                case "blightlord":       return new(7.5f, .24f, 0,    .73f,1.07f, .41f, .74f);
                case "wallbreaker":      return new(6.8f, .21f, 0,    .78f,1.20f, .49f, .79f);
                case "silencer":         return new(6.3f, .27f, .31f, .92f, .80f, .74f);
                case "acid_spitter":     return new(5.3f, .35f, 0,   1.04f,1.03f, .81f, .96f);
                case "mod_forger":       return new(6.0f, .23f, .13f, .88f,1.00f, .58f, .87f);
                default:                 return new(6f, .2f, .2f, 1, 1, .7f);
            }
        }
    }
}
