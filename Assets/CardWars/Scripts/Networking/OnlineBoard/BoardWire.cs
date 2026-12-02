using System;
using System.Buffers.Binary;
using Unity.Netcode;

namespace CardWars.OnlineBoard
{
    // Local protocol of fixed size. No PlayerId or cloud credential is on the wire.
    internal struct BoardWire : INetworkSerializeByMemcpy
    {
        public const byte Assign = 1, Ready = 2, Begin = 3;
        public byte Kind, Seat;
        public uint Version, Epoch;
        public Guid Match, Actor;
        public static int Size => FastBufferWriter.GetWriteSize<BoardWire>();

        public bool Matches(BoardWire other) => Seat == other.Seat && Version == other.Version && Epoch == other.Epoch &&
            Match == other.Match && Actor == other.Actor;

        public static bool Read(FastBufferReader reader, out BoardWire message)
        {
            message = default;
            if (reader.Length - reader.Position != Size) return false;
            reader.ReadValueSafe(out message);
            return true;
        }

        public static byte[] Proof(Guid proof, uint version)
        {
            var bytes = new byte[20];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), version);
            proof.TryWriteBytes(bytes.AsSpan(4));
            return bytes;
        }

        public static bool TryProof(byte[] bytes, out byte[] proof, out uint version)
        {
            proof = null;
            version = 0;
            if (bytes == null || bytes.Length != 20) return false;
            version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0, 4));
            proof = bytes.AsSpan(4).ToArray();
            return true;
        }
    }
}
