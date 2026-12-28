using UnityEngine;
using GeneGearSim.Canonical;

namespace GeneGearView
{
    public static partial class ModelFactory3D
    {
        // Each appendage is authored in bind space. All pieces share a skin, even the wing membranes.
        static bool FrontierModel(string id,RigBuilder rig)
        {
            var b=rig.Mesh;
            switch(id)
            {
                case "gene_lab":
                    rig.Bind(RigBuilder.Anchor);
                    Roots(b,9,.55f,.075f,Deep);
                    b.Lathe(Prof(.45f,0,.42f,.13f,.31f,.21f,.31f,.7f,.25f,.78f),Deep,Matrix4x4.identity,14);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.26f,.15f,612,Glow,M.TRS(new Vector3(0,.68f,0),Vector3.zero,new Vector3(1,1.25f,1)));
                    for(int i=0;i<6;i++)
                    {
                        float yaw=i*60f;
                        Vector3 pivot=Quaternion.Euler(0,yaw,0)*new Vector3(0,.17f,.35f);
                        rig.Add("Sepal_"+i,JointMotion.Petal,pivot,phase:i*1.047f,axis:Quaternion.Euler(0,yaw,0)*Vector3.right);
                        b.Blade(.81f,.27f,.15f,Main,M.TRS(pivot,new Vector3(-18,yaw,0),Vector3.one));
                        b.Tube(new[]{Vector3.zero,new Vector3(0,.38f,-.015f),new Vector3(0,.74f,-.21f)},.029f,.012f,
                            Light,M.TRS(pivot,new Vector3(0,yaw,0),Vector3.one),6);
                    }
                    rig.Add("Culture",JointMotion.Lens,new Vector3(0,.89f,0));
                    b.Ring(.21f,.032f,Light,M.T(0,.89f,0),14,6);
                    b.Blob(.12f,.2f,711,Main,M.T(0,1.03f,0)); return true;
                case "silicon_foundry":
                    rig.Bind(RigBuilder.Anchor);
                    b.Lathe(Prof(.5f,0,.48f,.16f,.41f,.2f,.41f,.6f,.38f,.68f),Dark,Matrix4x4.identity,8);
                    b.Lathe(Prof(.43f,.18f,.46f,.22f,.46f,.42f,.41f,.46f),Main,Matrix4x4.identity,8);
                    rig.Bind(RigBuilder.Body);
                    b.Gear(.39f,12,.08f,Light,M.TRS(new Vector3(0,.65f,0),new Vector3(90,0,0),Vector3.one));
                    b.Ring(.25f,.054f,Glow,M.T(0,.71f,0),20,6);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var p=new Vector3(i*.29f,.56f,-.16f);
                        Barrel(b,p,p+Vector3.up*.56f,.08f);
                        rig.Add("Piston"+i,JointMotion.Pump,p,phase:i*1.6f);
                        b.Lathe(Prof(.09f,0,.09f,.32f,.07f,.36f),Light,M.T(i*.29f,.86f,-.16f),8);
                        Barrel(b,new Vector3(i*.29f,1.1f,-.16f),new Vector3(0,1.1f,0),.053f,Main);
                    }
                    rig.Add("Press",JointMotion.Hammer,new Vector3(0,1.06f,0));
                    b.Lathe(Prof(.17f,.84f,.17f,.94f,.11f,.98f,.11f,1.13f),Main,Matrix4x4.identity,8);
                    return true;
                case "parasite":
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.22f,.24f,93,Deep,M.TRS(new Vector3(0,.46f,0),new Vector3(20,0,0),new Vector3(.92f,1.5f,1)));
                    Tentacles(rig,5,.34f,.48f,Main);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var p=new Vector3(.12f*i,.51f,.11f);
                        rig.Add("Hook"+i,JointMotion.Jaw,p,phase:i);
                        b.Tube(new[]{p,new Vector3(.27f*i,.67f,.31f),new Vector3(.19f*i,.82f,.51f),
                            new Vector3(.055f*i,.76f,.57f)},.084f,.01f,Light,Matrix4x4.identity,8);
                    }
                    rig.Bind(RigBuilder.Body);
                    Eye(b,new Vector3(0,.61f,.19f),.074f);
                    return true;
                case "fission":
                    Legs(rig,6,.35f,.26f,Dark);
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.31f,.14f,74,Deep,M.T(0,.44f,0));
                    for(int i=0;i<5;i++)
                    {
                        var p=Quaternion.Euler(0,72*i,0)*new Vector3(0,.53f,.23f);
                        rig.Add("Spindle"+i,JointMotion.Lens,p,phase:i*1.26f);
                        b.Blob(.177f,.13f,89+i,Main,M.TRS(p,Vector3.zero,new Vector3(1,1.45f,1)),9,10);
                        Eye(b,p+Vector3.up*.22f,.062f);
                    }
                    rig.Bind(RigBuilder.Body);
                    b.Ring(.245f,.025f,Light,M.T(0,.72f,0),18,6);
                    return true;
                case "mimic":
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(.04f,.23f,.28f,.62f,.12f,.92f,.015f,1.06f),Deep,Matrix4x4.identity,5);
                    Eye(b,new Vector3(0,.63f,.235f),.108f);
                    for(int i=0;i<3;i++)
                    {
                        rig.Add("Shard"+i,JointMotion.Orbit,new Vector3(0,.66f,0),phase:(i+1)*24);
                        b.Blade(.77f,.28f,.07f,i==1 ? Light : Main,M.TRS(Quaternion.Euler(0,i*120,0)*new Vector3(0,.26f,.34f),
                            new Vector3(-6,i*120,9),Vector3.one));
                    }
                    return true;
                case "commander":
                    Legs(rig,6,.43f,.37f,Dark);
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(.24f,.31f,.36f,.47f,.28f,.83f,.09f,1.09f),Deep,Matrix4x4.identity,8);
                    ArmorShell(b,.34f,.76f,Main); Eye(b,new Vector3(0,.76f,.35f),.09f);
                    rig.Add("Crown",JointMotion.Crown,new Vector3(0,.91f,0));
                    for(int i=-2;i<=2;i++)
                    {
                        var p=new Vector3(i*.115f,.88f,-.05f);
                        var tip=p+new Vector3(i*.07f,.5f-.09f*Mathf.Abs(i),-.08f);
                        b.Tube(new[]{p,tip},.065f,.012f,Light,Matrix4x4.identity,6);
                        Eye(b,tip,.048f);
                    }
                    b.Ring(.3f,.021f,Glow,M.T(0,1.05f,0),18,6);
                    return true;
                case "capacitor":
                    Legs(rig,4,.32f,.28f,Dark);
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(.16f,.18f,.29f,.32f,.28f,.79f,.19f,.9f),Dark,Matrix4x4.identity,10);
                    rig.Add("Capacitor",JointMotion.Lens,new Vector3(0,.56f,0));
                    for(int i=0;i<4;i++)
                        b.Ring(.286f,.031f,i%2==0 ? Main : Glow,M.T(0,.35f+i*.119f,0),16,6);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var p=new Vector3(.12f*i,.77f,0);
                        Barrel(b,p,p+Vector3.up*.3f,.055f,Light);
                        Eye(b,p+Vector3.up*.33f,.08f);
                    }
                    return true;
                case "mender":
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.24f,.08f,881,Glow,M.TRS(new Vector3(0,.67f,0),Vector3.zero,new Vector3(1,1.23f,1)));
                    Tentacles(rig,4,.51f,.42f,Deep);
                    for(int i=0;i<4;i++)
                    {
                        var v=new Vector3(0,.72f,0);
                        rig.Add("Suture"+i,JointMotion.Petal,v,phase:i*1.6f,axis:Vector3.right);
                        b.Blade(.55f,.21f,.12f,Light,M.TRS(v,new Vector3(0,0,90*i),Vector3.one));
                    }
                    Eye(b,new Vector3(0,.72f,.22f),.12f,Main);
                    return true;
                case "shade":
                    rig.Bind(RigBuilder.Body);
                    b.Lathe(Prof(.01f,.12f,.18f,.55f,.29f,.84f,.18f,1.08f,.03f,1.19f),Dark,Matrix4x4.identity,7);
                    Eye(b,new Vector3(0,.89f,.23f),.062f,Glow);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var shoulder=new Vector3(.17f*i,.82f,.03f);
                        rig.Add("Sickle"+i,JointMotion.Arm,shoulder,phase:i);
                        b.Blade(.74f,.17f,-.26f,Deep,M.TRS(shoulder,new Vector3(136,0,28*i),Vector3.one));
                        b.Tube(new[]{shoulder,new Vector3(.33f*i,.56f,.2f),new Vector3(.24f*i,.38f,.49f)},
                            .036f,.009f,Glow,Matrix4x4.identity,6);
                    }
                    return true;
                case "wing":
                    rig.Bind(RigBuilder.Body);
                    b.Blob(.17f,.12f,724,Deep,M.TRS(new Vector3(0,.92f,0),Vector3.zero,new Vector3(.8f,1,2.3f)));
                    Eye(b,new Vector3(0,.94f,.34f),.082f);
                    for(int i=-1;i<=1;i+=2)
                    for(int j=0;j<2;j++)
                    {
                        var p=new Vector3(i*.085f,.94f,.13f-j*.24f);
                        rig.Add("Wing_"+i+"_"+j,JointMotion.Wing,p,phase:j*.66f,axis:Vector3.forward*i);
                        var turn=new Vector3(0,(12+j*23)*i,-78*i);
                        b.Blade(.61f-j*.13f,.19f,.06f,j==0 ? Main : Light,M.TRS(p,turn,Vector3.one));
                        b.Tube(new[]{p,p+Quaternion.Euler(turn)*new Vector3(0,.59f-j*.13f,0)},
                            .025f,.009f,Glow,Matrix4x4.identity,6);
                    }
                    return true;
            }
            return false;
        }

        // Silhouette cues are part of the same skinned mesh. No extra renderer or per-enemy material.
        static void Crest(RigBuilder rig,Strain strain)
        {
            var b=rig.Mesh;
            var pivot=new Vector3(0,.69f,-.19f);
            rig.Add("Variant_"+strain,JointMotion.Lens,pivot);
            for(int s=-1;s<=1;s+=2)
            {
                var at=new Vector3(s*.27f,.64f,-.13f);
                var turn=new Vector3(-22,0,-42*s);
                switch(strain)
                {
                    case Strain.Scale:
                        b.Blob(.127f,.08f,62,Main,M.TRS(at,turn,Vector3.one),8,8);
                        Eye(b,at+Vector3.up*.12f,.056f); break;
                    case Strain.Armor:
                        b.Blade(.54f,.32f,.14f,Light,M.TRS(at,turn,Vector3.one)); break;
                    case Strain.Extreme:
                        b.Blade(.54f,.1f,.12f,Glow,M.TRS(at,new Vector3(-60,0,-32*s),Vector3.one)); break;
                    case Strain.Terrain:
                        b.Tube(new[]{at,new Vector3(s*.44f,.25f,-.11f),new Vector3(s*.41f,.09f,.31f)},
                            .061f,.019f,Main,Matrix4x4.identity,7); break;
                    case Strain.Mass:
                        b.Gear(.19f,6,.16f,Dark,M.TRS(at,new Vector3(0,90,0),Vector3.one));
                        b.Ring(.16f,.037f,Light,M.TRS(at,new Vector3(0,0,90),Vector3.one),12,5); break;
                    case Strain.Chirality:
                        b.Ring(.32f,.03f,Glow,M.TRS(pivot,new Vector3(33,0,s*47),Vector3.one),16,6); break;
                    case Strain.Stability:
                        b.Blade(.52f,.1f,.01f,Light,M.TRS(at,new Vector3(0,0,18*s),Vector3.one)); break;
                    case Strain.Process:
                        b.Tube(new[]{at,new Vector3(s*.34f,1,-.2f),new Vector3(s*.18f,1.16f,-.2f)},
                            .046f,.028f,Deep,Matrix4x4.identity,6);
                        Eye(b,new Vector3(s*.18f,1.16f,-.2f),.079f); break;
                    case Strain.Space:
                        b.Blade(.46f,.21f,.03f,Glow,M.TRS(at+Vector3.up*.1f,new Vector3(0,0,11*s),Vector3.one)); break;
                    case Strain.Economy:
                        b.Gear(.146f,7,.062f,Light,M.TRS(at,turn,Vector3.one)); break;
                    case Strain.Time:
                        b.Ring(.18f,.024f,Light,M.TRS(at+Vector3.up*.16f,new Vector3(60,0,0),Vector3.one),12,5);
                        Barrel(b,at+Vector3.up*.16f,at+Vector3.up*.32f,.019f,Glow); break;
                }
            }
        }
    }
}
