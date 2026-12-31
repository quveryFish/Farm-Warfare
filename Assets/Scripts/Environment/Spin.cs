using UnityEngine;

// Рівномірно обертає об'єкт навколо його осі z, наприклад крила вітряка.
public class Spin : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 20f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
