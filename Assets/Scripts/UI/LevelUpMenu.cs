using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// Level atlayınca oyunu durdurup 3 seçenek sunan ekran: yeni silah, yeni item ya da sahip olunanı geliştirme.
// Oyunun başında aynı ekran başlangıç silahı seçimi için de açılır (her oyunda yeniden seçilir).
// Kartlara tıklayarak veya 1-2-3 tuşlarıyla seçilir. Arka arkaya birden fazla level atlanırsa sırayla tekrar açılır.
// Co-op'ta her level'da hayatta olan oyuncular sırayla kendi silah ve itemini seçer: 1. oyuncu 1-2-3, 2. oyuncu 8-9-0 ya da numpad.
// GameHUD oluşturur.
public class LevelUpMenu : MonoBehaviour
{
    private const int OptionCount = 3;
    // Açıldığı anda yanlışlıkla seçim yapılmasın
    private const float InputDelay = 0.3f;

    private static readonly Color WeaponColor = new Color(0.95f, 0.75f, 0.3f);
    private static readonly Color ItemColor = new Color(0.45f, 0.72f, 1f);
    private static readonly Color HealColor = new Color(0.95f, 0.35f, 0.4f);
    private static readonly Color EvolutionColor = new Color(0.85f, 0.45f, 1f);

    private static readonly Color DefaultTitleColor = new Color(1f, 0.9f, 0.4f);
    private static readonly KeyCode[] SecondPlayerKeys = { KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0 };

    private struct Turn
    {
        public PlayerController player;
        public bool startWeapon;
    }

    private class Option
    {
        public string tag;
        public string title;
        public string description;
        public Sprite icon;
        public Color color;
        public Action apply;
    }

    private class Card
    {
        public GameObject root;
        public UnityEngine.UI.Image border;
        public UnityEngine.UI.Image icon;
        public TextMeshProUGUI initials;
        public TextMeshProUGUI tag;
        public TextMeshProUGUI title;
        public TextMeshProUGUI description;
    }

    private readonly List<Card> cards = new();
    private readonly List<Option> currentOptions = new();
    private readonly List<Option> candidates = new();

    private GameObject panel;
    private TMP_FontAsset font;
    private UpgradePool pool;
    private PlayerExperience experience;
    // Sırası gelen oyuncunun envanteri
    private PlayerController currentPlayer;
    private PlayerWeapons weapons;
    private PlayerPassives passives;

    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subtitleText;

    private readonly Queue<Turn> turns = new();
    private float shownAt;
    private float timeScaleBeforePause = 1f;

    public bool IsOpen => panel != null && panel.activeSelf;

    public void Initialize(Transform canvas, TMP_FontAsset fontAsset, UpgradePool upgradePool,
        PlayerExperience playerExperience)
    {
        font = fontAsset;
        pool = upgradePool;
        experience = playerExperience;

        EnsureEventSystem();
        Build(canvas);
        panel.SetActive(false);

        if (experience != null)
            experience.LeveledUp += OnLeveledUp;

        // Final ya da ölümde açık menü kapansın, oyun durmuş kalmasın
        if (GameSession.Instance != null)
        {
            GameSession.Instance.Finished += CloseForGood;
            GameSession.Instance.GameOver += CloseForGood;
        }

        var primary = PlayerController.Primary;
        if (primary != null && primary.TryGetComponent(out PlayerWeapons primaryWeapons) && primaryWeapons.ChoosesStartingWeapon
            && pool != null && pool.weapons.Exists(w => w != null))
        {
            EnqueueTurns(startWeapon: true);
            Show();
        }
    }

    private void EnqueueTurns(bool startWeapon)
    {
        foreach (var player in PlayerController.All)
        {
            if (player.IsAlive)
                turns.Enqueue(new Turn { player = player, startWeapon = startWeapon });
        }
    }

