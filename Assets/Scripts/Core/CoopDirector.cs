using UnityEngine;

// Aynı ekranda 2 oyuncu. Ana menüden açılır, GameSession her oyunda ekler.
// XP ve seviye ortak; level atlayınca iki oyuncu sırayla kendi silah ve itemini seçer (bkz. LevelUpMenu).
// 1. oyuncu WASD ve 1-2-3, 2. oyuncu ok tuşları ve 8-9-0 (ya da numpad 1-2-3).
public class CoopDirector : MonoBehaviour
{
    private const string EnabledKey = "CoopEnabled";
    private const float RetargetInterval = 0.25f;

    private static readonly Vector3 SecondPlayerOffset = new Vector3(1.2f, 0f, 0f);
    public static readonly Color SecondPlayerTint = new Color(0.6f, 0.85f, 1f);

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    private float retargetTimer;

    // GameSession sahne yüklenirken ekler: oyuncuların ve arayüzün Start'ından önce çalışır
    void Awake()
    {
        var first = PlayerController.Primary;
        if (first == null) return;

        var second = Instantiate(first, first.transform.position + SecondPlayerOffset, first.transform.rotation);
        second.name = "Player 2";
        first.Controls = PlayerControls.Wasd;
        second.Controls = PlayerControls.Arrows;

        // Zemini tek temizleyici yönetir, 2. oyuncunun yürüdüğü yerleri de o temizler (bkz. GroundCleaner)
        if (second.TryGetComponent(out GroundCleaner cleaner))
            DestroyImmediate(cleaner);

        if (second.TryGetComponent(out PlayerHealth health))
            health.SetTint(SecondPlayerTint);

        if (first.Experience != null && second.Experience != null)
            second.Experience.ShareWith(first.Experience);
    }

    void Update()
    {
        retargetTimer -= Time.deltaTime;
        if (retargetTimer > 0f) return;
        retargetTimer = RetargetInterval;

        // Düşmanlar hep en yakın oyuncunun peşinden gider
        foreach (var enemy in Enemy.Active)
        {
            if (!enemy.IsAlive) continue;
            var closest = PlayerController.ClosestAlive(enemy.transform.position);
            if (closest != null)
                enemy.SetTarget(closest.transform);
        }
    }
}
