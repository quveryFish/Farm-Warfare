using UnityEngine;

// Їжак: котиться клубком. Стріляти не може, зате половина шкоди летить назад
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Curl")]
public class CurlAbility : Ability
{
    [Range(0f, 1f)] public float absorb = 0.5f;
    [Range(0f, 1f)] public float reflect = 0.5f;
    public float speedBoost = 1.35f;
    public GameObject ball;

    public override void Begin(Pl_ability user)
    {
        user.Health.Absorb = absorb;
        user.Health.Reflect = reflect;
        user.Move.Boost = speedBoost;
        user.Weapons.Locked = true;
        user.Disguise.SetCurled(true);
        user.Made = CurlBall.Show(ball, user.transform);
    }

    public override void End(Pl_ability user)
    {
        user.Health.Absorb = user.Health.Reflect = 0f;
        user.Move.Boost = 1f;
        user.Disguise.SetCurled(false);
        user.Weapons.Locked = false;
    }

    public override void ShowActive(RemoteBody body, bool active)
    {
        body.Health.Absorb = active ? absorb : 0f;
        body.SetHidden(active);
        if (active) body.Made = CurlBall.Show(ball, body.transform);
    }
}
