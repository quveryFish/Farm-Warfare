using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Балончик гравця: малює графіті, вибране в меню, на стіні чи землі перед собою
[RequireComponent(typeof(Pl_disguise), typeof(Pl_ability), typeof(Pl_weapons))]
public class Pl_graffiti : MonoBehaviour
{
    private const float Reach = 3.5f;
    // Тварина дивиться вздовж землі, тож без стіни попереду малює під носом
    private const float GroundAhead = 1.1f;
    private const float Cooldown = 5f;
    private const float MessageTime = 1.4f;

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;

    private readonly GraffitiWall wall = new GraffitiWall();
    private InputAction sprayAction;
    private Pl_disguise disguise;
    private Pl_ability ability;
    private Pl_weapons weapons;
    private Health health;
    private GUIStyle style;
    private string message;
    private float messageTimer;
    private float cooldown;

    // За цим малюнок показують інші гравці
    public event Action<SprayMark> Sprayed;

    private void Awake()
    {
        disguise = GetComponent<Pl_disguise>();
        ability = GetComponent<Pl_ability>();
        weapons = GetComponent<Pl_weapons>();
        health = GetComponent<Health>();
        sprayAction = inputActions.FindAction("Player/Graffiti", true);
    }

    private void OnEnable()
    {
        sprayAction.Enable();
    }

    private void OnDisable()
    {
        sprayAction.Disable();
    }

    private void Update()
    {
        cooldown -= Time.deltaTime;
        messageTimer -= Time.deltaTime;
        if (sprayAction.WasPressedThisFrame() && look.HasControl && !health.IsDead) Spray();
    }

    public void Spray()
    {
        if (cooldown > 0f)
        {
            Say("New graffiti in " + Mathf.CeilToInt(cooldown) + " s");
            return;
        }
        Transform eye = look.transform;
        // У тварини камера позаду, тож міряємо від морди
        Ray aim = disguise.IsAnimal ? ability.Aim() : new Ray(eye.position, eye.forward);
        bool found = Scenery.Raycast(aim.origin, aim.direction, Reach, out RaycastHit hit);
        if (!found && disguise.IsAnimal)
        {
            Vector3 ahead = Quaternion.Euler(0f, look.BodyYaw, 0f) * Vector3.forward * GroundAhead;
            found = Scenery.Raycast(aim.origin + ahead, Vector3.down, Reach, out hit);
        }
        if (!found)
        {
            Say("Get closer to a wall or the ground");
            return;
        }

        // На стіні малюнок стоїть рівно, а на землі дивиться на того, хто малював
        bool flat = Mathf.Abs(hit.normal.y) > 0.7f;
        Vector3 top = flat ? Quaternion.Euler(0f, look.Yaw, 0f) * Vector3.forward : Vector3.up;
        var mark = new SprayMark
        {
            Point = hit.point,
            Normal = hit.normal,
            Up = Vector3.ProjectOnPlane(top, hit.normal).normalized,
            Image = (byte)PlayerChoice.GraffitiImage(weapons.Catalog),
            Color = (byte)PlayerChoice.GraffitiColor
        };
        if (!wall.Add(mark, weapons.Catalog, true))
        {
            Say("Not enough room here");
            return;
        }
        cooldown = Cooldown;
        Sprayed?.Invoke(mark);
    }

    private void Say(string text)
    {
        message = text;
        messageTimer = MessageTime;
    }

    private void OnGUI()
    {
        if (messageTimer <= 0f || Event.current.type != EventType.Repaint || look.MenuOpen) return;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.RoundToInt(26f * Hud.Scale);
        float fade = Mathf.Clamp01(messageTimer * 2f);
        var area = new Rect(0f, Screen.height * 0.67f, Screen.width, 50f * Hud.Scale);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f * fade);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), message, style);
        style.normal.textColor = new Color(1f, 1f, 1f, fade);
        GUI.Label(area, message, style);
    }
}
