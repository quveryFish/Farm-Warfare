using UnityEngine;

// Гусак: вириває зброю в того, хто поруч. Якийсь час той має лише ніж
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Peck")]
public class PeckAbility : Ability
{
    public float range = 5.5f;
    [Tooltip("Половина кута, в якому шукає ціль")]
    public float angle = 40f;
    public float damage = 15f;
    public float disarmTime = 3f;
    public float pushSpeed = 5f;

    public override bool CanUse(Pl_ability user) => Blast.FindAimed(user.Aim(), range, angle, user.Health, out _);

    public override void Begin(Pl_ability user)
    {
        Ray aim = user.Aim();
        user.MarkAttack();
        ShowBite(aim);
        if (!Blast.FindAimed(aim, range, angle, user.Health, out Blast.Target target)) return;
        Vector3 away = Vector3.ProjectOnPlane(aim.direction, Vector3.up).normalized;
        bool killed = target.Health.TakeDamage(damage, target.Point, away);
        user.ReportHit(damage * (1f - target.Health.Absorb), killed);
        effects.Burst(target.Point, Vector3.up, Color.white, 35, 4f, 0.2f, 1.1f, 0.4f, 85f);
        if (killed || !target.Health.TryGetComponent(out IAffected affected)) return;
        affected.Disarm(disarmTime);
        affected.Push(away * pushSpeed);
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowBite(aim);

    private void ShowBite(Ray aim)
    {
        effects.Burst(aim.origin, aim.direction, Color.white, 30, 9f, 0.18f, 0.6f, 0.4f, 22f);
        AnimalNpc.ScareAround(aim.origin, 10f);
    }
}
