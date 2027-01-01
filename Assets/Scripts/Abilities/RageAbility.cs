using UnityEngine;

// Бик: що менше здоров'я, то сильніше б'є
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Rage")]
public class RageAbility : Ability
{
    [Tooltip("У скільки разів більша шкода з повним здоров'ям")]
    public float calm = 1.15f;
    [Tooltip("І коли здоров'я майже немає")]
    public float furious = 2f;
    public Color aura = new Color(1f, 0.15f, 0.08f, 0.9f);

    public override void Begin(Pl_ability user)
    {
        ShowRoar(user.transform.position);
        Tick(user);
    }

    public override void Tick(Pl_ability user)
    {
        user.Weapons.DamageBoost = Mathf.Lerp(furious, calm, user.Health.Current / user.Health.Max);
    }

    public override void End(Pl_ability user) => user.Weapons.DamageBoost = 1f;
    public override void ShowUse(RemoteBody body, Ray aim) => ShowRoar(body.transform.position);

    public override void ShowActive(RemoteBody body, bool active)
    {
        if (active) body.Made = Aura.Show(body.transform, effects, aura);
    }

    private void ShowRoar(Vector3 center)
    {
        effects.Rings(center, 6f, aura);
        AnimalNpc.ScareAround(center, 18f);
    }
}
