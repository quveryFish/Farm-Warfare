using UnityEngine;

// Півень: швидше стріляє й перезаряджає
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Rally")]
public class RallyAbility : Ability
{
    public float haste = 1.5f;
    public Color aura = new Color(1f, 0.75f, 0.2f, 0.9f);

    public override void Begin(Pl_ability user)
    {
        user.Weapons.Haste = haste;
        ShowCall(user.transform.position);
    }

    public override void End(Pl_ability user) => user.Weapons.Haste = 1f;
    public override void ShowUse(RemoteBody body, Ray aim) => ShowCall(body.transform.position);

    public override void ShowActive(RemoteBody body, bool active)
    {
        if (active) body.Made = Aura.Show(body.transform, effects, aura);
    }

    private void ShowCall(Vector3 center) => effects.Rings(center, 5f, aura);
}
