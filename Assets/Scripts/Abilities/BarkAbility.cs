using UnityEngine;

// Собака: гучний гавкіт оглушує всіх довкола
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Stunning bark")]
public class BarkAbility : Ability
{
    public float radius = 9f;
    public float stunTime = 2.5f;

    public override void Begin(Pl_ability user)
    {
        user.MarkAttack();
        Vector3 center = user.transform.position;
        ShowWave(center);
        foreach (Blast.Target target in Blast.Find(center, radius, user.Health))
        {
            if (!target.Health.TryGetComponent(out IAffected affected)) continue;
            affected.Stun(stunTime);
            effects.Stars(target.Health, stunTime);
        }
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowWave(body.transform.position);

    private void ShowWave(Vector3 center)
    {
        effects.Rings(center, radius, new Color(1f, 0.95f, 0.75f, 0.9f));
        AnimalNpc.ScareAround(center, radius * 2.5f);
    }
}
