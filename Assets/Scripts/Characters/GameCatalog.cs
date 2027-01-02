using UnityEngine;

// Усе, з чого гравець може вибирати. Порядок тут - це порядок у меню,
// а перший персонаж і перша зброя кожного слота вибрані за замовчуванням.
[CreateAssetMenu(menuName = "Farm Warfare/Catalog", fileName = "GameCatalog")]
public class GameCatalog : ScriptableObject
{
    public CharacterData[] characters;
    public WeaponData[] weapons;
    [Tooltip("У тому самому порядку, що й Emote, без None")]
    public EmoteData[] emotes;

    [Header("Графіті")]
    [Tooltip("Білі трафарети, колір вибирає гравець")]
    public Texture2D[] graffiti;
    public Material graffitiMaterial;
    public AudioClip spraySound;

    public EmoteData Find(Emote emote) => emotes[(int)emote - 1];
}
