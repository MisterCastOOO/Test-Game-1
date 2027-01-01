using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Timed hand picking of berries. Started by the Pick choice in the berry bush's right-click menu.
// Shows a progress bar above the bush. Moving away, taking damage, or attacking cancels it
// and gives nothing.
public class YardPick : MonoBehaviour
{
    static YardPick current;

    YardBush bush;
    TopDownWalker player;
    Vector2 startFeet;
    int startHealth;
    float elapsed;
    float duration;
    bool active;

    RectTransform bar;
    RectTransform fill;
    const float BarWidth = 120f;
    const float BarHeight = 16f;

    public static bool Busy { get { return current != null && current.active; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindObjectOfType<YardPick>() != null) return;
        if (YardSave.InMenu()) return;
        new GameObject("YardPick").AddComponent<YardPick>();
    }

    void Awake()
    {
        current = this;
    }

    void Start()
    {
        BuildBar();
    }

    public static void Begin(YardBush bush, TopDownWalker player)
    {
        if (current == null || bush == null || player == null || !bush.CanPick) return;
        current.StartPick(bush, player);
    }

    public static void CancelIf(YardBush bush)
    {
        if (current != null && current.active && current.bush == bush) current.Stop();
    }

    void StartPick(YardBush target, TopDownWalker who)
    {
        bush = target;
        player = who;
        startFeet = who.Feet();
        startHealth = who.Health;
        elapsed = 0f;
        duration = Mathf.Max(0.05f, YardTuning.Current.picking.pickSeconds);
        active = true;
        Draw(0f);
    }

    void Stop()
    {
        active = false;
        bush = null;
        if (bar != null) bar.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!active) return;
        if (bush == null || player == null || bush.Dying || !player.Alive)
        {
            Stop();
            return;
        }
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 feet = player.Feet();
        // Moving away: walking off the spot where the pick started, or leaving reach.
        bool movedAway = Vector2.Distance(feet, startFeet) > tile * 0.2f
            || Vector2.Distance(feet, bush.Base()) > tile * YardBush.ReachTiles;
        bool hurt = player.Health < startHealth;
        bool attacking = player.Attacking;
        if (movedAway || hurt || attacking)
        {
            Stop();
            return;
        }
        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            YardBush done = bush;
            Stop();
            done.FinishPick();
            return;
        }
        Draw(elapsed / duration);
    }

    void LateUpdate()
    {
        if (active) Draw(Mathf.Clamp01(elapsed / duration));
    }

    void Draw(float t)
    {
        if (bar == null || bush == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
        Vector3 top = sr != null && sr.sprite != null
            ? new Vector3(sr.bounds.center.x, sr.bounds.max.y, 0f)
            : bush.transform.position;
        Vector3 screen = cam.WorldToScreenPoint(top);
        bar.gameObject.SetActive(true);
        bar.position = new Vector3(screen.x, screen.y + 18f, 0f);
        fill.sizeDelta = new Vector2((BarWidth - 4f) * t, BarHeight - 4f);
    }

    void BuildBar()
    {
        var canvasGo = new GameObject("PickCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;

        var go = new GameObject("PickBar");
        go.transform.SetParent(canvasGo.transform, false);
        bar = go.AddComponent<RectTransform>();
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = Vector2.zero;
        bar.pivot = new Vector2(0.5f, 0f);
        bar.sizeDelta = new Vector2(BarWidth, BarHeight);
        var bg = go.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.09f, 0.07f, 0.9f);
        bg.raycastTarget = false;

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(go.transform, false);
        fill = fillGo.AddComponent<RectTransform>();
        fill.anchorMin = new Vector2(0f, 0.5f);
        fill.anchorMax = new Vector2(0f, 0.5f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.anchoredPosition = new Vector2(2f, 0f);
        fill.sizeDelta = new Vector2(0f, BarHeight - 4f);
        var fillImage = fillGo.AddComponent<Image>();
        fillImage.color = new Color(0.55f, 0.78f, 0.32f, 1f);
        fillImage.raycastTarget = false;
        go.SetActive(false);
    }
}
