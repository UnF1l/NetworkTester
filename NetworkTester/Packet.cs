using System.Buffers.Binary;
using System.Diagnostics.Metrics;
using System.Reflection.Metadata;
using System.Timers;

namespace NetworkTester
{
    struct Packet
    {
        int Constant;
        int ID;
        public int Lenght { get; }
        public long Counter { get; }

        DateTime Time;

        public Packet(int constant, int lenght, long counter)
        {
            Constant = constant;
            ID = Random.Shared.Next();
            Lenght = lenght;
            Counter = counter;
            Time = DateTime.Now;
        }

        public Packet(byte[] bytes)
        {
            Constant = BinaryPrimitives.ReadInt32BigEndian(bytes);
            ID = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(4));
            Lenght = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(8));
            Counter = BinaryPrimitives.ReadInt64BigEndian(bytes.AsSpan(12));
            Time = new DateTime(BinaryPrimitives.ReadInt64BigEndian(bytes.AsSpan(20)));
        }

        public byte[] ToBytes()
        {
            byte[] bytes = new byte[Lenght];
            BinaryPrimitives.WriteInt32BigEndian(bytes, Constant);
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(4), ID);
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8), Lenght);
            BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(12), Counter);
            BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(20), Time.Ticks);
            return bytes;
        }
        public override string ToString()
        {
            return $"{Constant} {ID} {Lenght} {Counter} {Time}";
        }
    }
}
