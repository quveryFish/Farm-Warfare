using Unity.Netcode;
using UnityEngine;

// Стискає числа до двох байтів: стан гравців надсилається 20 разів на секунду
public static class NetPack
{
    public static void Number<T>(BufferSerializer<T> serializer, ref float value, float scale) where T : IReaderWriter
    {
        short packed = 0;
        if (serializer.IsWriter) packed = (short)Mathf.Clamp(Mathf.RoundToInt(value * scale), -32767, 32767);
        serializer.SerializeValue(ref packed);
        if (serializer.IsReader) value = packed / scale;
    }

    public static void Vector<T>(BufferSerializer<T> serializer, ref Vector3 value, float scale) where T : IReaderWriter
    {
        Number(serializer, ref value.x, scale);
        Number(serializer, ref value.y, scale);
        Number(serializer, ref value.z, scale);
    }

    public static void Angle<T>(BufferSerializer<T> serializer, ref float value) where T : IReaderWriter
    {
        value = Mathf.DeltaAngle(0f, value);
        Number(serializer, ref value, 180f);
    }
}