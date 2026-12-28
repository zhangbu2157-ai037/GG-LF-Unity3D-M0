using GeneGearSim.Canonical;
using UnityEngine;

namespace GeneGearView
{
    // Keep audio on the board. Replacing, hiding or replaying a board cannot leak sounds into a menu.
    public sealed partial class BoardView3D
    {
        enum Sample { Pod, Latch, Droplet, Gravel, Discharge }
        enum Voice { Spore, Shot, Laser, Spark, Build, Pickup, Rift, Break, Warning, Shield }
        AudioClip[] samples;
        AudioSource[] channels;
        float[] unlock;
        public int SoundsPlayed { get; private set; }

        void InitAudio()
        {
            var cam=Camera.main;
            if (cam && !cam.GetComponent<AudioListener>() && !FindAnyObjectByType<AudioListener>())
                cam.gameObject.AddComponent<AudioListener>();
            samples=new AudioClip[5];
            for (int i=0;i<samples.Length;i++) samples[i]=Resources.Load<AudioClip>("Sfx"+(Sample)i);
            channels=new AudioSource[10];
            unlock=new float[channels.Length];
            for(int i=0;i<channels.Length;i++)
            {
                var source=channels[i]=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false; source.spatialBlend=0f;
            }
            sim.Sound+=OnSound;
            sim.Presented+=OnEffect;
        }
        void StopAudio()
        {
            if (sim==null) return;
            sim.Sound-=OnSound;
            sim.Presented-=OnEffect;
        }
        void Play(Voice voice,Sample clip,float gain,float pitch=1,float delay=.12f)
        {
            int i=(int)voice;
            if (!gameObject.activeInHierarchy || PresentationOptions.Volume==0 || Time.unscaledTime<unlock[i]) return;
            var s=channels[i];
            var c=samples[(int)clip];
            if (!c) return;
            s.pitch=pitch; s.volume=gain*PresentationOptions.Volume*.01f;
            s.clip=c; s.Play();
            unlock[i]=Time.unscaledTime+delay;
            SoundsPlayed++;
        }
        void OnEffect(BattleCue e)
        {
            switch(e.Type)
            {
                case BattleCueType.Beam: Play(Voice.Laser,Sample.Discharge,.30f,1.58f,.14f); break;
                case BattleCueType.Pulse: Play(Voice.Spark,Sample.Discharge,.46f,.76f,.22f); break;
                case BattleCueType.Arc: Play(Voice.Spark,Sample.Discharge,.34f,1.22f,.17f); break;
                case BattleCueType.Acid: Play(Voice.Spore,Sample.Pod,.28f,.74f); break;
                case BattleCueType.Gate: case BattleCueType.Mirror:
                    Play(Voice.Rift,Sample.Discharge,.34f,.61f,.36f); break;
                case BattleCueType.Alert: Play(Voice.Warning,Sample.Latch,.48f,.58f,.53f); break;
            }
        }
        void OnSound(string name)
        {
            switch(name)
            {
                case "shot": Play(Voice.Shot,Sample.Latch,.38f,1.19f,.095f); break;
                case "spore": Play(Voice.Spore,Sample.Pod,.29f,1.05f,.12f); break;
                case "place": case "mod": case "inherit": Play(Voice.Build,Sample.Latch,.52f,.84f); break;
                case "collect": case "clear": case "win": Play(Voice.Pickup,Sample.Droplet,.47f); break;
                case "shield": case "purge": Play(Voice.Shield,Sample.Droplet,.26f,.72f,.35f); break;
                case "emp": case "chrono": case "overclock": Play(Voice.Rift,Sample.Discharge,.36f,.87f,.33f); break;
                case "strike": case "transform": case "unitDown": case "eatDone": case "excise":
                    Play(Voice.Break,Sample.Gravel,.32f,1.16f,.91f); break;
                case "leak": case "lose": case "overload": Play(Voice.Warning,Sample.Discharge,.55f,.5f,.51f); break;
                case "wave": Play(Voice.Warning,Sample.Latch,.6f,.53f,.36f); break;
            }
        }
    }
}
