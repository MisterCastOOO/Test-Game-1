using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class YardMainMenu : MonoBehaviour
{
    Font font;
    GameObject home;
    GameObject settings;
    GameObject newGamePanel;
    YardCharacterCreation charCreation;
    InputField seedInput;
    Text volumeReadout;

    static readonly Color Ink = new Color(0.95f, 0.91f, 0.82f, 1f);
    static readonly Color Gold = new Color(0.86f, 0.72f, 0.38f, 1f);
    static readonly Color Wood = new Color(0.28f, 0.20f, 0.12f, 1f);
    static readonly Color WoodHover = new Color(0.40f, 0.30f, 0.16f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!YardSave.InMenu()) return;
        if (FindObjectOfType<YardMainMenu>() != null) return;
        new GameObject("MainMenu").AddComponent<YardMainMenu>();
    }

    void Start()
    {
        YardSave.UsePlayerSave();
        YardSave.ApplyVolume();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("MenuCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var backdrop = Panel(canvasGo.transform, Vector2.zero, Vector2.zero);
        var bg = backdrop.GetComponent<Image>();
        bg.color = new Color(0.09f, 0.07f, 0.05f, 1f);
        var stretch = backdrop.GetComponent<RectTransform>();
        stretch.anchorMin = Vector2.zero;
        stretch.anchorMax = Vector2.one;
        stretch.offsetMin = Vector2.zero;
        stretch.offsetMax = Vector2.zero;

        home = new GameObject("Home");
        home.transform.SetParent(canvasGo.transform, false);
        var homeRt = home.AddComponent<RectTransform>();
        homeRt.anchorMin = homeRt.anchorMax = new Vector2(0.5f, 0.5f);
        homeRt.sizeDelta = new Vector2(560f, 640f);

        Label(home.transform, "Wanderhold", 64, Gold, new Vector2(0f, 230f), new Vector2(560f, 80f), FontStyle.Bold);
        Label(home.transform, "A new game replaces the saved slot.", 22, Ink, new Vector2(0f, 160f), new Vector2(560f, 36f), FontStyle.Normal);
        if (YardSave.HasSave())
        {
            Button(home.transform, "Continue", new Vector2(0f, 60f), ContinueGame);
            Button(home.transform, "New Game", new Vector2(0f, -30f), ShowNewGame);
            Button(home.transform, "Settings", new Vector2(0f, -120f), ShowSettings);
            Button(home.transform, "Quit", new Vector2(0f, -210f), Quit);
        }
        else
        {
            Button(home.transform, "New Game", new Vector2(0f, 40f), ShowNewGame);
            Button(home.transform, "Settings", new Vector2(0f, -50f), ShowSettings);
            Button(home.transform, "Quit", new Vector2(0f, -140f), Quit);
        }

        int savedSeed;
        if (YardSave.SavedWorldSeed(out savedSeed))
            Label(home.transform, "Saved world seed: " + savedSeed, 22, Ink, new Vector2(0f, -290f), new Vector2(560f, 36f), FontStyle.Normal);

        newGamePanel = new GameObject("NewGamePanel");
        newGamePanel.transform.SetParent(canvasGo.transform, false);
        var newRt = newGamePanel.AddComponent<RectTransform>();
        newRt.anchorMin = newRt.anchorMax = new Vector2(0.5f, 0.5f);
        newRt.sizeDelta = new Vector2(760f, 640f);
        Label(newGamePanel.transform, "New Game", 52, Gold, new Vector2(0f, 230f), new Vector2(700f, 70f), FontStyle.Bold);
        Label(newGamePanel.transform, "A new game replaces the saved slot.", 22, Ink, new Vector2(0f, 160f), new Vector2(700f, 36f), FontStyle.Normal);

        GameObject field = Panel(newGamePanel.transform, new Vector2(-105f, 65f), new Vector2(490f, 64f));
        seedInput = field.AddComponent<InputField>();
        Text inputText = Label(field.transform, "", 28, Ink, Vector2.zero, new Vector2(440f, 56f), FontStyle.Normal);
        Text placeholder = Label(field.transform, "Seed (optional)", 28, new Color(Ink.r, Ink.g, Ink.b, 0.55f), Vector2.zero, new Vector2(440f, 56f), FontStyle.Italic);
        inputText.supportRichText = false;
        inputText.horizontalOverflow = HorizontalWrapMode.Overflow;
        inputText.verticalOverflow = VerticalWrapMode.Truncate;
        inputText.raycastTarget = false;
        placeholder.raycastTarget = false;
        seedInput.textComponent = inputText;
        seedInput.placeholder = placeholder;
        seedInput.lineType = InputField.LineType.SingleLine;
        YardTuning.SeedMenuGroup seedTuning = YardTuning.Current.seedMenu;
        // Always leave room for any numeric 32-bit seed shown in the pause menu.
        seedInput.characterLimit = seedTuning != null ? Mathf.Clamp(seedTuning.maxSeedLength, 11, 200) : 40;
        Button(newGamePanel.transform, "Random", new Vector2(255f, 65f), RandomSeed, 200f);
        Label(newGamePanel.transform, "Leave blank for a new world, or enter a number or text to replay one.", 22, Ink, new Vector2(0f, 5f), new Vector2(740f, 36f), FontStyle.Normal);
        Button(newGamePanel.transform, "Start", new Vector2(0f, -90f), NewGame);
        Button(newGamePanel.transform, "Back", new Vector2(0f, -180f), ShowHome);
        newGamePanel.SetActive(false);

        charCreation = gameObject.AddComponent<YardCharacterCreation>();
        charCreation.Build(canvasGo.transform, font, ShowHome, StartCreatedGame);

        settings = new GameObject("Settings");
        settings.transform.SetParent(canvasGo.transform, false);
        var setRt = settings.AddComponent<RectTransform>();
        setRt.anchorMin = setRt.anchorMax = new Vector2(0.5f, 0.5f);
        setRt.sizeDelta = new Vector2(760f, 760f);
        Label(settings.transform, "Settings", 52, Gold, new Vector2(0f, 320f), new Vector2(700f, 70f), FontStyle.Bold);
        Text controls = Label(settings.transform, ControlsText(), 24, Ink, new Vector2(0f, 40f), new Vector2(700f, 460f), FontStyle.Normal);
        controls.alignment = TextAnchor.MiddleLeft;
        volumeReadout = Label(settings.transform, VolumeLine(), 26, Ink, new Vector2(0f, -230f), new Vector2(700f, 36f), FontStyle.Normal);
        Slider(settings.transform, new Vector2(0f, -280f), YardSave.Volume(), OnVolume);
        Button(settings.transform, "Back", new Vector2(0f, -360f), ShowHome);
        settings.SetActive(false);
    }

    static string ControlsText()
    {
        return
            "Move          W A S D, or the arrow keys\n" +
            "Run           hold Shift\n" +
            "Attack        left click, Space, or J\n" +
            "Block         hold right click with a weapon or shield (Ctrl over objects)\n" +
            "Hotbar        1 2 3 4 5 6, press again to eat or drink\n" +
            "Pack          Tab\n" +
            "Skills        K\n" +
            "Pick up       E, also opens and closes a chest\n" +
            "One item      right click\n" +
            "Move a stack  Shift click, into the top open slot\n" +
            "Zoom          scroll wheel\n" +
            "Pause         " + (YardPauseMenu.PauseKey == KeyCode.Escape ? "Esc" : YardPauseMenu.PauseKey.ToString()) + ", also shows the world seed\n" +
            "Skip an hour  [ and ]";
    }

    void ContinueGame()
    {
        YardSave.UsePlayerSave();
        YardCharacterData.Clear();
        YardSave.PendingLoad = true;
        SceneManager.LoadScene(YardSave.YardScene);
    }

    void ShowNewGame()
    {
        home.SetActive(false);
        settings.SetActive(false);
        newGamePanel.SetActive(false);
        if (charCreation != null) charCreation.Open();
        else
        {
            seedInput.text = "";
            newGamePanel.SetActive(true);
        }
    }

    void StartCreatedGame(string enteredSeed, YardCharacterData.Choice choice)
    {
        YardSave.UsePlayerSave();
        YardSave.PendingLoad = false;
        if (!YardSave.CreateNew(enteredSeed, choice))
        {
            if (charCreation != null) charCreation.ShowError("Could not save the new game. Try Start Game again.");
            return;
        }
        SceneManager.LoadScene(YardSave.YardScene);
    }

    void RandomSeed()
    {
        // Only fill the box. The saved game is replaced only when Start is clicked.
        int previous;
        bool hadPrevious = YardSave.SavedWorldSeed(out previous);
        int shown;
        bool hasShown = YardWorldGen.TryParseSeed(seedInput.text, out shown);
        int seed;
        do
        {
            seed = YardSave.RollWorldSeed(previous, hadPrevious);
        } while (hasShown && seed == shown);
        seedInput.text = seed.ToString(CultureInfo.InvariantCulture);
    }

    void NewGame()
    {
        YardSave.UsePlayerSave();
        YardSave.PendingLoad = false;
        if (!YardSave.CreateNew(seedInput != null ? seedInput.text : null)) return;
        SceneManager.LoadScene(YardSave.YardScene);
    }

    void ShowSettings()
    {
        home.SetActive(false);
        settings.SetActive(true);
    }

    void ShowHome()
    {
        settings.SetActive(false);
        newGamePanel.SetActive(false);
        if (charCreation != null) charCreation.Close();
        home.SetActive(true);
    }

    void OnVolume(float value)
    {
        YardSave.SetVolume(value);
        if (volumeReadout != null) volumeReadout.text = VolumeLine();
    }

    string VolumeLine()
    {
        return "Volume    " + Mathf.RoundToInt(YardSave.Volume() * 100f);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    Text Label(Transform parent, string text, int size, Color color, Vector2 pos, Vector2 sizeDelta, FontStyle style)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var label = go.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = text;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    void Button(Transform parent, string text, Vector2 pos, UnityEngine.Events.UnityAction click, float width = 360f)
    {
        var go = Panel(parent, pos, new Vector2(width, 64f));
        var image = go.GetComponent<Image>();
        image.color = Wood;
        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Wood;
        colors.highlightedColor = WoodHover;
        colors.pressedColor = WoodHover;
        colors.selectedColor = Wood;
        button.colors = colors;
        button.onClick.AddListener(click);
        var label = Label(go.transform, text, 28, Ink, Vector2.zero, new Vector2(width - 20f, 64f), FontStyle.Bold);
        label.alignment = TextAnchor.MiddleCenter;
    }

    void Slider(Transform parent, Vector2 pos, float value, UnityEngine.Events.UnityAction<float> changed)
    {
        var go = Panel(parent, pos, new Vector2(420f, 18f));
        go.GetComponent<Image>().color = new Color(0.12f, 0.09f, 0.06f, 1f);
        var slider = go.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        var fillGo = Panel(go.transform, Vector2.zero, new Vector2(420f, 18f));
        var fillRt = fillGo.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        fillGo.GetComponent<Image>().color = new Color(0.55f, 0.28f, 0.16f, 1f);
        slider.fillRect = fillRt;
        slider.targetGraphic = go.GetComponent<Image>();
        slider.onValueChanged.AddListener(changed);
    }

    GameObject Panel(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Panel");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.AddComponent<Image>().color = Wood;
        return go;
    }
}
