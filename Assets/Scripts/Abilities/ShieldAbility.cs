using UnityEngine;

// Свиня: щит, що поглинає частину шкоди
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Shield")]
public class ShieldAbility : Ability
{
    [Range(0f, 1f)] public float absorb = 0.6f;
    public float size = 2.5f;
    public Material bubble;

    public override void Begin(Pl_ability user)
    {
        user.Health.Absorb = absorb;
        ShieldBubble.Show(user.transform, user.Health, bubble, size, duration);
    }

    public override void ShowActive(RemoteBody body, bool active)
    {
        body.Health.Absorb = active ? absorb : 0f;
        if (active) ShieldBubble.Show(body.transform, body.Health, bubble, size, duration);
    }

    public override void End(Pl_ability user)
    {
        user.Health.Absorb = 0f;
    }
}
