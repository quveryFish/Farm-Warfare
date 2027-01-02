using System.Collections.Generic;
using UnityEngine;

// Розставляє по карті звичайних тварин, серед яких ховаються гравці.
// Ходять вони по Terrain, а якщо його в сцені немає - по рівній підлозі на висоті цього об'єкта.
public class AnimalHerd : MonoBehaviour
{
    [SerializeField] private GameCatalog catalog;
    [Tooltip("Скільки тварин кожного виду")]
    [SerializeField] private int perKind = 3;
    [Tooltip("Розмір ділянки по x і z")]
    [SerializeField] private Vector2 area = new Vector2(56f, 56f);

    private readonly List<AnimalNpc> animals = new List<AnimalNpc>();

    // Порядок однаковий у всіх гравців: за номером тварин розрізняють у мережевій грі
    public IReadOnlyList<AnimalNpc> Animals => animals;

    private void Start()
    {
        foreach (CharacterData character in catalog.characters)
        for (int i = 0; i < perKind; i++)
        {
            // Нагорода має виділятися, тож у стаді її немає
            if (character.killsToUnlock > 0) break;
            if (!FindPlace(out Vector3 place)) place = transform.position;
            AnimalModel animal = Instantiate(character.animal, place, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            // Здоров'я таке саме, як у гравця, інакше його видали б числа шкоди
            AnimalNpc npc = animal.gameObject.AddComponent<AnimalNpc>();
            npc.Begin(this, character, animals.Count);
            animals.Add(npc);
        }
    }

    public bool Contains(Vector3 point)
    {
        Vector3 local = point - transform.position;
        return Mathf.Abs(local.x) < area.x / 2f && Mathf.Abs(local.z) < area.y / 2f;
    }

    public float GroundHeight(Vector3 point)
    {
        Terrain ground = Terrain.activeTerrain;
        return ground != null ? ground.transform.position.y + ground.SampleHeight(point) : transform.position.y;
    }

    // Випадкове вільне місце на землі
    public bool FindPlace(out Vector3 place)
    {
        const float radius = 0.8f;
        for (int i = 0; i < 40; i++)
        {
            place = transform.position + new Vector3(Random.Range(-area.x, area.x) / 2f, 0f, Random.Range(-area.y, area.y) / 2f);
            place.y = GroundHeight(place);
            if (!Physics.CheckSphere(place + Vector3.up * (radius + 0.1f), radius)) return true;
        }
        place = default;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position, new Vector3(area.x, 0.1f, area.y));
    }
}
