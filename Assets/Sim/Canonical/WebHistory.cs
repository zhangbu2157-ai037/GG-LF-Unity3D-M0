using System;

namespace GeneGearSim.Canonical
{
    // A historical summary only. Web scores and waves reached are separate from waves defended in 3D.
    [Serializable]
    public sealed class WebHistory
    {
        public string name;
        public int lawn;
        public long[] scores;
        public int[] wins, fails, reached, pending;

        static bool Counts(int[] entries) => entries!=null && entries.Length==4 && !Array.Exists(entries,x=>x<0);

        public bool Valid()
        {
            if (lawn<3 || string.IsNullOrWhiteSpace(name) || name.Length>24 || name.Trim()!=name) return false;
            foreach(char c in name) if (char.IsControl(c)) return false;
            return scores!=null && scores.Length==4 && !Array.Exists(scores,x=>x<0) &&
                Counts(wins) && Counts(fails) && Counts(reached) && Counts(pending);
        }

        public int Understanding
        {
            get
            {
                int bits=0;
                for (int i=0;i<3;i++) if (wins[i]>0) bits|=1<<i;
                return bits;
            }
        }

        public WebHistory Copy() => new WebHistory {
            name=name,lawn=lawn,scores=(long[])scores.Clone(),wins=(int[])wins.Clone(),fails=(int[])fails.Clone(),
            reached=(int[])reached.Clone(),pending=(int[])pending.Clone()
        };
    }
}
