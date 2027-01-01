using UnityEngine;

// Качка: летить туди, куди дивиться
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Flight")]
public class FlightAbility : Ability
{
    public float speed = 9f;
    [Tooltip("Поштовх угору на старті, м/с")]
    public float lift = 6f;

    public override void Begin(Pl_ability user)
    {
        user.Move.StartFlight(speed, lift);
        ShowTakeOff(user.transform.position);
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowTakeOff(body.transform.position);

    private void ShowTakeOff(Vector3 point)
    {
        effects.Burst(point, Vector3.up, new Color(0.9f, 0.88f, 0.82f), 25, 4f, 0.16f, 1.1f, 0.35f, 90f);
    }

    public override void End(Pl_ability user)
    {
        user.Move.StopFlight();
    }
}
