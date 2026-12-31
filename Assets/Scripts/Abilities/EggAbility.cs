using UnityEngine;

// Курка: граната-яйце, що вибухає від дотику
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Egg grenade")]
public class EggAbility : Ability
{
    public float damage = 70f;
    public float radius = 3.5f;
    [Tooltip("Яка частина шкоди лишається на краю вибуху")]
    [Range(0f, 1f)] public float edgeDamage = 0.3f;
    public float speed = 19f;
    public float lift = 2.5f;
    public Material shell;
    public AudioClip explosion;

    public override void Begin(Pl_ability user)
    {
        Ray aim = user.Aim();
        user.MarkAttack();
        EggGrenade.Launch(this, user, aim.origin, aim.direction * speed + Vector3.up * lift);
    }
}
