using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Рахунок і список останніх убивств. Рахунок видно, поки затиснуто Tab, на паузі та після смерті.
public class NetHud : MonoBehaviour
{
    private const float FeedTime = 5f;
    private const int FeedLines = 5;

    private struct Line
    {
        public string Text;
        public Color Color;
        public float Until;
    }

    private static readonly Color MineColor = new Color(1f, 0.8f, 0.35f);

    private readonly List<Line> feed = new List<Line>();
    private readonly List<NetPlayer> order = new List<NetPlayer>();
    private GUIStyle style;
    private Pl_life life;
    private Pl_weapons weapons;
    private CharacterData reward;
    private bool wasUnlocked;
    private float unlockedUntil;

    private void OnEnable()
    {
        NetPlayer.Killed += OnKilled;
    }

    private void OnDisable()
    {
        NetPlayer.Killed -= OnKilled;
    }

    private void OnKilled(NetPlayer killer, NetPlayer victim)
    {
        bool mine = killer == NetPlayer.Mine || victim == NetPlayer.Mine;
        feed.Add(new Line
        {
            Text = killer != null && killer != victim ? killer.Name + "  killed  " + victim.Name : victim.Name + " died",
            Color = mine ? MineColor : Color.white,
            Until = Time.time + FeedTime
        });
        if (feed.Count > FeedLines) feed.RemoveAt(0);
    }

    private void Update()
    {
        feed.RemoveAll(line => line.Until < Time.time);
        if (life == null)
        {
            life = FindFirstObjectByType<Pl_life>();
            if (life == null) return;
            weapons = life.GetComponent<Pl_weapons>();
            reward = System.Array.Find(weapons.Catalog.characters, character => character.killsToUnlock > 0);
        }
        if (reward == null) return;
        bool unlocked = KillStreak.IsUnlocked(reward);
        if (unlocked && !wasUnlocked) unlockedUntil = Time.time + 6f;
        wasUnlocked = unlocked;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || life == null || !Online.InGame) return;
        // Ім'я вводять самі гравці, тож теги форматування в ньому не діють
        style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, richText = false, wordWrap = false };
        float scale = Hud.Scale;
        DrawFeed(scale);
        if (reward != null && !life.IsDead && !weapons.MenuOpen) DrawStreak(scale);
        bool held = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        if (held || life.IsDead || weapons.MenuOpen) DrawScore(scale);
    }

    // Скільки ще вбити до персонажа-нагороди
    private void DrawStreak(float scale)
    {
        Rect area = Hud.Area;
        var line = new Rect(area.x, area.y + 16f * scale, area.width, 40f * scale);
        if (Time.time < unlockedUntil)
        {
            line.y += 60f * scale;
            Label(line, reward.displayName.ToUpperInvariant() + " UNLOCKED!", 44f * scale, MineColor, TextAnchor.MiddleCenter);
            line.y += 44f * scale;
            Label(line, "Pick it after your death. It lasts one life", 24f * scale, Color.white, TextAnchor.MiddleCenter);
        }
        else if (wasUnlocked) Label(line, reward.displayName + " is ready for your next life", 22f * scale, MineColor, TextAnchor.MiddleCenter);
        else if (KillStreak.Kills > 0)
            Label(line, "Kill streak: " + KillStreak.Kills + " / " + reward.killsToUnlock, 22f * scale, Color.white, TextAnchor.MiddleCenter);
    }

    private void DrawFeed(float scale)
    {
        Rect area = Hud.Area;
        // На телефоні в кутку кнопка паузи
        float y = area.y + (TouchInput.Enabled ? 110f : 20f) * scale;
        foreach (Line line in feed)
        {
            Label(new Rect(area.xMax - 620f * scale, y, 600f * scale, 34f * scale), line.Text, 22f * scale, line.Color, TextAnchor.MiddleRight);
            y += 34f * scale;
        }
    }

    private void DrawScore(float scale)
    {
        order.Clear();
        order.AddRange(NetPlayer.All);
        order.Sort((a, b) => a.Kills != b.Kills ? b.Kills.CompareTo(a.Kills) : a.Deaths.CompareTo(b.Deaths));

        float row = 36f * scale;
        float width = 560f * scale;
        Rect area = Hud.Area;
        // На паузі середина зайнята меню
        float left = weapons.MenuOpen ? area.xMax - width - 20f * scale : (life.IsDead ? RespawnMenu.FreeWidth / 2f : area.center.x) - width / 2f;
        float top = weapons.MenuOpen ? area.y + 210f * scale : Screen.height * 0.38f;
        var box = new Rect(left, top, width, row * (order.Count + 2) + 24f * scale);
        Color previous = GUI.color;
        GUI.color = new Color(0.12f, 0.08f, 0.06f, 0.85f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = previous;

        float y = box.y + 12f * scale;
        Row(box, y, row, scale, "Player", "Kills", "Deaths", new Color(0.8f, 0.74f, 0.65f));
        y += row;
        foreach (NetPlayer player in order)
        {
            // Персонажа не показуємо, інакше було б ясно, за ким із тварин полювати
            Row(box, y, row, scale, player.Name, player.Kills.ToString(), player.Deaths.ToString(),
                player == NetPlayer.Mine ? MineColor : Color.white);
            y += row;
        }
        Label(new Rect(box.x, y, box.width, row), "Game code: " + Online.Code, 22f * scale, Color.white, TextAnchor.MiddleCenter);
    }

    private void Row(Rect box, float y, float height, float scale, string player, string kills, string deaths, Color color)
    {
        float size = 22f * scale;
        Label(new Rect(box.x + 24f * scale, y, 300f * scale, height), player, size, color, TextAnchor.MiddleLeft);
        Label(new Rect(box.x + 330f * scale, y, 90f * scale, height), kills, size, color, TextAnchor.MiddleCenter);
        Label(new Rect(box.x + 440f * scale, y, 90f * scale, height), deaths, size, color, TextAnchor.MiddleCenter);
    }

    private void Label(Rect place, string text, float size, Color color, TextAnchor anchor)
    {
        style.fontSize = Mathf.RoundToInt(size);
        style.alignment = anchor;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), text, style);
        style.normal.textColor = color;
        GUI.Label(place, text, style);
    }
}