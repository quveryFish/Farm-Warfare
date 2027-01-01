using UnityEngine;

// Яйце в польоті
public class EggGrenade : MonoBehaviour
{
    private const float Gravity = 14f;
    private const float Radius = 0.09f;
    private const float MaxLife = 6f;

    private static readonly RaycastHit[] Hits = new RaycastHit[16];
    private static readonly Color Yolk = new Color(1f, 0.72f, 0.08f);
    private static readonly Color Shell = new Color(1f, 0.95f, 0.86f);

    private EggAbility data;
    private Pl_ability owner;
    private Rigidbody thrower;
    private bool harmless;
    private Vector3 velocity;
    private float age;

    public static void Launch(EggAbility data, Pl_ability owner, Rigidbody thrower, Vector3 position, Vector3 velocity)
    {
        GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shape.name = "EggGrenade";
        DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.position = position;
        shape.transform.localScale = new Vector3(0.17f, 0.23f, 0.17f);
        shape.GetComponent<Renderer>().sharedMaterial = data.shell;
        var egg = shape.AddComponent<EggGrenade>();
        egg.data = data;
        egg.owner = owner;
        egg.thrower = thrower;
        egg.harmless = owner == null;
        egg.velocity = velocity;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        velocity += Vector3.down * (Gravity * dt);
        Vector3 step = velocity * dt;
        if (Hit(step, out Vector3 point) || age > MaxLife)
        {
            Explode(point);
            return;
        }
        transform.position += step;
        transform.Rotate(540f * dt, 90f * dt, 0f);
    }

    private bool Hit(Vector3 step, out Vector3 point)
    {
        point = transform.position;
        float nearest = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(transform.position, Radius, step.normalized, Hits, step.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (thrower != null && Hits[i].rigidbody == thrower || Hits[i].distance >= nearest) continue;
            nearest = Hits[i].distance;
            // Точка трохи перед поверхнею, щоб стіна не затулила вибух від самої себе
            point = transform.position + step.normalized * Mathf.Max(nearest - 0.05f, 0f);
        }
        return nearest < float.MaxValue;
    }

    private void Explode(Vector3 point)
    {
        if (!harmless) Hurt(point);
        Show(point);
        Destroy(gameObject);
    }

    private void Hurt(Vector3 point)
    {
        float total = 0f;
        bool killed = false;
        foreach (Blast.Target target in Blast.Find(point, data.radius, owner != null ? owner.Health : null))
        {
            float damage = data.damage * Mathf.Lerp(1f, data.edgeDamage, target.Distance / data.radius);
            total += damage * (1f - target.Health.Absorb);
            Vector3 away = (target.Point - point).normalized;
            killed |= target.Health.TakeDamage(damage, target.Point, away);
        }
        if (owner != null && total > 0f) owner.ReportHit(total, killed);
    }

    private void Show(Vector3 point)
    {
        AbilityEffects effects = data.effects;
        effects.Burst(point, Vector3.up, Shell, 45, 9f, 0.12f, 0.7f, 1.6f, 75f);
        effects.Burst(point, Vector3.up, Yolk, 60, 7f, 0.2f, 0.6f, 1.2f, 80f);
        effects.Flash(point, new Color(1f, 0.85f, 0.45f, 1f), data.radius * 1.7f, 0.25f);
        if (Physics.Raycast(point, velocity.normalized, out RaycastHit wall, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && wall.rigidbody == null)
            effects.Splat(wall.point, wall.normal, Yolk, 1.6f, 12f);
        effects.Play(data.explosion, point, 1f, 45f);
        AnimalNpc.ScareAround(point, 25f);
    }
}
