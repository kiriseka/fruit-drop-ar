using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// How to play, in four pages with pictures. It opens by itself the first time the game runs, with a reminder to look
/// at the space around, and from the home screen whenever the player wants. Put this on the object with the safe area;
/// it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class HowToPlayPanel : MonoBehaviour
{
    const string k_SeenKey = "FruitDropAR.SeenHowToPlay";

    [SerializeField]
    [Tooltip("Gives the pictures of the fruit. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Gives the power-ups. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    [SerializeField]
    [Tooltip("Picture of the basket.")]
    Sprite m_BasketPicture;

    readonly List<GameObject> m_Pages = new List<GameObject>();
    readonly List<Image> m_Dots = new List<Image>();
    GameObject m_Panel;
    GameObject m_Back;
    GameObject m_Next;
    GameObject m_GotIt;
    RectTransform m_FallingApple;
    RectTransform m_AppleRing;
    int m_Page;

    /// <summary>
    /// True while the pages are open.
    /// </summary>
    public bool isShowing => m_Panel != null && m_Panel.activeSelf;

    /// <summary>
    /// The page that is open, from 0, and how many there are.
    /// </summary>
    public int page => m_Page;
    public int pageCount => m_Pages.Count;

    void Awake()
    {
        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        Build();
    }

    void Start()
    {
        if (PlayerPrefs.GetInt(k_SeenKey, 0) != 0)
            return;

        Debug.Log("[HowToPlayPanel] First run, showing how to play");
        Open();
    }

    void OnDisable()
    {
        BackStack.Closed(Dismiss);
    }

    public void Open()
    {
        ShowPage(0);
        m_Panel.transform.SetAsLastSibling();
        m_Panel.SetActive(true);
        BackStack.Opened(Dismiss);
    }

    /// <summary>
    /// Closes the pages and remembers that they have been seen, so they do not open by themselves again.
    /// </summary>
    public void Dismiss()
    {
        PlayerPrefs.SetInt(k_SeenKey, 1);
        PlayerPrefs.Save();
        m_Panel.SetActive(false);
        BackStack.Closed(Dismiss);
        Debug.Log("[HowToPlayPanel] Read and closed");
    }

    void ShowPage(int index)
    {
        m_Page = Mathf.Clamp(index, 0, m_Pages.Count - 1);
        for (int i = 0; i < m_Pages.Count; i++)
        {
            m_Pages[i].SetActive(i == m_Page);
            m_Dots[i].color = i == m_Page ? UiBuilder.leaf : UiBuilder.sand;
        }

        bool last = m_Page == m_Pages.Count - 1;
        m_Back.SetActive(m_Page > 0);
        m_Next.SetActive(!last);
        m_GotIt.SetActive(last);
    }

    void Build()
    {
        m_Panel = UiBuilder.NewScreen("How To Play", transform, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.86f), out var card);
        BuildMovePage(NewPage(card, "Move the basket", "Point the phone at the floor. The basket follows the middle of the screen."));
        BuildCatchPage(NewPage(card, "Catch the fruit", "The ring shows where each fruit will land. Catch five in a row and every catch counts double, then triple, up to ×5."));
        BuildHeartsPage(NewPage(card, "Keep your hearts", "A missed fruit costs a heart. A crossed red ring is a rotten apple: let that one fall."));
        BuildPowerUpPage(NewPage(card, "Catch the bubbles", null));

        for (int i = 0; i < m_Pages.Count; i++)
        {
            var place = new Vector2(0.5f, 0.185f);
            var dot = UiBuilder.NewImage($"Dot {i + 1}", card, place, place, UiBuilder.sand)
                .Fix(place, Vector2.one * 0.5f, new Vector2((i - (m_Pages.Count - 1) * 0.5f) * 46f, 0f), Vector2.one * 24f);
            dot.sprite = UiTheme.current.circle;
            m_Dots.Add(dot);
        }

        m_Back = UiBuilder.NewButton("Previous Button", card, new Vector2(0.07f, 0.04f), new Vector2(0.37f, 0.145f), "Back", UiBuilder.sand, UiBuilder.forest, 52f, () => ShowPage(m_Page - 1)).gameObject;
        m_Next = UiBuilder.NewButton("Next Button", card, new Vector2(0.41f, 0.04f), new Vector2(0.93f, 0.145f), "Next", UiBuilder.lemon, UiBuilder.forest, 64f, () => ShowPage(m_Page + 1)).gameObject;
        m_GotIt = UiBuilder.NewButton("Got It Button", card, new Vector2(0.41f, 0.04f), new Vector2(0.93f, 0.145f), "Got it", UiBuilder.lemon, UiBuilder.forest, 64f, Dismiss).gameObject;
        ShowPage(0);
        m_Panel.SetActive(false);
    }

    // A title, a box for the picture, and the text under it.
    Transform NewPage(Transform card, string title, string text)
    {
        var page = UiBuilder.NewRect($"Page {m_Pages.Count + 1}", card, new Vector2(0.06f, 0.215f), new Vector2(0.94f, 0.97f));
        m_Pages.Add(page);
        UiBuilder.NewText("Page Title", page.transform, new Vector2(0f, 0.88f), Vector2.one, title, 78f, UiBuilder.forest, TextAlignmentOptions.Center);
        if (text == null)
            return page.transform;

        UiBuilder.NewText("Page Text", page.transform, new Vector2(0.01f, 0f), new Vector2(0.99f, 0.34f), text, 46f, UiBuilder.forest, TextAlignmentOptions.Center);
        return UiBuilder.NewPanel("Picture Box", page.transform, new Vector2(0f, 0.37f), new Vector2(1f, 0.86f), UiBuilder.sand).transform;
    }

    void BuildMovePage(Transform box)
    {
        // The safety note comes first, where it is seen on the first run.
        var page = box.parent;
        var text = (RectTransform)page.Find("Page Text");
        text.anchorMin = new Vector2(0.01f, 0.18f);
        var note = UiBuilder.NewPanel("Safety Note", page, Vector2.zero, new Vector2(1f, 0.15f), UiBuilder.lemon.WithAlpha(0.45f), false, 0.7f);
        UiBuilder.NewText("Safety Text", note.transform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), "Clear some space, and keep an eye on what is around you while you play.", 38f, UiBuilder.forest, TextAlignmentOptions.Center);

        var view = UiBuilder.NewPanel("View", box, new Vector2(0.31f, 0.06f), new Vector2(0.69f, 0.94f), UiBuilder.forest, false, 0.8f);
        var screen = UiBuilder.NewPanel("Screen", view.transform, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.96f), UiBuilder.sky.WithAlpha(0.55f), false, 0.6f);
        NewPicture("Basket", screen.transform, new Vector2(0.14f, 0.26f), new Vector2(0.86f, 0.74f), m_BasketPicture);
        UiBuilder.NewIcon("Left", box, new Vector2(0.08f, 0.38f), new Vector2(0.25f, 0.62f), "Next", UiBuilder.leaf).transform.localScale = new Vector3(-1f, 1f, 1f);
        UiBuilder.NewIcon("Right", box, new Vector2(0.75f, 0.38f), new Vector2(0.92f, 0.62f), "Next", UiBuilder.leaf);
    }

    void BuildCatchPage(Transform box)
    {
        // An apple falls onto its ring again and again, drawn flat as seen from above the floor.
        var ring = UiBuilder.NewImage("Ring", box, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), UiBuilder.lemon);
        ring.sprite = UiTheme.current.ring;
        m_AppleRing = ring.rectTransform;
        m_AppleRing.sizeDelta = new Vector2(300f, 110f);
        NewPicture("Basket", box, new Vector2(0.64f, 0.06f), new Vector2(0.98f, 0.48f), m_BasketPicture);
        m_FallingApple = NewPicture("Apple", box, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), Picture("RedApple")).rectTransform;
        m_FallingApple.sizeDelta = Vector2.one * 130f;
        UiBuilder.NewText("Combo", box, new Vector2(0.04f, 0.5f), new Vector2(0.36f, 0.9f), "×2\n×3", 72f, UiBuilder.leaf, TextAlignmentOptions.Center);
    }

    void BuildHeartsPage(Transform box)
    {
        for (int i = 0; i < 3; i++)
            UiBuilder.NewIcon($"Heart {(char)('A' + i)}", box, new Vector2(0.25f + i * 0.17f, 0.68f), new Vector2(0.41f + i * 0.17f, 0.94f), "Heart", i < 2 ? UiBuilder.tomato : UiBuilder.forest.WithAlpha(0.2f));

        var ring = UiBuilder.NewImage("Ring", box, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), UiBuilder.tomato);
        ring.sprite = UiTheme.current.ring;
        ring.rectTransform.sizeDelta = new Vector2(330f, 125f);
        UiBuilder.NewIcon("Cross", ring.transform, new Vector2(0.28f, 0.14f), new Vector2(0.72f, 0.86f), "Close", UiBuilder.tomato);
        NewPicture("Rotten Apple", box, new Vector2(0.38f, 0.28f), new Vector2(0.62f, 0.62f), Picture("RottenApple"));
    }

    void BuildPowerUpPage(Transform page)
    {
        var lines = new Dictionary<PowerUpType, string>
        {
            { PowerUpType.Magnet, "pulls in fruit that lands near the basket" },
            { PowerUpType.SlowTime, "everything falls at half speed" },
            { PowerUpType.DoublePoints, "every catch counts twice" },
            { PowerUpType.Shield, "blocks your next mistake" },
            { PowerUpType.ExtraHeart, "gives back a lost heart" },
        };
        int row = 0;
        foreach (var type in m_PowerUps.types)
        {
            float top = 0.86f - row * 0.172f;
            var line = UiBuilder.NewPanel($"Row {type.powerUp}", page, new Vector2(0f, top - 0.157f), new Vector2(1f, top), UiBuilder.sand, false, 0.7f);
            NewPicture("Picture", line.transform, new Vector2(0.02f, 0.08f), new Vector2(0.2f, 0.92f), type.picture);
            UiBuilder.NewText("Text", line.transform, new Vector2(0.22f, 0.08f), new Vector2(0.97f, 0.92f), $"{type.displayName}\n<size=72%>{lines[type.powerUp]}</size>", 46f, UiBuilder.forest, TextAlignmentOptions.Left);
            row++;
        }
    }

    Sprite Picture(string typeName)
    {
        foreach (var type in m_Spawner.fruitTypes)
        {
            if (type.name == typeName)
                return type.picture;
        }

        return null;
    }

    static Image NewPicture(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Sprite picture)
    {
        var image = UiBuilder.NewImage(name, parent, anchorMin, anchorMax, Color.white);
        image.sprite = picture;
        image.preserveAspect = true;
        return image;
    }

    void Update()
    {
        if (!isShowing || m_Page != 1)
            return;

        // Falls for 1.4 s, then rests for a moment on the ring.
        float t = Mathf.Clamp01(Mathf.Repeat(Time.unscaledTime, 1.9f) / 1.4f);
        float height = ((RectTransform)m_FallingApple.parent).rect.height;
        m_FallingApple.anchoredPosition = new Vector2(0f, Mathf.Lerp(height * 0.66f, 40f, t));
        m_AppleRing.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, t);
    }
}
