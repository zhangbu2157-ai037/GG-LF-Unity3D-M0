using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace GeneGearSim.Canonical
{
    // Only completed waves. A live report also needs start time and previous kill count.
    public sealed partial class WaveReport
    {
        internal static int CountFrom(BinaryReader input, int limit = 100000)
        {
            int count = input.ReadInt32();
            if (count < 0 || count > limit) throw new InvalidDataException();
            return count;
        }

        static void WriteMap<T>(BinaryWriter output, Dictionary<string,T> values, Action<T> write)
        {
            output.Write(values.Count);
            foreach (var pair in values) { output.Write(pair.Key); write(pair.Value); }
        }

        static void ReadMap<T>(BinaryReader input, Dictionary<string,T> values, Func<T> read)
        {
            for (int n = CountFrom(input,1024); n > 0; n--) values.Add(input.ReadString(),read());
        }

        void Write(BinaryWriter output)
        {
            output.Write(Wave);
            output.Write(StartCore);
            output.Write(EndCore);
            output.Write(EndEnergy);
            output.Write(Repair);
            output.Write(Kills);
            output.Write(Lost);
            WriteMap(output,Initial,output.Write);
            WriteMap(output,Surviving,output.Write);
            WriteMap(output,Spawned,output.Write);
            WriteMap(output,Remaining,output.Write);
            WriteMap(output,Dealt,output.Write);
            WriteMap(output,Taken,output.Write);
            output.Write(Breaches.Count);
            foreach (var b in Breaches)
            {
                output.Write(b.Enemy);
                output.Write(b.Route);
                output.Write(b.Lane);
                output.Write(b.Id);
                output.Write(b.Seconds);
                output.Write(b.Hp);
                output.Write(b.CoreLoss);
            }
        }

        void WriteSpatial(BinaryWriter output)
        {
            var s = Spatial;
            output.Write(s != null);
            if (s == null) return;
            output.Write(s.NumberA); output.Write(s.NumberB); output.Write(s.Route);
            output.Write((byte)s.EdgeA); output.Write((byte)s.EdgeB);
            output.Write(s.Crossings); output.Write(s.PairChanges);
            output.Write(s.NodeLosses); output.Write(s.PowerTrips); output.Write(s.MirrorTrips);
            output.Write(s.PeakLoad); output.Write(s.EnergySpent); output.Write(s.GateEnergy);
            output.Write(s.MirrorShots); output.Write(s.EnemyCopies);
            output.Write(s.LinkedKills); output.Write(s.ImagesLost);
            output.Write(s.LightCount); output.Write(s.LightShift);
            output.Write(s.HeavyCount); output.Write(s.HeavyShift);
        }

        WaveReport(BinaryReader input,int version)
        {
            Wave = input.ReadInt32();
            StartCore = input.ReadDouble();
            EndCore = input.ReadDouble();
            EndEnergy = input.ReadDouble();
            Repair = input.ReadDouble();
            Kills = input.ReadInt32();
            Lost = input.ReadBoolean();
            ReadMap(input,Initial,input.ReadInt32);
            ReadMap(input,Surviving,input.ReadInt32);
            ReadMap(input,Spawned,input.ReadInt32);
            ReadMap(input,Remaining,input.ReadInt32);
            ReadMap(input,Dealt,input.ReadDouble);
            ReadMap(input,Taken,input.ReadDouble);
            for (int n = CountFrom(input); n > 0; n--)
                Breaches.Add(new Breach {
                    Enemy = input.ReadString(), Route = input.ReadString(),
                    Lane = input.ReadInt32(), Id = input.ReadInt32(),
                    Seconds = input.ReadDouble(), Hp = input.ReadDouble(), CoreLoss = input.ReadDouble()
                });
            if (version>=2 && input.ReadBoolean())
                Spatial = new SpatialReport {
                    NumberA=input.ReadInt32(), NumberB=input.ReadInt32(), Route=input.ReadString(),
                    EdgeA=(CellEdge)input.ReadByte(), EdgeB=(CellEdge)input.ReadByte(),
                    Crossings=input.ReadInt32(), PairChanges=input.ReadInt32(),
                    NodeLosses=input.ReadInt32(), PowerTrips=input.ReadInt32(), MirrorTrips=input.ReadInt32(),
                    PeakLoad=input.ReadDouble(), EnergySpent=input.ReadDouble(), GateEnergy=input.ReadDouble(),
                    MirrorShots=input.ReadInt32(), EnemyCopies=input.ReadInt32(),
                    LinkedKills=input.ReadInt32(), ImagesLost=input.ReadInt32(),
                    LightCount=input.ReadInt32(), LightShift=input.ReadDouble(),
                    HeavyCount=input.ReadInt32(), HeavyShift=input.ReadDouble()
                };
            if (Spatial != null && ((uint)Spatial.EdgeA > 3 || (uint)Spatial.EdgeB > 3 ||
                Spatial.NumberA < 1 || Spatial.NumberA > SpatialLab.Channels ||
                Spatial.NumberB < 1 || Spatial.NumberB > SpatialLab.Channels))
                throw new InvalidDataException("Invalid spatial device settings.");
            if (version>=3 && input.ReadBoolean()) Field=new FieldReport(input,version);
        }

        public static string Pack(IReadOnlyList<WaveReport> reports)
        {
            using (var buffer = new MemoryStream())
            {
                using (var stream = new DeflateStream(buffer,CompressionLevel.Fastest,true))
                using (var output = new BinaryWriter(stream))
                {
                    int version=1;
                    foreach (var report in reports)
                        version=Math.Max(version,report.Field!=null ? 4 : report.Spatial!=null ? 2 : 1);
                    output.Write(version);
                    output.Write(reports.Count);
                    foreach (var report in reports)
                    {
                        report.Write(output);
                        if (version>=2) report.WriteSpatial(output);
                        if (version>=3)
                        {
                            output.Write(report.Field!=null);
                            report.Field?.Write(output);
                        }
                    }
                }
                return Convert.ToBase64String(buffer.ToArray());
            }
        }

        public static List<WaveReport> Unpack(string text)
        {
            using (var buffer = new MemoryStream(Convert.FromBase64String(text)))
            using (var stream = new DeflateStream(buffer,CompressionMode.Decompress))
            using (var input = new BinaryReader(stream))
            {
                int version = input.ReadInt32();
                if (version<1 || version>4) throw new InvalidDataException();
                var result = new List<WaveReport>();
                for (int n = CountFrom(input,32); n > 0; n--) result.Add(new WaveReport(input,version));
                if (stream.ReadByte() != -1) throw new InvalidDataException();
                return result;
            }
        }
    }
}
