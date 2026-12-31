using UnityEngine;

// Тривимірна частина меню: тварина на помості, зброя над ящиком і камера, що переїжджає між ними.
public class MenuStage : MonoBehaviour
{
    // Вільне місце між кнопками зліва та панеллю справа лежить лівіше від центру екрана
    private const float FreeAreaShift = 0.09f;

    [SerializeField] private Camera view;
    [SerializeField] private Transform characterStand;
    [SerializeField] private Transform weaponStand;
    [SerializeField] private float cameraSmoothTime = 0.25f;

    private CharacterData shownCharacter;
    private CharacterModel character;
    private Transform weapon;
    private Vector3 cameraTarget;
    private Vector3 cameraVelocity;
    private bool placed;

    public void ShowCharacter(CharacterData data, WeaponData held, AttachmentData[] fitted)
    {
        if (data != shownCharacter)
        {
            if (character != null) Destroy(character.gameObject);
            character = Instantiate(data.model, characterStand);
            shownCharacter = data;
        }
        character.Hold(held, fitted);
    }

    public void FocusCharacter()
    {
        characterStand.localRotation = Quaternion.Euler(0f, -12f, 0f);
        Focus(characterStand.position + Vector3.up * 0.98f, 3.9f);
    }

    public void ShowWeapon(WeaponData data, AttachmentData[] fitted)
    {
        if (weapon != null) Destroy(weapon.gameObject);
        weapon = new GameObject(data.name).transform;
        weapon.SetParent(weaponStand, false);
        var model = new WeaponModel(data, weapon);
        model.Fit(fitted);

        // Крутимо зброю навколо її середини, а не навколо руків'я
        weaponStand.localRotation = Quaternion.identity;
        Bounds bounds = MeasureActive(model.Root);
        model.Root.transform.position -= bounds.center - weaponStand.position;
        weaponStand.localRotation = Quaternion.Euler(0f, 78f, 0f);
        Focus(weaponStand.position, Mathf.Max(0.75f, bounds.size.z * 2.25f));
    }

    public void Turn(float degrees, bool weaponPage)
    {
        (weaponPage ? weaponStand : characterStand).Rotate(0f, degrees, 0f, Space.World);
    }

    private static Bounds MeasureActive(GameObject model)
    {
        Bounds bounds = default;
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
        {
            if (!part.enabled) continue;
            if (bounds.size == Vector3.zero) bounds = part.bounds;
            else bounds.Encapsulate(part.bounds);
        }
        return bounds;
    }

    // Камера дивиться в бік -z, тому її "вправо" - це -x
    private void Focus(Vector3 point, float distance)
    {
        float width = 2f * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * view.aspect;
        cameraTarget = point + new Vector3(-width * FreeAreaShift, 0f, distance);
        if (placed) return;
        placed = true;
        view.transform.position = cameraTarget;
    }

    private void LateUpdate()
    {
        view.transform.position = Vector3.SmoothDamp(view.transform.position, cameraTarget, ref cameraVelocity, cameraSmoothTime);
    }
}
