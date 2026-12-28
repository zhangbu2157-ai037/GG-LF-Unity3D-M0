using System;
using System.IO;

namespace GeneGearSim.Canonical
{
    // Count between wave ends, including the prep that preceded this wave. A rolling history
    // keeps the previous totals in the last report, even after an endless checkpoint.
    public sealed class FieldReport
    {
        public readonly int Site;
        public readonly double PeakLoad, Consumption, Burn;
        readonly double cumulativeBurn;
        readonly int[] totals, changes;
        const int Size=15;
        public int Overloads => changes[0];
        public int Conversions => changes[1];
        public int Betrayals => changes[2];
        public int Fabricated => changes[3];
        public int Variants => changes[4];
        public int Stunned => changes[5];
        public int Crossings => changes[6];
        public int Copies => changes[7];
        public int Linked => changes[8];
        public int Lost => changes[9];
        public int Flips => changes[10];
        public int Installed => changes[11];
        public int Inherited => changes[12];
        public int Cleansed => changes[13];
        public int Recovered => changes[14];

        internal FieldReport(CanonicalSimulation s,double peak,double spent)
        {
            Site=s.Outside ? s.Plan.site : -1;
            PeakLoad=peak; Consumption=spent;
            cumulativeBurn=s.OverloadDamage;
            totals=new[] {
                s.StatOverloads,s.StatConversions,s.StatBetrayals,s.StatForges,
                s.StatStrains,s.StatStuns,s.StatCrossings,s.StatImages,s.StatLinkedKills,
                s.StatLostImages,s.StatFlips,s.StatModsInstalled,s.StatInherited,
                s.StatPrionsCleared,s.StatPartsCollected
            };
            var prev=s.Reports.Count==0 ? null : s.Reports[s.Reports.Count-1].Field;
            Burn=Math.Max(0,cumulativeBurn-(prev?.cumulativeBurn ?? 0));
            changes=new int[Size];
            for (int i=0;i<Size;i++) changes[i]=totals[i]-(prev?.totals[i] ?? 0);
        }
        internal void Write(BinaryWriter w)
        {
            w.Write(Site); w.Write(PeakLoad); w.Write(Consumption);
            w.Write(cumulativeBurn); w.Write(Burn);
            for(int i=0;i<Size;i++) { w.Write(totals[i]); w.Write(changes[i]); }
        }
        internal FieldReport(BinaryReader r,int version)
        {
            Site=r.ReadInt32(); PeakLoad=r.ReadDouble(); Consumption=r.ReadDouble();
            if (version>=4)
            {
                cumulativeBurn=r.ReadDouble(); Burn=r.ReadDouble();
                if (!(Burn>=0 && Burn<=cumulativeBurn && cumulativeBurn<double.MaxValue)) throw new InvalidDataException("Invalid overload damage.");
            }
            if (Site< -1 || Site>=GeneGearSim.Canonical.Site.All.Length ||
                !(PeakLoad>=0 && PeakLoad<=1000 && Consumption>=0 && Consumption<double.MaxValue))
                throw new InvalidDataException("Invalid field counters.");
            totals=new int[Size]; changes=new int[Size];
            for (int i=0;i<Size;i++)
            {
                totals[i]=r.ReadInt32(); changes[i]=r.ReadInt32();
                if (changes[i]<0 || changes[i]>totals[i]) throw new InvalidDataException("Invalid field increment.");
            }
        }
    }
}