    private void CloseForGood()
    {
        turns.Clear();
        if (!IsOpen) return;
        panel.SetActive(false);
        Time.timeScale = timeScaleBeforePause;
    }

    void OnDestroy()
    {
        if (experience != null)
            experience.LeveledUp -= OnLeveledUp;
        if (GameSession.Instance != null)
        {
            GameSession.Instance.Finished -= CloseForGood;
            GameSession.Instance.GameOver -= CloseForGood;
        }

        // Menü açıkken sahne kapanırsa oyun durmuş kalmasın
        if (IsOpen) Time.timeScale = timeScaleBeforePause;
    }

    private void OnLeveledUp(int level)
    {
        if (GameSession.Instance != null && GameSession.Instance.IsOver) return;
        // Trailer (F4): seviye artar ama ekran açılmaz, oyun durmaz
        if (GameSession.Instance != null && GameSession.Instance.SuppressLevelUps) return;

        EnqueueTurns(startWeapon: false);
        if (!IsOpen && turns.Count > 0) Show();
    }

    void Update()
    {
        if (!IsOpen || PauseMenu.IsPaused || Time.unscaledTime - shownAt < InputDelay) return;

        for (int i = 0; i < currentOptions.Count; i++)
        {
            if (IsChoiceKeyDown(i))
            {
                Choose(i);
                return;
            }
        }
    }

    // Co-op'ta iki oyuncunun tuşları ayrı: biri diğerinin yerine yanlışlıkla seçim yapamaz
    private bool IsChoiceKeyDown(int index)
    {
        if (PlayerController.All.Count <= 1)
            return Input.GetKeyDown(KeyCode.Alpha1 + index) || Input.GetKeyDown(KeyCode.Keypad1 + index);
        if (currentPlayer == PlayerController.Primary)
            return Input.GetKeyDown(KeyCode.Alpha1 + index);
        return Input.GetKeyDown(SecondPlayerKeys[index]) || Input.GetKeyDown(KeyCode.Keypad1 + index);
    }

    private void Show()
    {
        var turn = turns.Peek();
        currentPlayer = turn.player;
        weapons = currentPlayer.GetComponent<PlayerWeapons>();
        passives = currentPlayer.GetComponent<PlayerPassives>();

        bool coop = PlayerController.All.Count > 1;
        bool isSecondPlayer = currentPlayer != PlayerController.Primary;
        string keys = isSecondPlayer ? "8 - 9 - 0" : "1 - 2 - 3";

        if (turn.startWeapon)
        {
            BuildStartWeaponOptions();
            UIBuilder.SetText(titleText, GameLanguage.Tr("CHOOSE YOUR WEAPON", "SİLAHINI SEÇ"));
            UIBuilder.SetText(subtitleText, GameLanguage.Tr(
                $"You will start with this weapon  ({keys})",
                $"Oyuna bu silahla başlayacaksın  ({keys})"));
        }
        else
        {
            BuildOptions();
            UIBuilder.SetText(titleText, GameLanguage.Tr("LEVEL UP!", "SEVİYE ATLADIN!"));
            UIBuilder.SetText(subtitleText, GameLanguage.Tr(
                $"Choose an upgrade  ({keys})",
                $"Bir geliştirme seç  ({keys})"));
        }

        // Co-op: başlıkta sıranın kimde olduğu yazar, 2. oyuncu karakteriyle aynı renkte
        if (coop)
            UIBuilder.SetText(titleText, isSecondPlayer
                ? GameLanguage.Tr("PLAYER 2", "2. OYUNCU")
                : GameLanguage.Tr("PLAYER 1", "1. OYUNCU"));
        if (titleText != null)
            titleText.color = coop && isSecondPlayer ? CoopDirector.SecondPlayerTint : DefaultTitleColor;

        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            if (i >= currentOptions.Count)
            {
                card.root.SetActive(false);
                continue;
            }

            var option = currentOptions[i];
            card.root.SetActive(true);
            card.border.color = option.color;
            card.icon.sprite = option.icon;
            card.icon.enabled = option.icon != null;
            UIBuilder.SetText(card.initials, option.icon == null ? UIBuilder.GetInitials(option.title) : "");
            UIBuilder.SetText(card.tag, option.tag);
            if (card.tag != null) card.tag.color = option.color;
            UIBuilder.SetText(card.title, option.title);
            UIBuilder.SetText(card.description, option.description);
        }

