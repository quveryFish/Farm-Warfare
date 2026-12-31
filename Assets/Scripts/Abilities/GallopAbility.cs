using UnityEngine;

// Кінь: біжить удвічі швидше і збиває всіх на шляху
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Gallop")]
public class GallopAbility : Ability
{
    public float speedBoost = 2f;
    public float damage = 45f;
    [Tooltip("Повільніше за це кінь нікого не збиває, м/с")]
    public float minSpeed = 6f;
    public float reach = 1.1f;
    public float pushSpeed = 8f;
    public float stunTime = 0.6f;

    public override void Begin(Pl_ability user)
    {
        user.Move.Boost = speedBoost;
    }

    public override void Tick(Pl_ability user)
    {
        Vector3 velocity = user.Body.linearVelocity;
        velocity.y = 0f;
        if (velocity.magnitude < minSpeed) return;

        Vector3 forward = velocity.normalized;
        Vector3 center = user.Body.position + forward * 0.6f;
        foreach (Blast.Target target in Blast.Find(center, reach, user.Health))
        {
            // Одну ціль за одну здібність збиваємо раз, а далі пробігаємо крізь неї
            if (!user.Touch(target.Health)) continue;
            user.MarkAttack();
            bool killed = target.Health.TakeDamage(damage, target.Point, forward);
            user.ReportHit(damage * (1f - target.Health.Absorb), killed);
            if (!killed && target.Health.TryGetComponent(out IAffected affected))
            {
                affected.Stun(stunTime);
                affected.Push(forward * pushSpeed);
            }
            effects.Burst(target.Point, forward, new Color(0.75f, 0.6f, 0.42f), 25, 6f, 0.2f, 0.5f, 0.6f, 60f);
        }
    }

    public override void End(Pl_ability user)
    {
        user.Move.Boost = 1f;
    }
}
