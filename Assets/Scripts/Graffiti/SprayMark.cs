using System;
using Unity.Netcode;
using UnityEngine;

// Один малюнок на стіні: де він, яким боком угору, який трафарет і колір
public struct SprayMark : INetworkSerializeByMemcpy, IEquatable<SprayMark>
{
    public Vector3 Point;
    public Vector3 Normal;
    public Vector3 Up;
    public byte Image;
    public byte Color;

    public bool Equals(SprayMark other)
    {
        return Point == other.Point && Normal == other.Normal && Up == other.Up && Image == other.Image && Color == other.Color;
    }
}
