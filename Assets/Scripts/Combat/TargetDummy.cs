using UnityEngine;

// Мішень: блимає від влучання, зникає після смерті й за кілька секунд з'являється знову
[RequireComponent(typeof(Health))]
public class TargetDummy : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] private float respawnTime = 2f;
    [SerializeField] private float flashTime = 0.08f;

    private Health health;
    private Renderer[] renderers;
    private Collider[] colliders;
    private MaterialPropertyBlock flashBlock;
    private float flashTimer;
    private float respawnTimer;

    private void Awake()
    {
        health = GetComponent<Health>();
        renderers = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();
        flashBlock = new MaterialPropertyBlock();
        flashBlock.SetColor(BaseColor, Color.white);
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    private void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f) SetFlash(false);
        }

        if (!health.IsDead) return;
        respawnTimer -= Time.deltaTime;
        if (respawnTimer > 0f) return;
        health.Restore();
        SetVisible(true);
    }

    private void OnDamaged(float amount)
    {
        flashTimer = flashTime;
        SetFlash(true);
    }

    private void OnDied()
    {
        respawnTimer = respawnTime;
        SetVisible(false);
    }

    private void SetFlash(bool on)
    {
        foreach (Renderer item in renderers) item.SetPropertyBlock(on ? flashBlock : null);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer item in renderers) item.enabled = visible;
        foreach (Collider item in colliders) item.enabled = visible;
    }
}
