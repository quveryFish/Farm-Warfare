using UnityEngine;

public enum WeaponType { Automatic, Shotgun, Rifle, Pistol, Knife }

// Як рухаються частини зброї під час стрільби та перезарядки
public enum WeaponMechanism { Automatic, Pistol, Pump, BoltAction, Revolver, Melee }

// Характеристики однієї зброї. Нова зброя: Create > Farm Warfare > Weapon
[CreateAssetMenu(menuName = "Farm Warfare/Weapon", fileName = "NewWeapon")]
public class WeaponData : ScriptableObject
{
    public string displayName = "Зброя";
    public WeaponType type;
    public WeaponMechanism mechanism;
    [Tooltip("Префаб моделі з дочірніми об'єктами Muzzle (дуло) і Sight (приціл)")]
    public GameObject model;

    [Header("Шкода")]
    [Tooltip("За одну кулю, дробину або удар")]
    public float damage = 25f;
    public float headMultiplier = 1.5f;
    [Tooltip("Для ножа - довжина удару")]
    public float range = 200f;
    [Tooltip("З цієї відстані шкода починає падати")]
    public float falloffStart = 25f;
    public float falloffEnd = 60f;
    [Range(0f, 1f)] public float minDamageFactor = 0.5f;

    [Header("Стрільба")]
    public bool automatic;
    public float roundsPerMinute = 600f;
    [Min(1)] public int pellets = 1;

    [Header("Розкид, градуси")]
    public float hipSpread = 2.5f;
    public float aimSpread = 0.2f;
    [Tooltip("Додається на повній швидкості бігу, а в повітрі подвоюється")]
    public float moveSpread = 2f;

    [Header("Віддача, градуси")]
    public float recoilUp = 0.5f;
    public float recoilSide = 0.2f;

    [Header("Набої")]
    public int magazineSize = 30;
    public int reserveAmmo = 120;
    [Tooltip("Уся перезарядка, а для дробовиків по одному - час на набій")]
    public float reloadTime = 2.2f;
    public bool reloadOneByOne;

    [Header("Поведінка")]
    public float equipTime = 0.45f;
    public float aimTime = 0.2f;
    public float aimFov = 65f;
    [Tooltip("Оптика на весь екран")]
    public bool scoped;
    public float moveSpeedMultiplier = 1f;

    [Header("Положення в руках")]
    public Vector3 hipPosition = new Vector3(0.2f, -0.22f, 0.4f);
    [Tooltip("Відстань від ока до прицілу")]
    public float aimDistance = 0.25f;

    public bool IsMelee => type == WeaponType.Knife;
    public float SecondsPerShot => 60f / roundsPerMinute;

    public float DamageAt(float distance)
    {
        if (IsMelee) return damage;
        return damage * Mathf.Lerp(1f, minDamageFactor, Mathf.InverseLerp(falloffStart, falloffEnd, distance));
    }
}
