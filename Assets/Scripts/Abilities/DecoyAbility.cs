using UnityEngine;

// Лис: копія біжить уперед і зникає від першого влучання
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Decoy")]
public class DecoyAbility : Ability
{
    public float life = 6f;
    [Tooltip("Швидкість озброєної копії. Тварина біжить як звичайно")]
    public float armedSpeed = 8f;
    public AudioClip pop;

    public override void Begin(Pl_ability user)
    {
        bool armed = user.Disguise.IsArmed;
        int slot = user.Disguise.HeldSlot;
        Decoy.Send(this, user.Weapons.Character, armed ? user.Weapons.SlotWeapon(slot) : null, user.Weapons.SlotMods(slot), user.Body, user.Aim());
    }

    public override void ShowUse(RemoteBody body, Ray aim)
    {
        Decoy.Send(this, body.Character, body.IsArmed ? body.HeldWeapon : null, body.HeldMods, body.Body, aim);
    }
}
