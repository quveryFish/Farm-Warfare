using UnityEngine;

// Один персонаж. Новий: Create > Farm Warfare > Character, потім додати його в GameCatalog.
[CreateAssetMenu(menuName = "Farm Warfare/Character", fileName = "NewCharacter")]
public class CharacterData : ScriptableObject
{
    public string displayName = "Character";
    public Texture2D icon;
    [Tooltip("Уся тварина, з компонентом CharacterModel")]
    public CharacterModel model;
    [Tooltip("Звичайна тварина: замаскований гравець і тварини на карті")]
    public AnimalModel animal;
    [Tooltip("Права рука від першої особи. Ліва - її дзеркальна копія")]
    public GameObject hands;
    [Tooltip("Що більша тварина, то більше здоров'я")]
    public float maxHealth = 100f;
    public Ability ability;
}