        if (!IsOpen)
        {
            timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
        }

        panel.SetActive(true);
        shownAt = Time.unscaledTime;

        // Önceki seçimden kalan buton seçimi yeni kartta vurgulu görünmesin
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void Choose(int index)
    {
        if (!IsOpen || index < 0 || index >= currentOptions.Count) return;
        if (Time.unscaledTime - shownAt < InputDelay) return;

        currentOptions[index].apply?.Invoke();
        turns.Dequeue();

        if (turns.Count > 0)
        {
            Show();
            return;
        }

        panel.SetActive(false);
        Time.timeScale = timeScaleBeforePause;
    }

    // Havuzdaki silahlar (3'ten fazlaysa rastgele 3'ü)
    private void BuildStartWeaponOptions()
    {
        candidates.Clear();
        foreach (var data in pool.weapons)
        {
            if (data == null) continue;
            candidates.Add(new Option
            {
                tag = GameLanguage.Tr("STARTING WEAPON", "BAŞLANGIÇ SİLAHI"),
                title = GameLanguage.WeaponName(data),
                description = GameLanguage.WeaponDescription(data),
                icon = UIBuilder.GetWeaponIcon(data),
                color = WeaponColor,
                apply = () => weapons.AddOrUpgrade(data),
            });
        }

        ShuffleCandidates();
        currentOptions.Clear();
        for (int i = 0; i < candidates.Count && currentOptions.Count < OptionCount; i++)
            currentOptions.Add(candidates[i]);
    }

    // Maksimum seviyedeki silah + gereken pasif = evrim kartı
    private void AddEvolutionOptions()
    {
        if (weapons == null) return;

        foreach (var weapon in weapons.Weapons)
        {
            if (currentOptions.Count >= OptionCount || !weapons.CanEvolve(weapon, passives)) continue;

            var baseData = weapon.Data;
            var evolved = baseData.evolution;
            string recipe = baseData.evolutionRequirement != null
                ? $"{GameLanguage.WeaponName(baseData)} + {GameLanguage.ItemName(baseData.evolutionRequirement)}"
                : GameLanguage.WeaponName(baseData);
            var target = weapon;
            currentOptions.Add(new Option
            {
                tag = GameLanguage.Tr("EVOLUTION!", "EVRİM!"),
                title = GameLanguage.WeaponName(evolved),
                description = $"<color=#e0b0ff>{recipe}</color>\n\n{GameLanguage.WeaponDescription(evolved)}",
                icon = UIBuilder.GetWeaponIcon(evolved),
                color = EvolutionColor,
                apply = () => weapons.Evolve(target),
            });
        }
    }

