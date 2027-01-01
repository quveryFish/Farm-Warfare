using System.Collections.Generic;
using UnityEngine;

// Стани, що приходять мережею нерівно. Показуємо їх із невеликою затримкою,
// зате рух плавний, навіть коли якийсь пакет запізнився чи загубився.
public class SnapshotBuffer<T>
{
    private const float Delay = 0.12f;

    private readonly List<float> times = new List<float>();
    private readonly List<T> states = new List<T>();
    private float clock;

    // time - годинник того, хто надіслав
    public void Add(float time, T state)
    {
        if (times.Count > 0 && time <= times[times.Count - 1]) return;
        if (times.Count == 0) clock = time - Delay;
        times.Add(time);
        states.Add(state);
    }

    public bool Sample(float dt, out T from, out T to, out float t)
    {
        from = to = default;
        t = 0f;
        if (times.Count == 0) return false;

        // Поволі підлаштовуємося під чужий годинник, а після довгої паузи стрибаємо
        clock += dt;
        float behind = times[times.Count - 1] - Delay - clock;
        clock += Mathf.Abs(behind) > 0.5f ? behind : behind * Mathf.Min(dt * 2f, 1f);

        while (times.Count > 2 && times[1] <= clock)
        {
            times.RemoveAt(0);
            states.RemoveAt(0);
        }
        from = states[0];
        to = from;
        if (times.Count == 1) return true;
        to = states[1];
        t = Mathf.InverseLerp(times[0], times[1], clock);
        return true;
    }
}