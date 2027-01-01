using System;
using Unity.Netcode;

[Flags]
public enum AnimalFlags : byte
{
    None = 0,
    Eating = 1,
    Lying = 2,
    Dead = 4,
    Stunned = 8
}

// Де тварина і що робить. Висоту кожен бере зі своєї карти
public struct AnimalState : INetworkSerializable
{
    public float X;
    public float Z;
    public float Heading;
    public float Speed;
    public byte Voice;
    public AnimalFlags Flags;

    public bool Has(AnimalFlags flag) => (Flags & flag) != 0;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        NetPack.Number(serializer, ref X, 100f);
        NetPack.Number(serializer, ref Z, 100f);
        NetPack.Angle(serializer, ref Heading);
        NetPack.Number(serializer, ref Speed, 100f);
        serializer.SerializeValue(ref Voice);
        serializer.SerializeValue(ref Flags);
    }
}