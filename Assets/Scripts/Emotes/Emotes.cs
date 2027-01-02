using System;
using UnityEngine;

public enum Emote : byte { None, Wave, Laugh, HipHop, Twist, Soul, Chicken }

// Як емоція виглядає в колесі та скільки триває. Порядок у каталозі такий самий, як в Emote
[Serializable]
public class EmoteData
{
    public string title;
    public Texture2D icon;
    [Tooltip("Грає по колу. Якщо порожньо, тварина подає свій голос")]
    public AudioClip music;
    [Tooltip("Скільки секунд триває. 0 - доки гравець не зрушить із місця")]
    public float duration;
}

// Поза поверх звичайної. Відстані - у частках довжини руки або ноги, тож підходить і коню, і миші
public struct EmotePose
{
    public Vector3 Hips;
    public Vector3 Lean;
    public Vector3 Head;
    // Кисті відносно плечей і ступні відносно їхнього місця: x - назовні від тіла
    public Vector3 HandR;
    public Vector3 HandL;
    public Vector3 FootR;
    public Vector3 FootL;
    // Поворот усієї моделі, градуси
    public float Turn;
    // Лише для тварини: наскільки стала на задні лапи
    public float Rear;
    // Лише в танці тварини, від 0 до 1: наскільки підняті передні лапи або крила
    public float PawR;
    public float PawL;
    // Кут задніх лап, градуси
    public float StepR;
    public float StepL;
}

public static class Emotes
{
    // Жести для моделі на двох ногах. Танці вона бере просто з DanceClip
    public static EmotePose Standing(Emote emote, float t)
    {
        var pose = new EmotePose { HandR = new Vector3(0.2f, -0.9f, 0.15f), HandL = new Vector3(0.2f, -0.9f, 0.15f) };
        switch (emote)
        {
            case Emote.Wave:
                pose.HandR = new Vector3(0.38f + 0.24f * Mathf.Sin(t * 10f), 0.85f, 0.2f);
                pose.Lean = new Vector3(0f, 0f, 4f);
                pose.Head = new Vector3(-6f, 0f, 9f * Mathf.Sin(t * 5f));
                break;
            case Emote.Laugh:
                float shake = Mathf.Sin(t * 20f);
                pose.HandR = pose.HandL = new Vector3(-0.3f, -0.5f, 0.6f);
                pose.Lean = new Vector3(4f + 14f * Mathf.Sin(t * 2.4f) + 3f * shake, 0f, 0f);
                pose.Head = new Vector3(-20f + 7f * shake, 0f, 5f * Mathf.Sin(t * 3f));
                pose.Hips = new Vector3(0f, -0.1f + 0.03f * shake, 0f);
                break;
        }
        return pose;
    }

    // Для тварини на чотирьох лапах. Hips - у частках її зросту
    public static EmotePose Animal(Emote emote, float t)
    {
        DanceClip dance = DanceClip.Of(emote);
        if (dance != null) return Dancing(dance.At(t));

        var pose = new EmotePose();
        switch (emote)
        {
            case Emote.Wave:
                pose.Rear = 0.45f + 0.12f * Mathf.Sin(t * 10f);
                pose.Head = new Vector3(0f, 0f, 16f * Mathf.Sin(t * 5f));
                break;
            case Emote.Laugh:
                pose.Lean = new Vector3(4f * Mathf.Sin(t * 20f), 0f, 5f * Mathf.Sin(t * 3f));
                pose.Head = new Vector3(-26f + 9f * Mathf.Sin(t * 20f), 0f, 0f);
                break;
        }
        return pose;
    }

    // Той самий танець по-тваринному: передні лапи чи крила - за руками танцюриста, задні - за ногами
    private static EmotePose Dancing(DancePose dance)
    {
        Vector3 facing = dance.Torso * Vector3.forward;
        float turn = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        Vector3 lean = Signed((Quaternion.Euler(0f, -turn, 0f) * dance.Torso).eulerAngles);
        float armR = Mathf.InverseLerp(-0.75f, 0.7f, dance.ArmR.Height);
        float armL = Mathf.InverseLerp(-0.75f, 0.7f, dance.ArmL.Height);
        // Пружинить у такт, а підстрибує тоді, коли танцюрист відірвав від землі обидві ноги
        float bounce = Mathf.Clamp(dance.Hips.y + 0.3f, 0f, 0.5f) * 0.14f;
        float jump = Mathf.Clamp(Mathf.Min(dance.LegR.Foot.y, dance.LegL.Foot.y), 0f, 0.8f) * 0.5f;
        return new EmotePose
        {
            Hips = new Vector3(dance.Hips.x * 0.7f, bounce + jump, dance.Hips.z * 0.5f),
            Lean = new Vector3(Mathf.Clamp(lean.x * 0.35f, -14f, 14f), 0f, Mathf.Clamp(lean.z, -18f, 18f)),
            Turn = turn,
            Head = Vector3.Scale(Signed(dance.Head.eulerAngles), new Vector3(0.9f, 1.1f, 1.2f)) + new Vector3(0f, 0f, lean.z * 0.6f),
            // Обидві руки вгорі - стає на задні лапи
            Rear = Mathf.SmoothStep(0f, 1f, Mathf.Min(armR, armL)) * 0.55f,
            PawR = armR,
            PawL = armL,
            StepR = Step(dance.LegR),
            StepL = Step(dance.LegL)
        };
    }

    private static float Step(DanceLeg leg) => Mathf.Clamp(-leg.Foot.z * 45f - leg.Foot.y * 40f, -55f, 55f);

    private static Vector3 Signed(Vector3 angles)
    {
        return new Vector3(Mathf.DeltaAngle(0f, angles.x), Mathf.DeltaAngle(0f, angles.y), Mathf.DeltaAngle(0f, angles.z));
    }
}
