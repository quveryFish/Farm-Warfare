using UnityEngine;

// Індик: кілька секунд бачить ворогів крізь стіни. Замаскованих і невидимих теж
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Reveal")]
public class RevealAbility : Ability
{
    public float radius = 35f;
    public Material silhouette;

    public override void Begin(Pl_ability user)
    {
        user.Made = new GameObject("Reveal");
        user.Made.AddComponent<RevealView>().Begin(user.transform, radius, silhouette);
        ShowWave(user.transform.position);
    }

    public override void ShowUse(RemoteBody body, Ray aim) => ShowWave(body.transform.position);

    private void ShowWave(Vector3 center) => effects.Rings(center, 9f, new Color(1f, 0.5f, 0.3f, 0.8f));
}