    private void ShuffleCandidates()
    {
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }
    }

    private void BuildOptions()
    {
        candidates.Clear();

        if (pool != null && weapons != null)
        {
            foreach (var data in pool.weapons)
            {
                if (data == null) continue;

                var owned = weapons.GetWeapon(data);
                if (owned != null && !owned.IsMaxLevel)
                {
                    string lvPrefix = GameLanguage.Tr("WEAPON  Lv", "SİLAH  Sv");
                    candidates.Add(new Option
                    {
                        tag = $"{lvPrefix} {owned.Level} → {owned.Level + 1}",
                        title = GameLanguage.WeaponName(data),
                        description = GameLanguage.WeaponUpgradeDescription(data, owned.Level + 1),
                        icon = UIBuilder.GetWeaponIcon(data),
                        color = WeaponColor,
                        apply = () => weapons.AddOrUpgrade(data),
                    });
                }
                else if (owned == null && weapons.HasFreeSlot && !weapons.HasEvolved(data))
                {
                    candidates.Add(new Option
                    {
                        tag = GameLanguage.Tr("NEW WEAPON", "YENİ SİLAH"),
                        title = GameLanguage.WeaponName(data),
                        description = GameLanguage.WeaponDescription(data),
                        icon = UIBuilder.GetWeaponIcon(data),
                        color = WeaponColor,
                        apply = () => weapons.AddOrUpgrade(data),
                    });
                }
            }
        }

        if (pool != null && passives != null)
        {
            foreach (var data in pool.passiveItems)
            {
                if (data == null) continue;

                var owned = passives.GetItem(data);
                if (owned != null && !owned.IsMaxLevel)
                {
                    string lvPrefix = GameLanguage.Tr("ITEM  Lv", "EŞYA  Sv");
                    candidates.Add(new Option
                    {
                        tag = $"{lvPrefix} {owned.Level} → {owned.Level + 1}",
                        title = GameLanguage.ItemName(data),
                        description = $"{data.GetEffectText(owned.Level)}  →  {data.GetEffectText(owned.Level + 1)}",
                        icon = data.icon,
                        color = ItemColor,
                        apply = () => passives.AddOrUpgrade(data),
                    });
                }
                else if (owned == null && passives.HasFreeSlot)
                {
                    candidates.Add(new Option
                    {
                        tag = GameLanguage.Tr("NEW ITEM", "YENİ EŞYA"),
                        title = GameLanguage.ItemName(data),
                        description = $"{GameLanguage.ItemDescription(data)}\n\n<color=#9fd0ff>{data.GetEffectText(1)}</color>",
                        icon = data.icon,
                        color = ItemColor,
                        apply = () => passives.AddOrUpgrade(data),
                    });
                }
            }
        }

        // Rastgele karıştırıp ilk 3'ü al; evrimler her zaman ilk sırada ve garanti
        ShuffleCandidates();

        currentOptions.Clear();
        AddEvolutionOptions();
        for (int i = 0; i < candidates.Count && currentOptions.Count < OptionCount; i++)
            currentOptions.Add(candidates[i]);

        // Her şey maksimumdaysa boş geçmesin
        if (currentOptions.Count == 0)
        {
            currentOptions.Add(new Option
            {
                tag = GameLanguage.Tr("HEAL", "İYİLEŞME"),
                title = GameLanguage.Tr("Fresh Air", "Temiz Hava"),
                description = GameLanguage.Tr("Restores 30 health.", "30 can yeniler."),
                color = HealColor,
                apply = () =>
                {
                    if (currentPlayer.Health != null) currentPlayer.Health.Heal(30f);
                },
            });
        }
    }

    private void Build(Transform canvas)
    {
        // Tüm ekranı karartan ve arkadaki tıklamaları engelleyen katman
        var overlay = UIBuilder.CreateImage(canvas, "LevelUpMenu", new Color(0f, 0f, 0f, 0.72f), raycastTarget: true);
        UIBuilder.Stretch(overlay.rectTransform);
        panel = overlay.gameObject;

        var title = UIBuilder.CreateText(overlay.transform, "Title", font, 72f, TextAlignmentOptions.Center);
        titleText = title;
        if (title != null)
        {
            title.text = "LEVEL UP!";
            title.color = DefaultTitleColor;
            PlaceCentered(title.rectTransform, new Vector2(0f, 340f), new Vector2(900f, 90f));
        }

        var subtitle = UIBuilder.CreateText(overlay.transform, "Subtitle", font, 26f, TextAlignmentOptions.Center, bold: false);
        subtitleText = subtitle;
        if (subtitle != null)
        {
            subtitle.text = "Choose an upgrade  (1 - 2 - 3)";
            subtitle.color = new Color(0.85f, 0.85f, 0.85f);
            PlaceCentered(subtitle.rectTransform, new Vector2(0f, 280f), new Vector2(900f, 40f));
        }

        var cardSize = new Vector2(360f, 470f);
        const float spacing = 40f;
        float totalWidth = OptionCount * cardSize.x + (OptionCount - 1) * spacing;

        for (int i = 0; i < OptionCount; i++)
        {
            float x = -totalWidth * 0.5f + cardSize.x * 0.5f + i * (cardSize.x + spacing);
            cards.Add(CreateCard(overlay.transform, i, new Vector2(x, -40f), cardSize));
        }
    }

    private Card CreateCard(Transform parent, int index, Vector2 position, Vector2 size)
    {
        // Çerçeve rengi seçenek türünü gösterir; Button üzerine gelince parlatır
        var border = UIBuilder.CreateImage(parent, $"Card{index + 1}", Color.white, raycastTarget: true);
        PlaceCentered(border.rectTransform, position, size);

        var button = border.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = border;
        var colors = button.colors;
        colors.normalColor = new Color(0.75f, 0.75f, 0.75f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.9f, 0.9f, 0.9f);
        colors.selectedColor = new Color(0.75f, 0.75f, 0.75f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        int captured = index;
        button.onClick.AddListener(() => Choose(captured));

        var background = UIBuilder.CreateImage(border.transform, "Background", new Color(0.09f, 0.09f, 0.12f, 0.97f));
        UIBuilder.Stretch(background.rectTransform, 5f);
        var content = background.transform;

        var key = UIBuilder.CreateText(content, "Key", font, 22f, TextAlignmentOptions.TopLeft);
        if (key != null)
        {
            key.text = (index + 1).ToString();
            key.color = new Color(0.6f, 0.6f, 0.6f);
            UIBuilder.TopLeft(key.rectTransform, new Vector2(14f, 10f), new Vector2(40f, 30f));
        }

        var tag = UIBuilder.CreateText(content, "Tag", font, 22f, TextAlignmentOptions.Center);
        if (tag != null)
            UIBuilder.TopStrip(tag.rectTransform, 16f, 30f, 40f);

        // İkon için koyu bir çerçeve
        var iconFrame = UIBuilder.CreateImage(content, "IconFrame", new Color(1f, 1f, 1f, 0.06f));
        PlaceTopCenter(iconFrame.rectTransform, 60f, new Vector2(140f, 140f));

        var icon = UIBuilder.CreateImage(iconFrame.transform, "Icon", Color.white);
        UIBuilder.Stretch(icon.rectTransform, 10f);
        icon.preserveAspect = true;

        var initials = UIBuilder.CreateText(iconFrame.transform, "Initials", font, 52f, TextAlignmentOptions.Center);
        if (initials != null)
            UIBuilder.Stretch(initials.rectTransform);

        var title = UIBuilder.CreateText(content, "Title", font, 32f, TextAlignmentOptions.Center);
        if (title != null)
            UIBuilder.TopStrip(title.rectTransform, 215f, 44f, 16f);

        var description = UIBuilder.CreateText(content, "Description", font, 23f, TextAlignmentOptions.Top, bold: false);
        if (description != null)
        {
            description.enableWordWrapping = true;
            description.color = new Color(0.9f, 0.9f, 0.9f);
            description.outlineWidth = 0f;
            var rect = description.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(26f, 22f);
            rect.offsetMax = new Vector2(-26f, -272f);
        }

        return new Card
        {
            root = border.gameObject,
            border = border,
            icon = icon,
            initials = initials,
            tag = tag,
            title = title,
            description = description,
        };
    }

    private static void PlaceCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void PlaceTopCenter(RectTransform rect, float top, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, -top);
    }

    // Tıklamaların çalışması için sahnede bir EventSystem olmalı
    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }
}
