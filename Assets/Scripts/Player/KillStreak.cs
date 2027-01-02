using UnityEngine;

// Убивства гравця за одне життя. За них відкривається персонаж-нагорода, і теж на одне життя.
// Убивства самою нагородою не рахуються, інакше за неї можна було б грати без кінця.
public static class KillStreak
{
    // Найкраща серія з попередніх життів, яку ще не витрачено
    private static int banked;
    private static bool playingReward;

    public static int Kills { get; private set; }

    public static bool IsUnlocked(CharacterData character)
    {
        return character.killsToUnlock <= Mathf.Max(Kills, banked);
    }

    public static void Add()
    {
        if (!playingReward) Kills++;
    }

    public static void BeginLife(CharacterData character)
    {
        playingReward = character.killsToUnlock > 0;
        banked = playingReward ? 0 : Mathf.Max(banked, Kills);
        Kills = 0;
    }

    public static void Reset()
    {
        banked = Kills = 0;
        playingReward = false;
    }
}
