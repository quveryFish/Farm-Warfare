using UnityEngine;

// Коза: ривок рогами вперед, що відкидає всіх на шляху
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Ram")]
public class RamAbility : Ability
{
    public float speed = 21f;
    public float damage = 45f;
    public float reach = 1.3f;
    public float pushSpeed = 13f;
    public float pushLift = 5f;
    public float stunTime = 0.5f;

    public override void Begin(Pl_ability user)
    {
        user.Move.StartDash(Vector3.ProjectOnPlane(user.Aim().direction, Vector3.up).normalized * speed);
        ShowDust(user.transform.position);
    }

    public override void Tick(Pl_ability user)
    {
        Vector3 forward = Vector3.ProjectOnPlane(user.Body.linearVelocity, Vector3.up).normalized;
        foreach (Blast.Target target in Blast.Find(user.Body.position + forward * 0.5f, reach, user.Health))
        {
            if (!user.Touch(target.Health)) continue;
            user.MarkAttack();
            bool killed = target.Health.TakeDamage(damage, target.Point, forward);
            user.ReportHit(damage * (1f - target.Health.Absorb), killed);
            effects.Burst(target.Point, forward, new Color(1f, 0.92f, 0.75f), 30, 8f, 0.2f, 0.5f, 0.5f, 65f);
            if (killed || !target.Health.TryGetComponent(out IAffected affected)) continue;
            affected.Stun(stunTime);
            affected.Push(forward * pushSpeed + Vector3.up * pushLift);
        }
    }

    public override void End(Pl_ability user) => user.Move.StopDash();
    public override void ShowUse(RemoteBody body, Ray aim) => ShowDust(body.transform.position);

    private void ShowDust(Vector3 point)
    {
        effects.Burst(point + Vector3.down * 0.8f, Vector3.up, new Color(0.72f, 0.6f, 0.44f), 30, 5f, 0.3f, 0.8f, 0.3f, 80f);
    }
}
