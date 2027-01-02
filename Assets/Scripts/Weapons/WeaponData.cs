using UnityEngine;

public enum WeaponType { Automatic, Shotgun, Rifle, Pistol, Knife, Special }

// Три місця для зброї, які гравець заповнює в меню
public enum WeaponSlot { Main, Pistol, Melee }

// Як рухаються частини зброї під час стрільби та перезарядки
public enum WeaponMechanism { Automatic, Pistol, Pump, BoltAction, Revolver, Melee, Lever, Break, Crossbow }

// Удари ножем різноманітні, сокирою лише рубають, вилами лише колють
public enum MeleeStyle { Mixed, Chop, Thrust }

// Характеристики однієї зброї. Нова зброя: Create > Farm Warfare > Weapon
[CreateAssetMenu(menuName = "Farm Warfare/Weapon", fileName = "NewWeapon")]
public class WeaponData : ScriptableObject
{
    public string displayName = "Weapon";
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
    [Tooltip("Скільки пострілів за одне натискання. Темп стрільби діє всередині черги")]
    [Min(1)] public int burst = 1;
    public float burstPause = 0.2f;
    [Tooltip("Не лякає тварин і не дає спалаху")]
    public bool quiet;

    [Header("Снаряд, якщо зброя стріляє не кулями")]
    [Tooltip("Модель, що летить вістрям за віссю z")]
    public GameObject projectile;
    public float projectileSpeed = 60f;
    public float projectileGravity = 9f;
    [Tooltip("0 - не вибухає")]
    public float blastRadius;
    [Range(0f, 1f)] public float edgeDamage = 0.3f;
    public AudioClip explosion;
    public AbilityEffects effects;

    [Header("Ближній бій")]
    public MeleeStyle meleeStyle;
    [Tooltip("Як зброя нахилена в руці")]
    public Vector3 meleeAngles = new Vector3(-52f, -22f, 8f);
    public AudioClip hitSound;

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


    [Header("Звук")]
    public AudioClip shotSound;
    [Tooltip("Висота звуків перезарядки: важча зброя звучить нижче")]
    public float mechanicsPitch = 1f;

    [Header("Модифікації")]
    [Tooltip("Що можна поставити на цю зброю")]
    public AttachmentData[] attachments;

    [Header("Положення в руках")]
    public Vector3 hipPosition = new Vector3(0.2f, -0.22f, 0.4f);
    [Tooltip("Відстань від ока до прицілу")]
    public float aimDistance = 0.25f;

    public bool IsMelee => type == WeaponType.Knife;
    public WeaponSlot Slot => IsMelee ? WeaponSlot.Melee : type == WeaponType.Pistol ? WeaponSlot.Pistol : WeaponSlot.Main;
    public float SecondsPerShot => 60f / roundsPerMinute;
    public float ShotsPerMinute => burst > 1 ? 60f * burst / (SecondsPerShot * burst + burstPause) : roundsPerMinute;

    // Рахує характеристики заново: заводські значення source і поставлені модифікації
    public void ApplyAttachments(WeaponData source, AttachmentData[] fitted)
    {
        float magazine = source.magazineSize;
        falloffStart = source.falloffStart;
        falloffEnd = source.falloffEnd;
        hipSpread = source.hipSpread;
        aimSpread = source.aimSpread;
        recoilUp = source.recoilUp;
        recoilSide = source.recoilSide;
        reloadTime = source.reloadTime;
        aimTime = source.aimTime;
        aimFov = source.aimFov;
        scoped = source.scoped;
        moveSpeedMultiplier = source.moveSpeedMultiplier;

        foreach (AttachmentData item in fitted)
        {
            if (item == null) continue;
            magazine *= item.magazine;
            falloffStart *= item.falloff;
            falloffEnd *= item.falloff;
            hipSpread *= item.hipSpread;
            aimSpread *= item.aimSpread;
            recoilUp *= item.recoil;
            recoilSide *= item.recoil;
            reloadTime *= item.reloadTime;
            aimTime *= item.aimTime;
            moveSpeedMultiplier *= item.moveSpeed;

            if (item.slot != AttachmentSlot.Sight) continue;
            // Коліматор не зменшує наближення, яке зброя мала й без нього
            if (item.aimFov > 0f)
                aimFov = item.scoped || source.scoped ? item.aimFov : Mathf.Min(source.aimFov, item.aimFov);
            scoped = item.scoped;
        }
        magazineSize = Mathf.Max(1, Mathf.RoundToInt(magazine));
    }

    public float DamageAt(float distance)
    {
        if (IsMelee) return damage;
        return damage * Mathf.Lerp(1f, minDamageFactor, Mathf.InverseLerp(falloffStart, falloffEnd, distance));
    }
}
