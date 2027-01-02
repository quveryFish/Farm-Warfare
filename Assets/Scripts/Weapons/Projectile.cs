using UnityEngine;

// Стріла або граната в польоті. Шкоду рахує лише той, хто стріляв, в інших вона тільки для вигляду
public class Projectile : ThrownShape
{
    private const float FromMuzzleTime = 0.15f;
    private const float StuckTime = 12f;

    private WeaponData data;
    private Pl_weapons owner;
    private Transform model;
    private Vector3 offset;
    private float boost;

    protected override float Gravity => data.projectileGravity;
    protected override float Radius => data.blastRadius > 0f ? 0.06f : 0.03f;

    // Летить з ока, куди й ціляться, а на вигляд вилітає з muzzle. data - ассет, бо копія гравця зникає разом із життям
    public static void Launch(WeaponData data, Pl_weapons owner, Rigidbody thrower, Vector3 from, Vector3 velocity, Vector3 muzzle, float boost)
    {
        Projectile shot = Launch<Projectile>(thrower, from, velocity, new GameObject());
        shot.data = data;
        shot.owner = owner;
        shot.boost = boost;
        shot.offset = muzzle - from;
        shot.model = Instantiate(data.projectile, shot.transform).transform;
        shot.Turn(0f);
    }

    protected override void Turn(float dt)
    {
        transform.rotation = Quaternion.LookRotation(Velocity);
        model.position = transform.position + offset * Mathf.Clamp01(1f - Age / FromMuzzleTime);
    }

    protected override void Land(Vector3 point)
    {
        if (data.blastRadius > 0f)
        {
            if (owner != null) owner.ExplodeHit(data, point, boost);
            Explode(point);
            return;
        }
        if (Struck == null) return;
        Vector3 direction = Velocity.normalized;
        bool alive = Struck.GetComponentInParent<Health>() != null;
        if (owner != null) owner.ProjectileHit(data, Struck, point, direction, boost);
        if (alive) return;

        // Лишається стирчати в стіні
        model.SetParent(null, true);
        model.position = point - direction * 0.08f;
        Destroy(model.gameObject, StuckTime);
    }

    private void Explode(Vector3 point)
    {
        AbilityEffects effects = data.effects;
        effects.Burst(point, Vector3.up, new Color(1f, 0.55f, 0.12f), 50, 11f, 0.28f, 0.45f, 0.4f, 85f);
        effects.Burst(point, Vector3.up, new Color(0.16f, 0.14f, 0.12f), 45, 6f, 0.45f, 1f, 0.2f, 85f);
        effects.Flash(point, new Color(1f, 0.75f, 0.35f, 1f), data.blastRadius * 2f, 0.22f);
        effects.Play(data.explosion, point, 1f, 90f);
        AnimalNpc.ScareAround(point, 30f);
    }
}