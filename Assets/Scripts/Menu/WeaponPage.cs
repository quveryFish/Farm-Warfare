using System;
using UnityEngine;
using UnityEngine.UIElements;

// Сторінка "Зброя": три слоти, зброя для вибраного слота, її модифікації та характеристики.
public class WeaponPage
{
    private static readonly string[] SlotNames = { "Головна зброя", "Пістолет", "Ближній бій" };
    private static readonly string[] ModNames = { "Приціл", "Дуло", "Магазин" };

    private readonly GameCatalog catalog;
    private readonly Action<WeaponData> shown;
    private readonly VisualElement slots;
    private readonly VisualElement weapons;
    private readonly VisualElement mods;
    private readonly VisualElement stats;
    private WeaponSlot slot;

    // shown викликається, коли треба показати зброю на сцені
    public WeaponPage(VisualElement root, GameCatalog catalog, Action<WeaponData> shown)
    {
        this.catalog = catalog;
        this.shown = shown;
        slots = root.Q("slots");
        weapons = root.Q("weapons");
        mods = root.Q("mods");
        stats = root.Q("stats");
    }

    public void Refresh()
    {
        WeaponData current = PlayerChoice.Weapon(catalog, slot);
        AttachmentData[] fitted = PlayerChoice.Mods(current);

        slots.Clear();
        for (int i = 0; i < SlotNames.Length; i++)
        {
            var type = (WeaponSlot)i;
            Button button = Choice(slots, "", type == slot, () => slot = type);
            button.AddToClassList("slot");
            AddLabel(button, SlotNames[i], "slot-title");
            AddLabel(button, PlayerChoice.Weapon(catalog, type).displayName, "slot-weapon");
        }

        weapons.Clear();
        foreach (WeaponData weapon in catalog.weapons)
        {
            if (weapon.Slot != slot) continue;
            Choice(weapons, weapon.displayName, weapon == current, () => PlayerChoice.SetWeapon(weapon)).AddToClassList("weapon");
        }

        mods.Clear();
        for (int i = 0; i < ModNames.Length; i++) AddMods(current, (AttachmentSlot)i, fitted[i]);

        ShowStats(current, fitted);
        shown(current);
    }

    private void AddMods(WeaponData weapon, AttachmentSlot type, AttachmentData current)
    {
        if (weapon.attachments == null || !Array.Exists(weapon.attachments, item => item.slot == type)) return;

        AddLabel(mods, ModNames[(int)type], "section");
        var row = new VisualElement();
        row.AddToClassList("row");
        mods.Add(row);
        Choice(row, "Стандарт", current == null, () => PlayerChoice.SetMod(weapon, type, null)).AddToClassList("mod");
        foreach (AttachmentData item in weapon.attachments)
            if (item.slot == type)
                Choice(row, item.displayName, item == current, () => PlayerChoice.SetMod(weapon, type, item)).AddToClassList("mod");
    }

    private void ShowStats(WeaponData stock, AttachmentData[] fitted)
    {
        WeaponData now = UnityEngine.Object.Instantiate(stock);
        now.ApplyAttachments(stock, fitted);

        stats.Clear();
        string damage = stock.pellets > 1 ? stock.pellets + " x " + stock.damage.ToString("0") : stock.damage.ToString("0");
        Stat("Шкода", damage, "");
        Stat(stock.IsMelee ? "Ударів за хвилину" : "Пострілів за хвилину", stock.roundsPerMinute.ToString("0"), "");
        if (stock.IsMelee) Stat("Довжина удару, м", stock.range.ToString("0.0"), "");
        else
        {
            Stat("Набоїв у магазині", stock.magazineSize, now.magazineSize, "0", true);
            Stat(stock.reloadOneByOne ? "Час на один набій, с" : "Перезарядка, с", stock.reloadTime, now.reloadTime, "0.00", false);
            Stat("Прицілювання, с", stock.aimTime, now.aimTime, "0.00", false);
            Stat("Віддача", stock.recoilUp, now.recoilUp, "0.00", false);
            Stat("Розкид від стегна, °", stock.hipSpread, now.hipSpread, "0.00", false);
            Stat("Розкид у прицілі, °", stock.aimSpread, now.aimSpread, "0.00", false);
            Stat("Повна шкода до, м", stock.falloffStart, now.falloffStart, "0", true);
        }
        Stat("Швидкість руху, %", stock.moveSpeedMultiplier * 100f, now.moveSpeedMultiplier * 100f, "0", true);
        UnityEngine.Object.Destroy(now);
    }

    private void Stat(string name, float stock, float now, string format, bool moreIsBetter)
    {
        if (Mathf.Abs(stock - now) < 0.001f) Stat(name, now.ToString(format), "");
        else Stat(name, stock.ToString(format) + "  >  " + now.ToString(format), now > stock == moreIsBetter ? "better" : "worse");
    }

    private void Stat(string name, string value, string style)
    {
        var row = new VisualElement();
        row.AddToClassList("stat");
        AddLabel(row, name, "stat-name");
        AddLabel(row, value, "stat-value");
        if (style != "") row[1].AddToClassList(style);
        stats.Add(row);
    }

    private Button Choice(VisualElement parent, string text, bool chosen, Action choose)
    {
        var button = new Button(() =>
        {
            choose();
            Refresh();
        }) { text = text };
        button.AddToClassList("choice");
        button.EnableInClassList("chosen", chosen);
        parent.Add(button);
        return button;
    }

    private static void AddLabel(VisualElement parent, string text, string style)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.AddToClassList(style);
        parent.Add(label);
    }
}
