// Windows authoring utility for the 3D HUD. All marks are drawn from geometry in this file.
// Uses only the local .NET Framework drawing primitives. No fonts, linked art or loaded images.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class DeckAtlas
{
    const int S=CardInsignia.Tile, N=CardInsignia.Columns;
    static readonly Color[] Ink={C(97,235,151),C(100,187,255),C(199,157,255),C(255,190,74),C(198,220,231)};
    static readonly Color D=C(12,26,33), W=C(235,248,243);
    readonly Graphics g;
    readonly Color A, B, L;
    static Color C(int r,int g,int b) { return Color.FromArgb(r,g,b); }
    static Color Fade(Color c,int alpha) { return Color.FromArgb(alpha,c); }
    static PointF At(float x,float y,double angle,float r) {
        return new PointF(x+(float)Math.Cos(angle)*r,y+(float)Math.Sin(angle)*r);
    }
    static PointF[] Points(params int[] v) {
        var p=new PointF[v.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(v[i*2],v[i*2+1]);
        return p;
    }
    void Fill(Color c,params int[] v) {
        using(var b=new SolidBrush(c)) g.FillPolygon(b,Points(v));
    }
    void Line(Color c,float w,params int[] v) {
        using(var p=new Pen(c,w)) {
            p.LineJoin=LineJoin.Round; p.StartCap=p.EndCap=LineCap.Round;
            g.DrawLines(p,Points(v));
        }
    }
    void Disc(Color c,int x,int y,int r) {
        using(var b=new SolidBrush(c)) g.FillEllipse(b,x-r,y-r,2*r,2*r);
    }
    void Arc(Color c,int x,int y,int r,float w,int start=0,int degrees=360) {
        using(var p=new Pen(c,w)) {
            p.StartCap=p.EndCap=LineCap.Round;
            g.DrawArc(p,x-r,y-r,2*r,2*r,start,degrees);
        }
    }
    void Rays(Color c,int x,int y,int n,int r,int end,int w,double phase=0) {
        using(var p=new Pen(c,w)) {
            p.StartCap=p.EndCap=LineCap.Round;
            for(int i=0;i<n;i++) {
                double t=2*Math.PI*i/n+phase;
                g.DrawLine(p,At(x,y,t,r),At(x,y,t,end));
            }
        }
    }
    void Diamond(Color c,int x,int y,int w,int h) {
        Fill(c,x-w,y,x,y-h,x+w,y,x,y+h);
    }
    void Leaf(int x,int y,int dir,Color c) {
        using(var b=new SolidBrush(c)) using(var path=new GraphicsPath()) {
            path.AddBezier(x,y,x-2*dir,y-22,x+8*dir,y-24,x+29*dir,y-29);
            path.AddBezier(x+29*dir,y-29,x+25*dir,y-5,x+20*dir,y-2,x,y);
            g.FillPath(b,path);
        }
        Line(D,3,x,y,x+15*dir,y-15);
    }
    void Bolt(int dx,int dy,Color tone) {
        Fill(tone,dx+69,dy+30,dx+42,dy+68,dx+60,dy+68,dx+52,dy+99,dx+87,dy+54,dx+67,dy+54,dx+80,dy+30);
    }
    void Gear(int x,int y,int r,Color c) {
        Rays(c,x,y,8,r-3,r+5,8);
        Arc(c,x,y,r-4,9); Disc(D,x,y,r-9); Disc(W,x,y,5);
    }
    void Shield(Color c) {
        Fill(c,64,26,94,38,91,71,82,86,64,100,46,86,37,71,34,38);
        Fill(D,64,36,85,44,82,68,76,79,64,89,52,79,46,68,43,44);
    }
    void Helix() {
        Line(A,8,48,33,48,43,56,55,72,68,80,79,80,92);
        Line(W,8,80,33,80,43,72,55,56,68,48,79,48,92);
        Line(L,5,56,41,72,41); Line(L,5,56,84,72,84);
    }
    void Frame(int family) {
        if(family==4) return;
        var plate=Points(4,22,22,4,106,4,124,22,124,106,106,124,22,124,4,106);
        using(var shade=new LinearGradientBrush(new Rectangle(3,3,122,122),B,D,68)) g.FillPolygon(shade,plate);
        using(var p=new Pen(Fade(A,125),2)) g.DrawPolygon(p,plate);
        using(var p=new Pen(Fade(W,28),1)) {
            for(int y=21;y<112;y+=6) g.DrawLine(p,17,y,111,y);
        }
        if(family==0) {
            Arc(A,64,64,51,4,-67,228); Arc(L,64,64,51,4,183,85);
            Disc(W,16,81,4); Disc(A,78,14,4);
        } else if(family==1) {
            Line(A,5,14,85,14,15,85,15); Line(A,5,114,43,114,113,43,113);
            Fill(W,14,99,28,113,14,113); Fill(L,100,15,114,15,114,29);
        } else if(family==2) {
            Line(A,5,43,28,64,12,85,28); Line(A,5,28,61,11,101,43,101);
            Line(L,5,100,61,117,101,85,101);
        } else {
            Line(L,4,12,64,23,26,64,11,104,26,116,64,104,103,64,116,23,103,12,64);
            Diamond(W,64,12,7,7); Diamond(A,64,116,7,7);
        }
    }
    DeckAtlas(Graphics pen,int index,string id) {
        g=pen;
        int family=index<13 ? 0 : index<26 ? 1 : index<38 ? 2 : index<43 ? 3 : 4;
        A=Ink[family]; B=C(A.R/5,A.G/5+4,A.B/5+9); L=C((A.R+220)/2,(A.G+248)/2,(A.B+235)/2);
        Frame(family);
        switch(id) {
            case "sym_amp":
                Rays(A,64,46,8,17,23,5); Disc(W,64,46,12);
                Leaf(62,93,-1,A); Leaf(66,93,1,L); break;
            case "sym_converter":
                Arc(A,64,64,28,8,165,134); Arc(W,64,64,28,8,-15,134);
                Fill(A,66,48,87,46,81,26); Fill(W,63,80,41,82,47,102);
                Diamond(L,64,64,11,14); break;
            case "sym_core":
                Rays(L,64,64,6,11,26,12); Arc(A,64,64,33,4);
                Disc(D,64,64,17); Disc(W,64,64,10); break;
            case "sym_rooter":
                Leaf(61,60,-1,L); Leaf(66,60,1,A);
                Line(W,7,64,56,64,94); Line(A,7,36,84,51,69,77,69,92,84);
                Line(L,4,48,73,48,91); Line(L,4,80,73,80,91); break;
            case "solar_strike":
                Rays(A,78,46,8,15,23,5); Disc(W,78,46,10);
                Fill(L,56,56,68,68,42,94,31,95,32,84); Line(A,4,30,68,44,54); break;
            case "purge_spore":
                Diamond(W,57,64,17,31); Diamond(A,83,46,10,17);
                Disc(L,84,76,6); Disc(A,36,41,5); Arc(A,64,69,27,6,28,120); break;
            case "sprout":
                Line(A,7,49,52,49,91); Leaf(52,93,1,A);
                Disc(A,50,51,19); Fill(L,50,44,73,34,73,68,50,58);
                Line(W,6,73,35,73,67); Disc(W,91,51,7); break;
            case "devourer":
                Fill(A,38,68,34,40,68,28,86,36,67,49,55,45,54,59);
                Fill(L,38,69,56,66,63,77,76,67,95,63,82,85,58,93,42,86); Disc(W,84,50,6); break;
            case "wood_wall":
                for(int i=-1;i<=1;i++) {
                    int x=64+i*22,y=25+Math.Abs(i)*9;
                    Fill(i==0 ? L : A,x-9,92,x-9,y+14,x,y,x+9,y+14,x+9,92);
                    Line(B,3,x+3,y+17,x+3,79);
                }
                Line(D,9,32,71,96,71); Line(W,5,32,71,96,71); break;
            case "weaver":
                Rays(L,64,64,6,7,36,4);
                Line(A,6,40,64,52,43,76,43,88,64,76,85,52,85,40,64); Disc(W,64,64,9); break;
            case "multi_shooter":
                Line(A,7,39,57,39,68,64,86,89,68,89,57); Line(W,6,64,41,64,95);
                Disc(D,64,39,16); Disc(W,64,39,12); Disc(L,39,53,11); Disc(L,89,53,11); break;
            case "spore_reclaimer":
                Arc(A,64,68,28,8,-27,235); Fill(A,29,56,49,54,42,73);
                Disc(W,66,43,11); Disc(L,54,66,8); Disc(A,76,71,7); break;
            case "gene_lab":
                Arc(A,64,64,35,5,140,258); Helix(); Line(A,6,35,89,35,97,93,97,93,89); break;
            case "ark_oil":
                Line(A,7,31,97,55,48,76,97,31,97); Line(L,10,32,54,88,35);
                Line(W,4,91,34,91,62); Disc(W,91,76,9); Fill(W,82,74,91,57,100,74);
                Disc(D,55,46,6); break;
            case "ark_accel":
                Line(A,9,33,53,53,33,70,33); Line(A,9,57,95,74,95,94,75); Bolt(0,0,W); break;
            case "ark_amp":
                for(int i=0;i<3;i++) {
                    int y=32+24*i;
                    Fill(i==1 ? W : A,30,y+11,64,y-1,98,y+11,98,y+20,64,y+9,30,y+20);
                }
                break;
            case "ark_guard": Shield(A); Bolt(3,0,W); break;
            case "ark_barrage":
                Line(A,7,28,61,58,31); Line(A,7,70,97,98,69);
                Fill(W,37,71,76,32,95,30,93,49,54,88); Fill(L,30,79,46,95,29,96);
                Line(B,6,69,40,84,55); break;
            case "ark_heal":
                Fill(L,53,29,75,29,75,53,99,53,99,75,75,75,75,99,53,99,53,75,29,75,29,53,53,53);
                Line(B,5,34,65,54,65,60,57,68,73,76,63,93,63); break;
            case "ark_infantry":
                Fill(A,31,58,36,41,52,30,76,30,92,41,97,58,95,77,82,91,76,99,52,99,44,91,33,80);
                Fill(D,35,56,93,56,82,73,46,73);
                Line(W,5,47,62,81,62); Line(B,6,64,79,64,96); Line(L,5,61,38,68,38); break;
            case "ark_wall":
                Line(L,9,31,36,97,36,97,92,31,92,31,36); Line(A,8,33,64,95,64);
                Line(W,7,64,39,64,64); Line(A,7,48,66,48,90); Line(A,7,80,66,80,90); break;
            case "ark_sniper":
                Arc(A,64,64,28,7); Rays(W,64,64,4,16,38,6); Disc(W,64,64,6); break;
            case "ark_rad":
                Disc(W,64,64,8);
                for(int i=0;i<3;i++) {
                    int angle=-127+i*120;
                    Arc(A,64,64,25,16,angle,66); Arc(W,64,64,36,4,angle-4,74);
                }
                break;
            case "ark_shieldman":
                Shield(L); Fill(A,64,41,79,48,77,63,72,76,64,84); Diamond(W,57,56,6,11); break;
            case "arc_scatterer":
                Line(A,8,34,91,55,65,70,71,93,34); Line(L,6,54,63,47,40); Line(L,6,71,71,91,87);
                Disc(W,34,91,9); Disc(W,46,38,8); Disc(W,92,34,8); Disc(W,92,89,8); break;
            case "silicon_foundry":
                Fill(A,30,49,45,49,45,62,67,44,67,59,94,39,94,97,30,97);
                Fill(B,30,76,94,76,94,87,30,87); Gear(66,72,20,W); Line(L,6,37,40,37,30); break;

            case "space_accumulator":
                Diamond(A,64,73,31,28); Diamond(D,64,73,20,17); Diamond(W,64,66,11,15);
                Line(L,6,42,47,64,34,86,47); break;
            case "protocol_tower":
                Line(L,6,64,40,36,87,92,87,64,40); Disc(W,64,43,11);
                Disc(A,37,87,11); Disc(A,91,87,11); Disc(W,64,70,6); break;
            case "curvature_amp":
                for(int i=-1;i<=1;i++) {
                    int y=63+i*18;
                    using(var p=new Pen(i==0 ? W : A,7)) g.DrawBezier(p,34,y+8,55,y-20,73,y+38,94,y+8);
                }
                break;
            case "gravity_controller":
                Arc(A,64,68,26,6,7,132); Arc(L,64,68,26,6,185,143);
                Diamond(W,64,68,13,16); Line(L,5,34,49,36,68,51,56); Line(A,5,76,80,91,68,94,84); break;
            case "emp_beacon":
                Disc(W,64,62,8); Line(L,7,64,68,64,91); Line(W,6,51,92,77,92);
                for(int i=0;i<2;i++) { Arc(A,64,62,18+i*13,6,-46,92); Arc(A,64,62,18+i*13,6,134,92); }
                break;
            case "gravity_lens":
                Arc(A,59,60,22,7); Line(W,10,76,77,91,92);
                Diamond(L,59,60,9,14); break;
            case "observer":
                Fill(L,25,67,46,47,64,42,82,47,103,67,82,87,64,92,46,87);
                Disc(D,64,67,20); Disc(A,64,67,13); Disc(W,70,62,5); break;
            case "gravity_well":
                Line(W,7,29,69,44,69,54,43,67,93,78,56,86,69,99,69); Disc(A,29,69,6); Disc(A,99,69,6); break;
            case "chrono_anchor":
                Line(A,7,43,42,85,42,74,57,54,76,42,95,86,95,74,76,54,57,43,42);
                Fill(W,56,49,72,49,64,58); Fill(W,54,88,64,76,74,88); break;
            case "overclock":
                Disc(W,64,65,9);
                for(int i=0;i<2;i++) {
                    var saved=g.Save();
                    g.TranslateTransform(64,65); g.RotateTransform(i==0 ? -38 : 38);
                    using(var p=new Pen(i==0 ? A : L,5)) g.DrawEllipse(p,-37,-14,74,28);
                    g.Restore(saved);
                }
                Disc(W,91,44,6); break;
            case "phase_anchor":
                Diamond(A,64,69,27,33); Diamond(D,64,69,18,21);
                Line(W,6,64,30,64,103); Line(L,6,38,60,30,68,38,76); Line(L,6,90,60,98,68,90,76); break;
            case "mirror_shard":
                Fill(L,31,89,42,50,86,31,59,71); Fill(A,57,98,77,63,97,49,86,81);
                Line(W,5,31,53,37,41,53,35); break;
            case "chaos_infinite_energy":
                using(var p=new Pen(A,9)) {
                    g.DrawBezier(p,64,64,16,1,16,127,64,64);
                    g.DrawBezier(p,64,64,112,1,112,127,64,64);
                }
                Diamond(W,64,64,10,14); break;
            case "chaos_singularity_device":
                Gear(64,64,28,A); Disc(D,64,64,17); Arc(W,64,64,12,5,155,260);
                Disc(W,64,64,4); break;
            case "chaos_curvature_collector":
                Arc(A,64,60,29,8,8,164); Arc(L,64,60,18,6,12,156);
                Fill(W,50,52,78,52,64,67); Line(W,7,64,35,64,56); Line(A,6,47,96,81,96); break;
            case "chaos_singularity_activation":
                Arc(A,64,65,30,6,-50,278); Diamond(W,64,65,14,29); Diamond(L,64,65,29,10); Disc(D,64,65,6); break;
            case "chaos_emp_activation":
                Arc(A,64,63,29,6,-25,104); Arc(A,64,63,29,6,155,104); Bolt(0,0,W); break;

            case "cat_build":
                Fill(W,9,105,9,44,35,44,35,65,50,65,50,18,78,18,78,65,93,65,93,44,119,44,119,105);
                Fill(D,53,82,75,82,75,108,53,108); break;
            case "cat_tactic":
                Fill(W,68,7,25,72,56,72,44,122,107,47,71,47,86,7); break;
            case "cat_regular":
                Disc(A,92,43,20); Fill(A,67,75,90,67,114,75,123,105,69,105);
                Disc(D,45,40,33); Disc(W,45,40,25);
                Fill(D,5,78,46,63,85,76,98,114,4,114); Fill(W,12,83,44,72,75,83,87,112,3,112); break;
            case "cat_elite":
                Diamond(W,64,64,53,60); Diamond(D,64,64,32,34); Diamond(W,64,64,15,17); break;
            case "adjutant":
                Line(A,8,64,38,64,25); Disc(C(255,198,77),64,21,9);
                Fill(A,19,55,38,37,90,37,109,55,109,86,90,105,38,105,19,86);
                Fill(D,28,58,39,49,89,49,100,58,100,77,89,85,39,85,28,77);
                Disc(C(112,241,213),48,67,8); Disc(C(112,241,213),80,67,8);
                Line(D,6,56,96,72,96); break;
            default: throw new ArgumentException(id);
        }
    }
    static void Main(string[] args) {
        var keys=CardInsignia.Keys;
        if(keys.Length!=N*CardInsignia.Rows || new HashSet<string>(keys).Count!=keys.Length)
            throw new ArgumentException("Atlas manifest");
        using(var atlas=new Bitmap(S*N,S*CardInsignia.Rows,PixelFormat.Format32bppArgb))
        using(var target=Graphics.FromImage(atlas)) {
            target.InterpolationMode=InterpolationMode.HighQualityBicubic;
            target.PixelOffsetMode=PixelOffsetMode.HighQuality;
            for(int i=0;i<keys.Length;i++)
            using(var tile=new Bitmap(3*S,3*S,PixelFormat.Format32bppArgb)) {
                using(var canvas=Graphics.FromImage(tile)) {
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    canvas.ScaleTransform(3,3);
                    new DeckAtlas(canvas,i,keys[i]);
                }
                target.DrawImage(tile,new Rectangle(i%N*S,i/N*S,S,S),0,0,3*S,3*S,GraphicsUnit.Pixel);
            }
            atlas.Save(args[0],ImageFormat.Png);
        }
    }
}
