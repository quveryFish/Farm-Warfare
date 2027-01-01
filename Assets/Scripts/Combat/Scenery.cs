using UnityEngine;

// Промінь, що бачить лише карту: гравців, тварин і рухомі предмети пропускає.
// Тож у мережевій грі всі отримують ту саму точку.
public static class Scenery
{
    private static readonly RaycastHit[] Hits = new RaycastHit[64];

    public static bool Raycast(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
    {
        nearest = default;
        float best = float.MaxValue;
        int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (Hits[i].distance >= best || !IsPart(Hits[i].collider)) continue;
            best = Hits[i].distance;
            nearest = Hits[i];
        }
        return best < float.MaxValue;
    }

    public static bool IsPart(Collider item)
    {
        return item.attachedRigidbody == null && item.GetComponentInParent<Health>() == null;
    }
}
