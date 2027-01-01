using UnityEngine;

// Миша: стає меншою, тож по ній важко влучити
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Shrink")]
public class ShrinkAbility : Ability
{
    [Range(0.3f, 1f)] public float size = 0.5f;

    public override void Begin(Pl_ability user)
    {
        user.Move.Size = size;
        ShowPuff(user.transform.position);
    }

    public override void End(Pl_ability user) => user.Move.Size = 1f;
    public override void ShowUse(RemoteBody body, Ray aim) => ShowPuff(body.transform.position);
    public override void ShowActive(RemoteBody body, bool active) => body.Size = active ? size : 1f;

    private void ShowPuff(Vector3 point)
    {
        effects.Burst(point, Vector3.up, new Color(0.95f, 0.85f, 0.95f, 0.7f), 25, 3f, 0.22f, 0.5f, 0f, 89f);
    }
}
