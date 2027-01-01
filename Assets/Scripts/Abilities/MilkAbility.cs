using UnityEngine;

// Корова: один широкий сплеск молока. Кому він потрапив в очі, бачить пляму на пів екрана.
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Milk splash")]
public class MilkAbility : Ability
{
    public float range = 10f;
    [Tooltip("Половина кута сплеску")]
    public float angle = 28f;
    public float blindTime = 5f;

    public override void Begin(Pl_ability user)
    {
        Ray aim = user.Aim();
        user.MarkAttack();
        ShowSplash(aim);

        foreach (Blast.Target target in Blast.Find(aim.origin, range, user.Health))
        {
            bool inFront = Vector3.Angle(aim.direction, target.Point - aim.origin) < angle || target.Distance < 1f;
            if (!inFront || !target.Health.TryGetComponent(out IAffected affected)) continue;
            affected.Blind(blindTime);
            effects.Burst(target.Point, -aim.direction, Color.white, 30, 3f, 0.16f, 0.6f, 1f, 70f);
        }
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowSplash(aim);

    private void ShowSplash(Ray aim)
    {
        effects.Burst(aim.origin, aim.direction, Color.white, 170, 17f, 0.2f, 0.75f, 1f, angle * 0.8f);
        effects.Burst(aim.origin, aim.direction, Color.white, 60, 11f, 0.34f, 0.6f, 1f, angle * 0.6f);

        // Плями на стінах і землі
        Quaternion turn = Quaternion.LookRotation(aim.direction);
        for (int i = 0; i < 14; i++)
        {
            Vector2 side = Random.insideUnitCircle * Mathf.Tan(angle * Mathf.Deg2Rad);
            Vector3 direction = turn * new Vector3(side.x, side.y - 0.12f, 1f).normalized;
            if (Physics.Raycast(aim.origin, direction, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null && hit.collider.GetComponentInParent<Health>() == null)
                effects.Splat(hit.point, hit.normal, Color.white, Random.Range(0.6f, 1.5f), 10f);
        }
    }
}
