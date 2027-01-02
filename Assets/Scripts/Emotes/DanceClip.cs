using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Одна мить танцю. Повороти - від стійки рівно, обличчям уперед.
// Руки й голова відносно тулуба, решта відносно моделі
public struct DancePose
{
    // Зсув тазу та ступень, у довжинах ноги
    public Vector3 Hips;
    public Quaternion Torso;
    public Quaternion Pelvis;
    public Quaternion Head;
    public DanceArm ArmR;
    public DanceArm ArmL;
    public DanceLeg LegR;
    public DanceLeg LegL;
}

// Куди дивляться плече й передпліччя
public struct DanceArm
{
    public Vector3 Upper;
    public Vector3 Lower;

    // Від -1 (рука висить) до 1 (піднята вгору)
    public float Height => (Upper.y + Lower.y) / 2f;
}

public struct DanceLeg
{
    public Vector3 Foot;
    public Quaternion Turn;
    // Куди дивиться коліно
    public Vector3 Knee;
}

// Записаний рух танцюриста, що грає по колу. Файли готує ArtSource/Emotes/build_dances.py
public class DanceClip
{
    private const int Numbers = 47;
    private const float Range = 4f / 32767f;

    private static readonly Dictionary<Emote, DanceClip> Loaded = new Dictionary<Emote, DanceClip>();

    private readonly DancePose[] frames;
    private readonly float rate;

    // null, якщо емоція - не танець, а жест
    public static DanceClip Of(Emote emote)
    {
        if (emote == Emote.None) return null;
        if (Loaded.TryGetValue(emote, out DanceClip clip)) return clip;
        var file = Resources.Load<TextAsset>("Dances/" + emote);
        clip = file != null ? new DanceClip(file.bytes) : null;
        Loaded[emote] = clip;
        return clip;
    }

    private DanceClip(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        frames = new DancePose[reader.ReadInt32()];
        rate = reader.ReadSingle();
        var n = new float[Numbers];
        for (int f = 0; f < frames.Length; f++)
        {
            for (int i = 0; i < Numbers; i++) n[i] = reader.ReadInt16() * Range;
            frames[f] = new DancePose
            {
                Hips = Vector(n, 0),
                Torso = Turn(n, 3),
                Pelvis = Turn(n, 7),
                Head = Turn(n, 11),
                ArmR = new DanceArm { Upper = Vector(n, 15), Lower = Vector(n, 18) },
                ArmL = new DanceArm { Upper = Vector(n, 21), Lower = Vector(n, 24) },
                LegR = new DanceLeg { Foot = Vector(n, 27), Turn = Turn(n, 30), Knee = Vector(n, 34) },
                LegL = new DanceLeg { Foot = Vector(n, 37), Turn = Turn(n, 40), Knee = Vector(n, 44) }
            };
        }
    }

    public DancePose At(float time)
    {
        float place = Mathf.Repeat(time * rate, frames.Length);
        int index = (int)place % frames.Length;
        DancePose a = frames[index], b = frames[(index + 1) % frames.Length];
        float t = place - (int)place;
        return new DancePose
        {
            Hips = Vector3.Lerp(a.Hips, b.Hips, t),
            Torso = Quaternion.Slerp(a.Torso, b.Torso, t),
            Pelvis = Quaternion.Slerp(a.Pelvis, b.Pelvis, t),
            Head = Quaternion.Slerp(a.Head, b.Head, t),
            ArmR = Mix(a.ArmR, b.ArmR, t),
            ArmL = Mix(a.ArmL, b.ArmL, t),
            LegR = Mix(a.LegR, b.LegR, t),
            LegL = Mix(a.LegL, b.LegL, t)
        };
    }

    private static DanceArm Mix(DanceArm a, DanceArm b, float t)
    {
        return new DanceArm { Upper = Vector3.Slerp(a.Upper, b.Upper, t), Lower = Vector3.Slerp(a.Lower, b.Lower, t) };
    }

    private static DanceLeg Mix(DanceLeg a, DanceLeg b, float t)
    {
        return new DanceLeg
        {
            Foot = Vector3.Lerp(a.Foot, b.Foot, t), Turn = Quaternion.Slerp(a.Turn, b.Turn, t), Knee = Vector3.Slerp(a.Knee, b.Knee, t)
        };
    }

    private static Vector3 Vector(float[] n, int at) => new Vector3(n[at], n[at + 1], n[at + 2]);

    private static Quaternion Turn(float[] n, int at) => new Quaternion(n[at], n[at + 1], n[at + 2], n[at + 3]).normalized;
}
