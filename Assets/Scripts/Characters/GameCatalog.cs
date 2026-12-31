using UnityEngine;

// Усе, з чого гравець може вибирати. Порядок тут - це порядок у меню,
// а перший персонаж і перша зброя кожного слота вибрані за замовчуванням.
[CreateAssetMenu(menuName = "Farm Warfare/Catalog", fileName = "GameCatalog")]
public class GameCatalog : ScriptableObject
{
    public CharacterData[] characters;
    public WeaponData[] weapons;
}
