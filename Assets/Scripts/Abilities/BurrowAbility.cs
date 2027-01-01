using UnityEngine;

// Кролик: нора під ногами й друга там, куди дивиться. Заходиш в одну - виходиш з іншої
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Burrow")]
public class BurrowAbility : Ability
{
    public float range = 24f;
    public GameObject hole;
    public AudioClip hop;

    public override bool CanUse(Pl_ability user)
    {
        Ray aim = user.Aim();
        return FindEnds(aim, out RaycastHit near, out RaycastHit far) && HasRoom(far.point) && (far.point - near.point).magnitude > 3f;
    }

    public override void Begin(Pl_ability user) => user.Made = Dig(user.Aim(), user.transform, user.Move);
    public override void ShowUse(RemoteBody body, Ray aim) => body.Made = Dig(aim, body.transform, null);

    private GameObject Dig(Ray aim, Transform rabbit, Pl_move move)
    {
        return FindEnds(aim, out RaycastHit near, out RaycastHit far) ? Burrow.Dig(this, near, far, rabbit, move) : null;
    }

    // Рахуємо лише за променем і картою, тож нори в усіх гравців на тих самих місцях
    private bool FindEnds(Ray aim, out RaycastHit near, out RaycastHit far)
    {
        far = default;
        if (!Scenery.Raycast(aim.origin, Vector3.down, 6f, out near)) return false;
        Vector3 point = aim.origin + aim.direction * range;
        if (Scenery.Raycast(aim.origin, aim.direction, range, out far))
        {
            if (far.normal.y > 0.75f) return true;
            // Дивиться в стіну - нора перед нею
            point = far.point + far.normal * 0.9f;
        }
        return Scenery.Raycast(point, Vector3.down, 40f, out far) && far.normal.y > 0.75f;
    }

    private static bool HasRoom(Vector3 ground)
    {
        foreach (Collider item in Physics.OverlapCapsule(ground + Vector3.up * 0.75f, ground + Vector3.up * 1.5f, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (Scenery.IsPart(item)) return false;
        return true;
    }
}
