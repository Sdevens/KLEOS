using System;
using Unity.Netcode;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// What everyone needs to know about one god challenge. The host writes it; every computer draws the challenge
    /// from it. The meaning of Progress, Flags and A to F is up to each challenge (ore delivered, mirror angles...).
    /// </summary>
    public struct ChallengeSync : INetworkSerializable, IEquatable<ChallengeSync>
    {
        public byte Status;
        public byte Progress;
        public int Flags;
        /// <summary>The network object id of whoever carries the challenge's item or is doing it (0: nobody).</summary>
        public ulong Holder;
        /// <summary>Server time a timer ends (0: none).</summary>
        public double Until;
        public float A;
        public float B;
        public float C;
        public float D;
        public float E;
        public float F;
        public int Seed;

        public ChallengeStatus State
        {
            get => (ChallengeStatus)Status;
            set => Status = (byte)value;
        }

        public bool Has(int bit)
        {
            return (Flags & (1 << bit)) != 0;
        }

        public void SetBit(int bit, bool on)
        {
            Flags = on ? Flags | (1 << bit) : Flags & ~(1 << bit);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Status);
            serializer.SerializeValue(ref Progress);
            serializer.SerializeValue(ref Flags);
            serializer.SerializeValue(ref Holder);
            serializer.SerializeValue(ref Until);
            serializer.SerializeValue(ref A);
            serializer.SerializeValue(ref B);
            serializer.SerializeValue(ref C);
            serializer.SerializeValue(ref D);
            serializer.SerializeValue(ref E);
            serializer.SerializeValue(ref F);
            serializer.SerializeValue(ref Seed);
        }

        public bool Equals(ChallengeSync other)
        {
            return Status == other.Status && Progress == other.Progress && Flags == other.Flags &&
                Holder == other.Holder && Until.Equals(other.Until) && A.Equals(other.A) && B.Equals(other.B) &&
                C.Equals(other.C) && D.Equals(other.D) && E.Equals(other.E) && F.Equals(other.F) && Seed == other.Seed;
        }

        public override bool Equals(object obj)
        {
            return obj is ChallengeSync other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Status, Progress, Flags, Holder, Until, Seed);
        }
    }
}
