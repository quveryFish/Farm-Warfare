using UnityEngine;

// Яйце в польоті
public class EggGrenade : ThrownShape
{
    private static readonly Color Yolk = new Color(1f, 0.72f, 0.08f);
    private static readonly Color Shell = new Color(1f, 0.95f, 0.86f);

    private EggAbility data;
    private Pl_ability owner;
    private bool harmless;

    public static void Launch(EggAbility data, Pl_ability owner, Rigidbody thrower, Vector3 position, Vector3 velocity)
    {
        EggGrenade egg = Launch<EggGrenade>(thrower, position, velocity, new Vector3(0.17f, 0.23f, 0.17f), data.shell);
        egg.data = data;
        egg.owner = owner;
        egg.harmless = owner == null;
    }

    protected override void Land(Vector3 point)
    {
        if (!harmless) Hurt(point);
        Show(point);
    }

    private void Hurt(Vector3 point)
    {
        float total = Blast.Hurt(point, data.radius, data.damage, data.edgeDamage, owner != null ? owner.Health : null, out bool killed);
        if (owner != null && total > 0f) owner.ReportHit(total, killed);
    }

    private void Show(Vector3 point)
    {
        AbilityEffects effects = data.effects;
        effects.Burst(point, Vector3.up, Shell, 45, 9f, 0.12f, 0.7f, 1.6f, 75f);
        effects.Burst(point, Vector3.up, Yolk, 60, 7f, 0.2f, 0.6f, 1.2f, 80f);
        effects.Flash(point, new Color(1f, 0.85f, 0.45f, 1f), data.radius * 1.7f, 0.25f);
        if (Physics.Raycast(point, Velocity.normalized, out RaycastHit wall, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && wall.rigidbody == null)
            effects.Splat(wall.point, wall.normal, Yolk, 1.6f, 12f);
        effects.Play(data.explosion, point, 1f, 45f);
        AnimalNpc.ScareAround(point, 25f);
    }
}
