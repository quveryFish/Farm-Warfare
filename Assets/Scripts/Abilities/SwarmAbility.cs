using UnityEngine;

// Бджола: рій летить за ціллю й жалить. Чи це справжня тварина, чи гравець, він не розрізняє
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Swarm")]
public class SwarmAbility : Ability
{
    public float range = 30f;
    [Tooltip("Половина кута, в якому шукає ціль")]
    public float angle = 14f;
    public float speed = 13f;
    [Tooltip("Скільки секунд жалить")]
    public float stingTime = 4f;
    [Tooltip("Шкода за секунду")]
    public float damage = 14f;
    public GameObject bee;
    public AudioClip buzz;

    public override bool CanUse(Pl_ability user) => Blast.FindAimed(user.Aim(), range, angle, user.Health, out _);

    public override void Begin(Pl_ability user)
    {
        user.MarkAttack();
        Send(user.Aim(), user.Health, user);
    }

    public override void ShowUse(RemoteBody body, Ray aim) => Send(aim, body.Health, null);

    private void Send(Ray aim, Health sender, Pl_ability owner)
    {
        if (Blast.FindAimed(aim, range, angle, sender, out Blast.Target target)) Swarm.Send(this, owner, target.Health, aim.origin);
    }
}
