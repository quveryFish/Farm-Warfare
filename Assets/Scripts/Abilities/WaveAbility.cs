using UnityEngine;

// Кит: хвиля води довкола відкидає ворогів
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Wave")]
public class WaveAbility : Ability
{
    private static readonly Color Water = new Color(0.45f, 0.78f, 1f, 0.9f);

    public float radius = 9f;
    public float damage = 20f;
    public float pushSpeed = 13f;
    public float pushLift = 7f;

    public override void Begin(Pl_ability user)
    {
        user.MarkAttack();
        Vector3 center = user.transform.position;
        ShowWave(center);
        foreach (Blast.Target target in Blast.Find(center, radius, user.Health))
        {
            Vector3 away = Vector3.ProjectOnPlane(target.Point - center, Vector3.up).normalized;
            bool killed = target.Health.TakeDamage(damage, target.Point, away);
            user.ReportHit(damage * (1f - target.Health.Absorb), killed);
            if (!killed && target.Health.TryGetComponent(out IAffected affected)) affected.Push(away * pushSpeed + Vector3.up * pushLift);
        }
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowWave(body.transform.position);

    private void ShowWave(Vector3 center)
    {
        effects.Rings(center, radius, Water);
        Vector3 ground = center + Vector3.down * 0.7f;
        // Фонтан із дихала і бризки на всі боки
        effects.Burst(center + Vector3.up * 0.6f, Vector3.up, Water, 120, 13f, 0.28f, 1.2f, 1.4f, 14f);
        for (int i = 0; i < 10; i++)
        {
            Vector3 side = Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward;
            effects.Burst(ground + side, side + Vector3.up * 0.5f, Water, 26, 11f, 0.32f, 0.8f, 1.3f, 22f);
        }
        AnimalNpc.ScareAround(center, radius * 2f);
    }
}
