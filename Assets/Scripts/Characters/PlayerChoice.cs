using System;
using System.Collections.Generic;
using UnityEngine;

// Що гравець вибрав у меню: персонаж, зброя в кожному слоті та її модифікації.
// Зберігається між сценами й запусками гри за назвами ассетів, тому не перейменовуй їх без потреби.
public static class PlayerChoice
{
    public const int WeaponSlots = 3;
    private const string SaveKey = "FarmWarfare.Choice";

    [Serializable]
    private class WeaponMods
    {
        public string weapon;
        public string[] parts = new string[AttachmentData.SlotCount];
    }

    [Serializable]
    private class SaveData
    {
        public string character = "";
        public string[] weapons = new string[WeaponSlots];
        // Модифікації пам'ятаються для кожної зброї окремо
        public List<WeaponMods> mods = new List<WeaponMods>();
    }

    private static SaveData saved;

    private static SaveData Saved
    {
        get
        {
            if (saved != null) return saved;
            saved = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey, "{}"));
            if (saved.weapons == null || saved.weapons.Length != WeaponSlots) saved.weapons = new string[WeaponSlots];
            saved.mods.RemoveAll(mods => mods.parts == null || mods.parts.Length != AttachmentData.SlotCount);
            return saved;
        }
    }

    public static CharacterData Character(GameCatalog catalog)
    {
        foreach (CharacterData character in catalog.characters)
            if (character.name == Saved.character) return character;
        return catalog.characters[0];
    }

    public static WeaponData Weapon(GameCatalog catalog, WeaponSlot slot)
    {
        WeaponData first = null;
        foreach (WeaponData weapon in catalog.weapons)
        {
            if (weapon.Slot != slot) continue;
            if (weapon.name == Saved.weapons[(int)slot]) return weapon;
            if (first == null) first = weapon;
        }
        return first;
    }

    // По одній модифікації на кожен AttachmentSlot, null - заводська частина
    public static AttachmentData[] Mods(WeaponData weapon)
    {
        var result = new AttachmentData[AttachmentData.SlotCount];
        WeaponMods mods = Saved.mods.Find(entry => entry.weapon == weapon.name);
        if (mods == null || weapon.attachments == null) return result;
        foreach (AttachmentData item in weapon.attachments)
            if (item.name == mods.parts[(int)item.slot]) result[(int)item.slot] = item;
        return result;
    }

    public static void SetCharacter(CharacterData character)
    {
        Saved.character = character.name;
        Save();
    }

    public static void SetWeapon(WeaponData weapon)
    {
        Saved.weapons[(int)weapon.Slot] = weapon.name;
        Save();
    }

    public static void SetMod(WeaponData weapon, AttachmentSlot slot, AttachmentData item)
    {
        WeaponMods mods = Saved.mods.Find(entry => entry.weapon == weapon.name);
        if (mods == null)
        {
            mods = new WeaponMods { weapon = weapon.name };
            Saved.mods.Add(mods);
        }
        mods.parts[(int)slot] = item != null ? item.name : "";
        Save();
    }

    private static void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Saved));
        PlayerPrefs.Save();
    }
}
