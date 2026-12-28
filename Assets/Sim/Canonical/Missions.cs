using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        public int StatStablePulses, StatDiagonalHits, StatUnsealed;
        public bool NarrowFront => Outside && Plan.Site.Mission==Mission.Cone;

        void PrepareFixtures()
        {
            switch (Plan.Site.Mission)
            {
                case Mission.Gates:
                    // No pairing is selected before the player makes a decision.
                    PlaceUnit(Workshop.Card("space_accumulator"),3,0,null);
                    PlaceUnit(Workshop.Card("protocol_tower"),0,6,null);
                    PlaceUnit(Workshop.Card("protocol_tower"),4,3,null);
                    break;
                case Mission.Twins:
                    // Two banks of terrain fragments project both approaches onto the same central lane.
                    for(int c=5;c<=7;c++)
                    {
                        Cells[1,c].Shard=1+(int)CellEdge.South;
                        Cells[3,c].Shard=1+(int)CellEdge.North;
                    }
                    RefreshNetwork(0);
                    break;
            }
        }

        public string MissionProgress()
        {
            if (!Outside) return "";
            switch(Plan.Site.Mission)
            {
                case Mission.Survey: return "回收残骸 "+Cargo.recovered+" 具";
                case Mission.Gates: return "已接通 "+OpenGates+" 扇门 · 穿门 "+StatCrossings+" 次";
                case Mission.Hunt: return "获得抗体样本 "+Cargo.SampleCount+" 份";
                case Mission.Stability: return "带装配守住降稳冲击 "+StatStablePulses+" 次 · 过载 "+StatOverloads+" 次";
                case Mission.Farming: return "自然收割 "+Cargo.harvested+" 份";
                case Mission.Twins: return "敌方投影 "+StatImages+" 次 · 击破投影 "+StatLinkedKills+" 次";
                case Mission.Cone: return "狙击斜射命中 "+StatDiagonalHits+" 次";
                case Mission.Archive: return "主动解除查封 "+StatUnsealed+" 次 · 样本 "+Cargo.SampleCount+" 份";
                default: return "抵御变体 "+StatStrains+" 只 · 失守 "+StatLeaks+" 次";
            }
        }

        public static bool InSniperCone(double row,double col,double range,double targetRow,double targetCol,int hand=0)
        {
            double dx=targetCol-col,dy=targetRow-row;
            // Shift the centre line by one lane per six columns. Facing east, left is north.
            double forward=Math.Max(0,dx);
            double centre=(hand==-1 || hand==1) ? hand*forward/6 : 0;
            return dx>=-.3 && Math.Abs(dy-centre)*3<=forward+1e-8 && dx*dx+dy*dy<=range*range+1e-8;
        }

        public List<int[]> SniperPreview(int row,int col)
        {
            if (!NarrowFront || !InBounds(row,col,Rows,Cols)) return new List<int[]>();
            var d=Workshop.Card("ark_sniper");
            return ConeTiles(row,col,d.Range+d.LevelRange*ELevel,0);
        }
        public List<int[]> SniperPreview(CanonicalUnit shooter,MirrorImage image=null)
        {
            if (!NarrowFront || shooter==null || !shooter.Alive || shooter.Ability!="ark_sniper" ||
                image!=null && (image.Friend!=shooter || FieldRevision<2)) return new List<int[]>();
            return ConeTiles(image?.Row ?? shooter.Row,image?.Col ?? shooter.Col,shooter.Range,
                FieldRevision>=2 ? image?.Hand ?? shooter.Hand : 0);
        }
        List<int[]> ConeTiles(double row,double col,double range,int hand)
        {
            var tiles=new List<int[]>();
            for(int r=0;r<Rows;r++) for(int c=0;c<Cols;c++)
                if (InSniperCone(row,col,range,r,c,hand)) tiles.Add(new[]{r,c});
            return tiles;
        }

        // Fire at a body or its visible reflection, never twice at the same enemy.
        CanonicalEnemy ConeTarget(CanonicalUnit u,out MirrorImage image,MirrorImage origin=null)
        {
            double originRow=origin?.Row ?? u.Row,originCol=origin?.Col ?? u.Col;
            int hand=FieldRevision>=2 ? origin?.Hand ?? u.Hand : 0;
            CanonicalEnemy chosen=null;
            double closest=double.MaxValue;
            MirrorImage reflection=null;
            foreach(var e in Enemies)
            {
                if (!e.Alive) continue;
                void Check(double row,double col,MirrorImage copy)
                {
                    if (!InSniperCone(originRow,originCol,u.Range,row,col,hand)) return;
                    double d=(col-originCol)*(col-originCol)+(row-originRow)*(row-originRow);
                    if (d>=closest) return;
                    closest=d; chosen=e; reflection=copy;
                }
                Check(e.Row,e.ColF,null);
                var second=ImageOf(e.Id);
                if (second!=null) Check(second.Row,second.Col,second);
            }
            image=reflection;
            return chosen;
        }

        static bool AlongRay(CanonicalUnit u,CanonicalEnemy e,double row,double col)
        {
            double dx=col-u.Col, dy=row-u.Row, x=e.ColF-u.Col,y=e.Row-u.Row;
            if (dx<.01) return e.Row==u.Row && x>=dx;
            double squared=dx*dx+dy*dy;
            if (x*dx+y*dy<squared-.05 || u.Level<3 && x*x+y*y>u.Range*u.Range) return false;
            double cross=x*dy-y*dx;
            return cross*cross<=.36*.36*squared;
        }
    }
}
