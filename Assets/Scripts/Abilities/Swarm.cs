using UnityEngine;

// Рій у польоті, а потім навколо цілі. Без власника лише показує
public class Swarm : MonoBehaviour
{
    private const int Count = 11;
    private const float StingInterval = 0.5f;
    private const float MaxFlight = 5f;

    private readonly Transform[] bees = new Transform[Count];
    private SwarmAbility data;
    private Pl_ability owner;
    private Health target;
    private Collider shape;
    private float stinging;
    private float flight;
    private float stingTimer;

    public static void Send(SwarmAbility data, Pl_ability owner, Health target, Vector3 from)
    {
        var holder = new GameObject("Swarm");
        holder.transform.position = from;
        Swarm swarm = holder.AddComponent<Swarm>();
        swarm.data = data;
        swarm.owner = owner;
        swarm.target = target;
        for (int i = 0; i < Count; i++) swarm.bees[i] = Instantiate(data.bee, holder.transform).transform;

        var sound = holder.AddComponent<AudioSource>();
        sound.clip = data.buzz;
        sound.loop = true;
        sound.spatialBlend = 1f;
        sound.minDistance = 2f;
        sound.maxDistance = 25f;
        sound.rolloffMode = AudioRolloffMode.Linear;
        sound.dopplerLevel = 0f;
        sound.Play();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (target == null || target.IsDead || stinging > data.stingTime || flight > MaxFlight)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 middle = Middle();
        bool near = (middle - transform.position).sqrMagnitude < 1f;
        transform.position = Vector3.MoveTowards(transform.position, middle, data.speed * dt);
        if (near || stinging > 0f) stinging += dt;
        else flight += dt;
        MoveBees(stinging > 0f ? 0.65f : 0.4f);

        if (!near || owner == null) return;
        stingTimer -= dt;
        if (stingTimer > 0f) return;
        stingTimer = StingInterval;
        float amount = data.damage * StingInterval;
        bool killed = target.TakeDamage(amount, middle, Vector3.ProjectOnPlane(middle - owner.transform.position, Vector3.up).normalized);
        owner.ReportHit(amount * (1f - target.Absorb), killed);
    }

    // Гравець перетворюється, тож увімкнений колайдер щоразу інший
    private Vector3 Middle()
    {
        if (shape == null || !shape.enabled || !shape.gameObject.activeInHierarchy)
        {
            shape = null;
            foreach (Collider part in target.GetComponentsInChildren<Collider>())
                if (part.enabled) { shape = part; break; }
        }
        return shape != null ? shape.bounds.center : target.transform.position;
    }

    private void MoveBees(float spread)
    {
        for (int i = 0; i < Count; i++)
        {
            float t = Time.time * (3.2f + i % 4 * 0.5f) + i * 1.7f;
            var place = new Vector3(Mathf.Sin(t) * spread, Mathf.Sin(t * 1.37f + i) * spread * 0.7f, Mathf.Cos(t * 0.9f + i * 0.6f) * spread);
            Vector3 way = place - bees[i].localPosition;
            bees[i].localPosition = place;
            way.y *= 0.3f;
            if (way.sqrMagnitude > 0.000001f) bees[i].localRotation = Quaternion.Slerp(bees[i].localRotation, Quaternion.LookRotation(way), 0.3f);
        }
    }
}
