using System.Collections.Generic;
using UnityEngine;

// Шукає всіх живих довкола точки: для вибуху, гавкоту, молока й тарану. Стіни захищають.
public static class Blast
{
    public readonly struct Target
    {
        public readonly Health Health;
        public readonly Vector3 Point;
        public readonly float Distance;

        public Target(Health health, Vector3 point, float distance)
        {
            Health = health;
            Point = point;
            Distance = distance;
        }
    }

    private static readonly Collider[] Found = new Collider[1024];
    private static readonly RaycastHit[] Hits = new RaycastHit[32];

    public static List<Target> Find(Vector3 center, float radius, Health except)
    {
        var targets = new List<Target>();
        int count = Physics.OverlapSphereNonAlloc(center, radius, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Health health = Found[i].GetComponentInParent<Health>();
            if (health == null || health == except || health.IsDead) continue;

            // У тварини кілька колайдерів, рахуємо найближчий, до якого немає перешкод
            Bounds bounds = Found[i].bounds;
            float distance = Vector3.Distance(center, bounds.ClosestPoint(center));
            int known = targets.FindIndex(target => target.Health == health);
            if (known >= 0 && targets[known].Distance <= distance) continue;
            if (Blocked(center, bounds.center)) continue;

            var found = new Target(health, bounds.center, distance);
            if (known >= 0) targets[known] = found;
            else targets.Add(found);
        }
        return targets;
    }

    // Шкода від вибуху, найбільша в центрі. Повертає, скільки її отримали всі разом
    public static float Hurt(Vector3 center, float radius, float damage, float edgeDamage, Health except, out bool killed)
    {
        float total = 0f;
        killed = false;
        foreach (Target target in Find(center, radius, except))
        {
            float part = damage * Mathf.Lerp(1f, edgeDamage, target.Distance / radius);
            total += part * (1f - target.Health.Absorb);
            killed |= target.Health.TakeDamage(part, target.Point, (target.Point - center).normalized);
        }
        return total;
    }

    // Той, хто найближче до прицілу. Невидимих не помічає
    public static bool FindAimed(Ray aim, float range, float angle, Health except, out Target best)
    {
        best = default;
        float smallest = angle;
        foreach (Target target in Find(aim.origin, range, except))
        {
            if (target.Health.TryGetComponent(out RemoteBody body) && body.Hidden) continue;
            float off = Vector3.Angle(aim.direction, target.Point - aim.origin);
            if (off >= smallest) continue;
            smallest = off;
            best = target;
        }
        return best.Health != null;
    }

    private static bool Blocked(Vector3 from, Vector3 to)
    {
        Vector3 path = to - from;
        int count = Physics.RaycastNonAlloc(from, path.normalized, Hits, path.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Hits[i].collider.GetComponentInParent<Health>() == null) return true;
        return false;
    }
}
