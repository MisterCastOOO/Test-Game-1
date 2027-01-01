using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Right-click list. Objects add their own actions. The first one is the campfire.
public class YardAct : MonoBehaviour
{
    public struct Choice
    {
        public string label;
        public Action act;
    }

    static YardAct current;
    Font font;
    GameObject root;
    RectTransform rootRt;
    bool open;
    int openedFrame = -1;

    public static bool IsOpen { get { return current != null && current.open; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindObjectOfType<YardAct>() != null) return;
        if (YardSave.InMenu()) return;
        new GameObject("YardAct").AddComponent<YardAct>();
    }

    void Awake()
    {
        current = this;
    }

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var canvasGo = new GameObject("ActCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 220;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Menu");
        root.transform.SetParent(canvasGo.transform, false);
        rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 0f);
        rootRt.anchorMax = new Vector2(0f, 0f);
        rootRt.pivot = new Vector2(0f, 1f);
        var bg = root.AddComponent<Image>();
        bg.color = new Color(0.10f, 0.11f, 0.09f, 0.96f);
        var rim = root.AddComponent<Outline>();
        rim.effectColor = new Color(0.85f, 0.85f, 0.8f, 1f);
        rim.effectDistance = new Vector2(2f, -2f);
        root.SetActive(false);
    }

    void Update()
    {
        if (YardSkills.BlocksInput || YardWorldMap.BlocksInput || YardDeath.InDeath) return;
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Input.GetMouseButtonDown(1) && YardDefense.SuppressesMenus)
        {
            // This press was chosen for blocking. Just close any options list.
            Close();
        }
        else if (Input.GetMouseButtonDown(1) && !(open && overUi))
        {
            if (overUi)
            {
                Close();
            }
            else
            {
                YardCamp camp = YardCamp.UnderCursor();
                if (camp != null) camp.OpenMenu();
                else
                {
                    YardBuild piece = YardBuild.UnderCursor();
                    if (piece != null) piece.OpenMenu();
                    else
                    {
                        YardFarmPlot plot = YardFarmPlot.UnderCursor();
                        if (plot != null) plot.OpenMenu();
                        else
                        {
                            YardBush bush = YardBush.UnderCursor();
                            if (bush != null) bush.OpenMenu();
                            else if (YardWater.UnderCursor()) YardWater.OpenMenu();
                            else Close();
                        }
                    }
                }
            }
        }
        if (!open || openedFrame == Time.frameCount) return;
        if (Input.GetMouseButtonDown(0) && !overUi) Close();
    }

    public static void Show(Vector2 screen, List<Choice> choices)
    {
        if (current == null || choices == null || choices.Count == 0) return;
        // Applies to every object menu, including bushes, when the press is a block.
        if (Input.GetMouseButtonDown(1) && YardDefense.SuppressesMenus) return;
        current.Build(screen, choices);
    }

    public static void Hide()
    {
        if (current != null) current.Close();
    }

    void Build(Vector2 screen, List<Choice> choices)
    {
        for (int i = root.transform.childCount - 1; i >= 0; i--)
            Destroy(root.transform.GetChild(i).gameObject);
        const float row = 36f;
        float width = 160f;
        for (int n = 0; n < choices.Count; n++)
            width = Mathf.Max(width, choices[n].label.Length * 11f + 36f);
        rootRt.sizeDelta = new Vector2(width, choices.Count * row + 8f);
        RectTransform canvasRt = rootRt.parent as RectTransform;
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out local);
        Rect area = canvasRt.rect;
        Vector2 pos = new Vector2(
            local.x + area.width * canvasRt.pivot.x,
            local.y + area.height * canvasRt.pivot.y);
        float menuH = rootRt.sizeDelta.y;
        pos.x = Mathf.Clamp(pos.x, 4f, Mathf.Max(4f, area.width - width - 4f));
        pos.y = Mathf.Clamp(pos.y, menuH + 4f, Mathf.Max(menuH + 4f, area.height - 4f));
        rootRt.anchoredPosition = pos;
        for (int i = 0; i < choices.Count; i++)
        {
            Choice choice = choices[i];
            var go = new GameObject("Choice");
            go.transform.SetParent(root.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -4f - i * row);
            rt.sizeDelta = new Vector2(-8f, row - 2f);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.22f, 0.23f, 0.20f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.40f, 0.36f, 0.22f, 1f);
            colors.pressedColor = new Color(0.55f, 0.46f, 0.22f, 1f);
            button.colors = colors;
            Action act = choice.act;
            button.onClick.AddListener(() =>
            {
                Close();
                if (act != null) act();
            });
            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.text = choice.label;
            text.fontSize = 18;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(10f, 0f);
            trt.offsetMax = new Vector2(-6f, 0f);
        }
        root.SetActive(true);
        open = true;
        openedFrame = Time.frameCount;
    }

    void Close()
    {
        open = false;
        if (root != null) root.SetActive(false);
    }
}
