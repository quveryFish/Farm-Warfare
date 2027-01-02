using System;
using Unity.Collections;
using Unity.Netcode;

// Ім'я, персонаж і зброя гравця для інших. Передаємо номери в каталозі, бо гра в усіх однакова
public struct Loadout : INetworkSerializable, IEquatable<Loadout>
{
    public FixedString64Bytes Name;
    private byte character;
    private uint weapons;
    private ulong mods;
    private bool ready;
    // З якого життя діє: після смерті гравець може змінити все
    public byte Life;

    public bool IsReady => ready;

    public static Loadout FromChoice(GameCatalog catalog, byte life)
    {
        var result = new Loadout { Name = Online.PlayerName, ready = true, Life = life };
        result.character = (byte)Array.IndexOf(catalog.characters, PlayerChoice.Character(catalog));
        for (int slot = 0; slot < PlayerChoice.WeaponSlots; slot++)
        {
            WeaponData weapon = PlayerChoice.Weapon(catalog, (WeaponSlot)slot);
            result.weapons |= (uint)Array.IndexOf(catalog.weapons, weapon) << slot * 8;
            AttachmentData[] fitted = PlayerChoice.Mods(weapon);
            for (int i = 0; i < fitted.Length; i++)
            {
                // 0 - заводська частина
                int number = fitted[i] == null ? 0 : Array.IndexOf(weapon.attachments, fitted[i]) + 1;
                result.mods |= (ulong)number << (slot * AttachmentData.SlotCount + i) * 6;
            }
        }
        return result;
    }

    public CharacterData Character(GameCatalog catalog) => catalog.characters[character % catalog.characters.Length];

    public WeaponData Weapon(GameCatalog catalog, int slot)
    {
        return catalog.weapons[(weapons >> slot * 8 & 255) % catalog.weapons.Length];
    }

    public AttachmentData[] Mods(GameCatalog catalog, int slot)
    {
        WeaponData weapon = Weapon(catalog, slot);
        var result = new AttachmentData[AttachmentData.SlotCount];
        for (int i = 0; i < result.Length; i++)
        {
            int number = (int)(mods >> (slot * AttachmentData.SlotCount + i) * 6 & 63);
            if (number > 0 && weapon.attachments != null && number <= weapon.attachments.Length) result[i] = weapon.attachments[number - 1];
        }
        return result;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Name);
        serializer.SerializeValue(ref character);
        serializer.SerializeValue(ref weapons);
        serializer.SerializeValue(ref mods);
        serializer.SerializeValue(ref ready);
        serializer.SerializeValue(ref Life);
    }

    public bool Equals(Loadout other)
    {
        return Name.Equals(other.Name) && character == other.character && weapons == other.weapons
            && mods == other.mods && ready == other.ready && Life == other.Life;
    }
}