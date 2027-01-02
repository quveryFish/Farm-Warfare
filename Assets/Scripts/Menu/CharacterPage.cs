using System;
using UnityEngine;
using UnityEngine.UIElements;

// Сторінка "Персонаж": картки тварин і здібність вибраної. Є в головному меню та після смерті.
public class CharacterPage
{
    private readonly GameCatalog catalog;
    private readonly Action<CharacterData> shown;
    private readonly VisualElement root;
    private readonly VisualElement cards;
    // Закритого персонажа можна роздивитися, але не взяти
    private CharacterData preview;

    public CharacterPage(VisualElement root, GameCatalog catalog, Action<CharacterData> shown)
    {
        this.root = root;
        this.catalog = catalog;
        this.shown = shown;
        cards = root.Q("characters");
    }

    public void Refresh()
    {
        preview = null;
        Show();
    }

    private void Show()
    {
        CharacterData chosen = PlayerChoice.Character(catalog);
        cards.Clear();
        foreach (CharacterData character in catalog.characters)
        {
            bool open = KillStreak.IsUnlocked(character);
            var card = new Button(() =>
            {
                preview = open ? null : character;
                if (open) PlayerChoice.SetCharacter(character);
                Show();
            });
            card.AddToClassList("choice");
            card.AddToClassList("card");
            card.EnableInClassList("chosen", character == chosen);
            card.EnableInClassList("locked", !open);
            card.Add(new Image { image = character.icon, pickingMode = PickingMode.Ignore });
            string title = open ? character.displayName : character.killsToUnlock + " kills";
            card.Add(new Label(title) { pickingMode = PickingMode.Ignore });
            cards.Add(card);
        }

        CharacterData current = preview != null ? preview : chosen;
        Ability ability = current.ability;
        root.Q("abilityIcon").style.backgroundImage = ability.icon;
        root.Q<Label>("abilityTitle").text = preview != null ? current.displayName + ": " + ability.title : ability.title;
        root.Q<Label>("abilityDescription").text = Describe(current);
        root.Q<Label>("characterHealth").text = current.maxHealth + " HP";
        shown(current);
    }

    private static string Describe(CharacterData character)
    {
        string text = character.ability.description;
        if (!character.canSprint) text += " Cannot sprint.";
        if (character.killsToUnlock > 0)
            text += "\nUnlocked for one life by " + character.killsToUnlock + " kills without dying.";
        return text;
    }
}
