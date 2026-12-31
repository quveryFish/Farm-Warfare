using UnityEngine;

public enum AttachmentSlot { Sight, Muzzle, Magazine }

// Одна модифікація: приціл, глушник або магазин. Нова: Create > Farm Warfare > Attachment.
// Щоб її можна було поставити на зброю, додай її у список attachments цієї зброї.
// Множник 1 означає "без змін", 0.8 - на 20% менше.
[CreateAssetMenu(menuName = "Farm Warfare/Attachment", fileName = "NewAttachment")]
public class AttachmentData : ScriptableObject
{
    public const int SlotCount = 3;

    public string displayName = "Модифікація";
    public AttachmentSlot slot;
    [Tooltip("Префаб прицілу (з об'єктом Sight) або глушника (з об'єктом Muzzle)")]
    public GameObject model;
    [Tooltip("Для магазинів: назва частини в моделі зброї, яка з'являється замість звичайного магазину")]
    public string weaponPart;

    [Header("Приціл")]
    [Tooltip("FOV у прицілі. 0 - не змінювати")]
    public float aimFov;
    [Tooltip("Оптика на весь екран")]
    public bool scoped;

    [Header("Глушник")]
    [Tooltip("Прибирає спалах дула і слід від кулі")]
    public bool suppressed;

    [Header("Множники")]
    public float magazine = 1f;
    public float reloadTime = 1f;
    public float recoil = 1f;
    public float hipSpread = 1f;
    public float aimSpread = 1f;
    public float aimTime = 1f;
    [Tooltip("Відстань, на якій шкода починає падати")]
    public float falloff = 1f;
    public float moveSpeed = 1f;
}
