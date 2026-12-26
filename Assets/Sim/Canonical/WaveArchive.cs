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

        WaveReport(BinaryReader input)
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
        }

        public static string Pack(IReadOnlyList<WaveReport> reports)
        {
            using (var buffer = new MemoryStream())
            {
                using (var stream = new DeflateStream(buffer,CompressionLevel.Fastest,true))
                using (var output = new BinaryWriter(stream))
                {
                    output.Write(1);
                    output.Write(reports.Count);
                    foreach (var report in reports) report.Write(output);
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
                if (input.ReadInt32() != 1) throw new InvalidDataException();
                var result = new List<WaveReport>();
                for (int n = CountFrom(input,32); n > 0; n--) result.Add(new WaveReport(input));
                if (stream.ReadByte() != -1) throw new InvalidDataException();
                return result;
            }
        }
    }
}
