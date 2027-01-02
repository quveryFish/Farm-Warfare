using System;
using Unity.Netcode;
using UnityEngine;

[Flags]
public enum PlayerFlags : ushort
{
    None = 0,
    Airborne = 1,
    Sliding = 2,
    Crouching = 4,
    Sprinting = 8,
    Vaulting = 16,
    Eating = 32,
    Lying = 64,
    Dead = 128,
    AbilityActive = 256,
    Stunned = 512
}

// Усе, що інші мають бачити в гравці. Кожен пакет повний, тож загублений не шкодить,
// а новий учасник одразу бачить усіх такими, як вони є.
public struct PlayerState : INetworkSerializable
{
    public float Time;
    public Vector3 Position;
    public Vector3 Velocity;
    public float Yaw;
    public float Pitch;
    // Куди дивиться тварина і як вона нахилена на схилі
    public float Heading;
    public Vector3 Up;
    public Vector3 Ground;
    // 0 - тварина, 1 - озброєний, між ними перетворення
    public float Rise;
    public float Aim;
    public float Vault;
    public Vector3 VaultHand;
    public float Health;
    // Номер життя: після переродження гравця переносимо, а не тягнемо через усю карту
    public byte Life;
    public byte Slot;
    // Скільки разів тварина подала голос
    public byte Voice;
    public Emote Emote;
    public PlayerFlags Flags;

    public bool Has(PlayerFlags flag) => (Flags & flag) != 0;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Flags);
        serializer.SerializeValue(ref Time);
        serializer.SerializeValue(ref Position);
        serializer.SerializeValue(ref Life);
        serializer.SerializeValue(ref Slot);
        serializer.SerializeValue(ref Voice);
        serializer.SerializeValue(ref Emote);
        NetPack.Vector(serializer, ref Velocity, 100f);
        NetPack.Angle(serializer, ref Yaw);
        NetPack.Angle(serializer, ref Pitch);
        NetPack.Angle(serializer, ref Heading);
        NetPack.Vector(serializer, ref Up, 30000f);
        NetPack.Vector(serializer, ref Ground, 30000f);
        NetPack.Number(serializer, ref Rise, 30000f);
        NetPack.Number(serializer, ref Aim, 30000f);
        NetPack.Number(serializer, ref Health, 40f);
        if (!Has(PlayerFlags.Vaulting)) return;
        NetPack.Number(serializer, ref Vault, 30000f);
        serializer.SerializeValue(ref VaultHand);
    }

    public static PlayerState Lerp(PlayerState from, PlayerState to, float t)
    {
        if (from.Life != to.Life) return t < 0.5f ? from : to;
        PlayerState result = t < 0.5f ? from : to;
        // Кролик перестрибнув через нору: між двома місцями його не було
        if ((from.Position - to.Position).sqrMagnitude > 16f) return result;
        result.Position = Vector3.Lerp(from.Position, to.Position, t);
        result.Velocity = Vector3.Lerp(from.Velocity, to.Velocity, t);
        result.Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, t);
        result.Pitch = Mathf.LerpAngle(from.Pitch, to.Pitch, t);
        result.Heading = Mathf.LerpAngle(from.Heading, to.Heading, t);
        result.Up = Vector3.Lerp(from.Up, to.Up, t);
        result.Ground = Vector3.Lerp(from.Ground, to.Ground, t);
        result.Rise = Mathf.Lerp(from.Rise, to.Rise, t);
        result.Aim = Mathf.Lerp(from.Aim, to.Aim, t);
        if (from.Has(PlayerFlags.Vaulting) && to.Has(PlayerFlags.Vaulting)) result.Vault = Mathf.Lerp(from.Vault, to.Vault, t);
        return result;
    }
}