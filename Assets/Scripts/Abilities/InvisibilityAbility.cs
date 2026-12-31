using UnityEngine;

// Кіт: стає невидимим. Власник бачить себе прозорим.
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Invisibility")]
public class InvisibilityAbility : Ability
{
    public Material ghost;

    public override void Begin(Pl_ability user)
    {
        user.Status.Invisible = true;
        user.gameObject.AddComponent<GhostLook>().Cover(ghost);
        effects.Burst(user.transform.position, Vector3.up, new Color(0.75f, 0.85f, 1f, 0.6f), 30, 3f, 0.3f, 0.6f, 0f, 90f);
    }

    public override void End(Pl_ability user)
    {
        user.Status.Invisible = false;
        if (user.TryGetComponent(out GhostLook look)) look.Remove();
    }
}
