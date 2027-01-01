using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A container the pack can move items in and out of, the way it does with the chest.
// YardChest and YardDeathBag both implement it.
public interface IYardStore
{
    bool StoreOpen { get; }
    RectTransform StorePanel { get; }
    void CloseStore();
    bool Peek(int index, out string id, out int count);
    bool LiftOne(int index, out string id);
    bool LiftOne(int index, out string id, out int fill);
    bool Lift(int index, out string id, out int count);
    bool Lift(int index, out string id, out int count, out int fill);
    bool Place(int index, string id, int count, out string displacedId, out int displacedCount);
    bool Place(int index, string id, int count, int fill, out string displacedId, out int displacedCount, out int displacedFill);
    bool PlaceOne(int index, string id);
    bool PlaceOne(int index, string id, int fill);
    void Restore(int index, string id, int count);
    void Restore(int index, string id, int count, int fill);
}

// Death and respawn. When the player's health reaches 0 the screen fades to black with
// "You died", some pack items drop into a bag where the player died, and the player wakes
// at the last campfire they lit (or the starting spot), with the clock moved forward.
// Everything here lasts for the current play session only; see the card notes about saves.
[DefaultExecutionOrder(-40)]
public class YardDeath : MonoBehaviour
{
    enum Phase { Alive, FadeOut, Hold, FadeIn }

    static YardDeath instance;
    static YardCamp lastLit;

    Phase phase = Phase.Alive;
    float t;
    TopDownWalker player;
    SkeletonEnemy testSkeleton;
    Vector3 startSpot;
    bool startKnown;
    Image fade;
    Text message;

    // True from the moment health reaches 0 until the player has woken up and the screen is clear.
    public static bool InDeath
    {
        get { return instance != null && instance.phase != Phase.Alive; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        // A new play session starts with no remembered campfire.
        lastLit = null;
        hasRespawnBed = false;
        useBedRespawn = false;
        instance = null;
        if (YardSave.InMenu()) return;
        if (Object.FindObjectOfType<YardDeath>() != null) return;
        YardDeath death = new GameObject("YardDeath").AddComponent<YardDeath>();
        // Testing only. Normal skeleton spawning stays off (SkeletonEnemy.Spawn is empty).
        SpawnTestSkeleton(death);
    }

    static void SpawnTestSkeleton(YardDeath death)
    {
        if (YardTuning.Current.debug != null && YardTuning.Current.debug.debugSpawnTestSkeleton
            && Object.FindObjectOfType<SkeletonEnemy>() == null)
        {
            var go = new GameObject("Skeleton (test)");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            go.AddComponent<CircleCollider2D>();
            death.testSkeleton = go.AddComponent<SkeletonEnemy>();
        }
    }

    // Called by YardCamp.Light. The most recently lit campfire is the respawn point,
    // even after it burns out. Moving it moves the respawn point with it.
    static bool hasRespawnBed;
    static Vector2 respawnBedPos;
    static bool useBedRespawn;

    public static void RememberLit(YardCamp camp)
    {
        if (camp != null)
        {
            lastLit = camp;
            useBedRespawn = false;
        }
    }

    public static void RememberBed(YardBuild bed)
    {
        if (bed != null)
        {
            hasRespawnBed = true;
            respawnBedPos = bed.transform.position;
            useBedRespawn = true;
        }
    }

    public static Vector2 RespawnBedPosition { get { return respawnBedPos; } }

    public static void ForgetBed()
    {
        if (!hasRespawnBed) return;
        hasRespawnBed = false;
        useBedRespawn = false;
    }

    // Breaking the shelter ends its use as a respawn point.
    public static void CheckRespawnBed()
    {
        if (!hasRespawnBed) return;
        Vector3 position;
        if (!YardBuild.FindRespawnBed(respawnBedPos, out position)) ForgetBed();
    }

    public static void CaptureRespawnBed(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.hasRespawnBed = hasRespawnBed;
        slot.respawnBedX = respawnBedPos.x;
        slot.respawnBedY = respawnBedPos.y;
        slot.useBedRespawn = useBedRespawn;
    }

    public static void RestoreRespawnBed(YardSave.Slot slot)
    {
        if (slot == null) { hasRespawnBed = false; useBedRespawn = false; return; }
        hasRespawnBed = slot.hasRespawnBed;
        respawnBedPos = new Vector2(slot.respawnBedX, slot.respawnBedY);
        useBedRespawn = slot.useBedRespawn;
    }

    public static YardCamp LastLit { get { return lastLit; } }

    void Awake()
    {
        instance = this;
        YardCozyArt.AttachProp(gameObject, "deathBag");
        BuildUi();
    }

    void Update()
    {
        if (YardPauseMenu.IsOpen) return;
        if (player == null)
        {
            player = Object.FindObjectOfType<TopDownWalker>();
            if (player == null) return;
        }
        if (!startKnown)
        {
            startSpot = player.transform.position;
            startKnown = true;
        }

        float dt = Time.unscaledDeltaTime;
        YardTuning.DeathGroup tune = YardTuning.Current.death;
        switch (phase)
        {
            case Phase.Alive:
                if (!player.Alive) BeginDeath();
                break;
            case Phase.FadeOut:
                t += dt;
                SetFade(Mathf.Clamp01(t / Mathf.Max(0.01f, tune.fadeOutSeconds)));
                if (t >= tune.fadeOutSeconds)
                {
                    Respawn();
                    phase = Phase.Hold;
                    t = 0f;
                }
                break;
            case Phase.Hold:
                t += dt;
                SetFade(1f);
                if (t >= tune.deadMessageSeconds)
                {
                    phase = Phase.FadeIn;
                    t = 0f;
                }
                break;
            case Phase.FadeIn:
                t += dt;
                SetFade(1f - Mathf.Clamp01(t / Mathf.Max(0.01f, tune.fadeInSeconds)));
                if (t >= tune.fadeInSeconds)
                {
                    SetFade(0f);
                    phase = Phase.Alive;
                }
                break;
        }
    }

    void BeginDeath()
    {
        phase = Phase.FadeOut;
        t = 0f;
        // The test is over once the player dies. Remove only the test skeleton so the
        // respawned player can recover the death bag without being attacked again.
        if (testSkeleton != null)
        {
            testSkeleton.gameObject.SetActive(false);
            Destroy(testSkeleton.gameObject);
            testSkeleton = null;
        }
        CloseMenus();
        DropBag();
        if (message != null) message.gameObject.SetActive(true);
    }

    void CloseMenus()
    {
        YardCamp open = YardCamp.Opened();
        if (open != null) open.Close();
        YardChest chest = YardChest.Relevant();
        if (chest != null && chest.IsOpen) chest.CloseFromKey();
        YardDeathBag bag = YardDeathBag.Opened();
        if (bag != null) bag.CloseStore();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
    }

    // Half of the occupied 5x4 pack slots (rounded down), picked at random, go into a bag
    // at the place of death. The hotbar and equipment stay with the player.
    void DropBag()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || player == null) return;
        var ids = new List<string>();
        var counts = new List<int>();
        pack.TakeDeathDrop(YardTuning.Current.death.packDropShare, ids, counts);
        if (ids.Count == 0) return;
        // The bag sprite has its pivot at the bottom, so put it on the ground at the player's feet.
        Vector2 feet = player.Feet();
        YardDeathBag.Spawn(new Vector3(feet.x, feet.y, 0f), ids, counts);
    }

    void Respawn()
    {
        if (player == null) return;
        YardTuning.DeathGroup tune = YardTuning.Current.death;

        // Move the clock first, because skipping time also drains thirst and hunger.
        YardTime clock = YardTime.Current;
        if (clock != null && tune.respawnSkipHours > 0f) clock.AddMinutes(tune.respawnSkipHours * 60f);

        Vector3 spot = startSpot;
        bool usedBed = false;
        if (useBedRespawn && hasRespawnBed)
        {
            Vector3 bedPosition;
            if (YardBuild.FindRespawnBed(respawnBedPos, out bedPosition))
            {
                spot = bedPosition;
                usedBed = true;
            }
            else ForgetBed();
        }
        if (!usedBed && lastLit != null)
        {
            // Stand just south of the fire so the player is not inside it.
            float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
            spot = lastLit.transform.position + new Vector3(0f, tile * 0.1f, 0f);
        }
        // Respawning south of a campfire near the southern coast can otherwise land in the ocean.
        if (YardWorldBounds.Enabled)
        {
            float t = YardWorldBounds.TileWorld;
            var feet = new Vector2(spot.x, spot.y - t);
            if (YardWorldBounds.IsDeepOceanBorder(feet))
            {
                Vector2 dry = YardWorldBounds.FindDryLandInside(YardChunks.Current.WorldSeed, feet);
                spot = new Vector3(dry.x, dry.y + t, spot.z);
            }
        }
        spot.z = player.transform.position.z;
        player.transform.position = spot;
        player.Revive(tune.respawnHealth, tune.respawnThirst, tune.respawnHunger);
    }

    void SetFade(float alpha)
    {
        if (fade == null) return;
        fade.gameObject.SetActive(alpha > 0.001f);
        fade.color = new Color(0f, 0f, 0f, alpha);
        if (message != null)
        {
            message.color = new Color(0.85f, 0.12f, 0.10f, Mathf.Clamp01((alpha - 0.5f) * 2f));
            if (alpha <= 0.001f) message.gameObject.SetActive(false);
        }
    }

    void BuildUi()
    {
        var canvasGo = new GameObject("DeathCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var fadeGo = new GameObject("Fade");
        fadeGo.transform.SetParent(canvasGo.transform, false);
        fade = fadeGo.AddComponent<Image>();
        fade.color = new Color(0f, 0f, 0f, 0f);
        // Blocks clicks on the pack and other UI while the screen is covered.
        fade.raycastTarget = true;
        var frt = fade.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;

        var textGo = new GameObject("Message");
        textGo.transform.SetParent(canvasGo.transform, false);
        message = textGo.AddComponent<Text>();
        message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (message.font == null) message.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        message.text = "You died";
        message.fontSize = 72;
        message.alignment = TextAnchor.MiddleCenter;
        message.color = new Color(0.85f, 0.12f, 0.10f, 0f);
        message.raycastTarget = false;
        message.horizontalOverflow = HorizontalWrapMode.Overflow;
        message.verticalOverflow = VerticalWrapMode.Overflow;
        var trt = message.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        fadeGo.SetActive(false);
        textGo.SetActive(false);
    }
}

// A small bag left where the player died. It holds the stacks dropped on death and
// opens like the chest: E to open or close, click, right click, and shift-click to move items.
// It disappears when emptied, or after the tuned number of game days.
public class YardDeathBag : MonoBehaviour, IYardStore
{
    public const int Slots = 20;

    static int claimedFrame = -1;
    static Sprite bagSprite;

    public static bool ClaimedE { get { return claimedFrame == Time.frameCount; } }

    string[] ids = new string[Slots];
    int[] counts = new int[Slots];
    Image[] icons = new Image[Slots];
    Text[] marks = new Text[Slots];
    Text[] countTexts = new Text[Slots];
    GameObject panel;
    GameObject canvasGo;
    Text prompt;
    Font font;
    SpriteRenderer body;
    TopDownWalker player;
    float tile;
    float expiresAt = -1f;
    bool open;

    public bool IsOpen { get { return open && panel != null && panel.activeSelf; } }
    public bool StoreOpen { get { return IsOpen; } }
    public RectTransform StorePanel { get { return panel != null ? panel.GetComponent<RectTransform>() : null; } }

    public static YardDeathBag Opened()
    {
        foreach (YardDeathBag bag in Object.FindObjectsOfType<YardDeathBag>())
            if (bag.IsOpen) return bag;
        return null;
    }

    public static YardDeathBag Spawn(Vector3 at, List<string> dropIds, List<int> dropCounts)
    {
        var go = new GameObject("DeathBag");
        go.transform.position = at;
        var bag = go.AddComponent<YardDeathBag>();
        int n = Mathf.Min(Slots, dropIds.Count);
        for (int i = 0; i < n; i++)
        {
            bag.ids[i] = dropIds[i];
            bag.counts[i] = dropCounts[i];
        }
        YardTime clock = YardTime.Current;
        float now = clock != null ? clock.GameMinutes : 0f;
        bag.expiresAt = now + Mathf.Max(0f, YardTuning.Current.death.bagLifetimeDays) * 1440f;
        return bag;
    }

    void Awake()
    {
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = BagSprite();
        if (body.sprite.name == "DeathBagPlaceholder")
        {
            // Fallback sack only: about half a tile wide.
            float world = body.sprite.rect.width / Mathf.Max(1f, body.sprite.pixelsPerUnit);
            float s = tile * 0.55f / Mathf.Max(0.0001f, world);
            transform.localScale = new Vector3(s, s, 1f);
        }
        else
        {
            // The real art is drawn at its native size (64 PPU).
            transform.localScale = Vector3.one;
        }
        BuildUi();
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();

        YardTime clock = YardTime.Current;
        if (clock != null && expiresAt >= 0f && clock.GameMinutes >= expiresAt)
        {
            Remove();
            return;
        }
        if (IsEmpty() && !HeldFromThis())
        {
            Remove();
            return;
        }

        if (open && (player == null || !player.Alive || YardDeath.InDeath || !Near(tile * 2f))) Close();

        bool near = player != null && player.Alive && Near(tile * 1.35f);
        if (prompt != null) prompt.gameObject.SetActive(!open && near && this == Nearest());

        if (YardDeath.InDeath) return;
        if (YardPauseMenu.BlocksInput || YardWorldMap.BlocksInput || !Input.GetKeyDown(KeyCode.E) || YardInteract.EConsumedFor(YardInteract.EKind.DeathBag, this) || claimedFrame == Time.frameCount) return;
        if (open)
        {
            Close();
            claimedFrame = Time.frameCount;
            YardInteract.ConsumeE();
            return;
        }
        if (!near) return;
        Open();
        claimedFrame = Time.frameCount;
        YardInteract.ConsumeE();
    }

    void LateUpdate()
    {
        if (body == null) return;
        float foot = body.bounds.min.y;
        body.sortingOrder = YardFit.FootOrder(foot) - 1;
        if (IsOpen) AlignToPack();
    }

    bool Near(float range)
    {
        if (player == null) return false;
        // Ground distance from the player's feet to the bag.
        return Vector2.Distance(transform.position, player.Feet()) <= range;
    }

    static YardDeathBag Nearest()
    {
        TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
        if (p == null) return null;
        YardDeathBag best = null;
        float bestD = float.MaxValue;
        foreach (YardDeathBag bag in Object.FindObjectsOfType<YardDeathBag>())
        {
            float d = Vector2.Distance(bag.transform.position, p.Feet());
            if (d < bestD)
            {
                bestD = d;
                best = bag;
            }
        }
        return best;
    }

    bool CloserOtherNear()
    {
        if (player == null) return false;
        float mine = Vector2.Distance(transform.position, player.Feet());
        YardChest chest = YardChest.Relevant();
        if (chest != null && Vector2.Distance(chest.transform.position, player.transform.position) <= tile * 1.25f
            && Vector2.Distance(chest.transform.position, player.transform.position) <= mine) return true;
        foreach (YardCamp camp in Object.FindObjectsOfType<YardCamp>())
        {
            float d = Vector2.Distance(camp.transform.position, player.Feet());
            if (d <= tile * 1.35f && d <= mine) return true;
        }
        return false;
    }

    bool IsEmpty()
    {
        for (int i = 0; i < Slots; i++)
            if (!string.IsNullOrEmpty(ids[i]) && counts[i] > 0) return false;
        return true;
    }

    bool HeldFromThis()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !pack.Holding) return false;
        YardDeathBag from = pack.HeldFrom as YardDeathBag;
        return from == this;
    }

    void Remove()
    {
        if (open) Close();
        if (canvasGo != null) Destroy(canvasGo);
        Destroy(gameObject);
    }

    void Open()
    {
        open = true;
        if (panel != null) panel.SetActive(true);
        if (prompt != null) prompt.gameObject.SetActive(false);
        Paint();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && !pack.IsOpen) pack.SetOpen(true);
        AlignToPack();
    }

    void Close()
    {
        open = false;
        if (panel != null) panel.SetActive(false);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
    }

    public void CloseStore()
    {
        if (open) Close();
    }

    void AlignToPack()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.PanelRoot == null || panel == null) return;
        RectTransform pr = pack.PanelRoot;
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pr.anchoredPosition + new Vector2(0f, -(pr.sizeDelta.y + 8f));
        YardWindowFit.Apply(pack);
    }

    public void ShiftClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ShiftFromStore(this, index);
    }

    public void Click(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ClickStore(this, index);
    }

    public void AltClick(int index)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.AltClickStore(this, index);
    }

    bool Valid(int index)
    {
        return index >= 0 && index < Slots;
    }

    public bool Peek(int index, out string id, out int count)
    {
        id = null;
        count = 0;
        if (!Valid(index)) return false;
        if (string.IsNullOrEmpty(ids[index]) || counts[index] <= 0) return false;
        id = ids[index];
        count = counts[index];
        return true;
    }

    public bool LiftOne(int index, out string id, out int fill)
    {
        fill = -1;
        return LiftOne(index, out id);
    }

    public bool LiftOne(int index, out string id)
    {
        id = null;
        int count;
        if (!Peek(index, out id, out count)) return false;
        counts[index] = count - 1;
        if (counts[index] <= 0) ids[index] = null;
        Paint();
        return true;
    }

    public bool Lift(int index, out string id, out int count, out int fill)
    {
        fill = -1;
        return Lift(index, out id, out count);
    }

    public bool Lift(int index, out string id, out int count)
    {
        id = null;
        count = 0;
        if (!Peek(index, out id, out count)) return false;
        ids[index] = null;
        counts[index] = 0;
        Paint();
        return true;
    }

    public bool Place(int index, string id, int count, int fill, out string displacedId, out int displacedCount, out int displacedFill)
    {
        displacedFill = -1;
        return Place(index, id, count, out displacedId, out displacedCount);
    }

    public bool Place(int index, string id, int count, out string displacedId, out int displacedCount)
    {
        displacedId = null;
        displacedCount = 0;
        if (!Valid(index) || string.IsNullOrEmpty(id) || count <= 0) return false;
        bool filled = !string.IsNullOrEmpty(ids[index]) && counts[index] > 0;
        if (!filled)
        {
            ids[index] = id;
            counts[index] = count;
            Paint();
            return true;
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (ids[index] == id && pack != null && pack.Stacks(id))
        {
            counts[index] += count;
            Paint();
            return true;
        }
        displacedId = ids[index];
        displacedCount = counts[index];
        ids[index] = id;
        counts[index] = count;
        Paint();
        return true;
    }

    public bool PlaceOne(int index, string id, int fill)
    {
        return PlaceOne(index, id);
    }

    public bool PlaceOne(int index, string id)
    {
        if (!Valid(index) || string.IsNullOrEmpty(id)) return false;
        bool filled = !string.IsNullOrEmpty(ids[index]) && counts[index] > 0;
        if (!filled)
        {
            ids[index] = id;
            counts[index] = 1;
            Paint();
            return true;
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (ids[index] == id && pack != null && pack.Stacks(id))
        {
            counts[index]++;
            Paint();
            return true;
        }
        return false;
    }

    public void Restore(int index, string id, int count, int fill)
    {
        Restore(index, id, count);
    }

    public void Restore(int index, string id, int count)
    {
        if (string.IsNullOrEmpty(id) || count <= 0) return;
        if (Valid(index) && (string.IsNullOrEmpty(ids[index]) || counts[index] <= 0))
        {
            ids[index] = id;
            counts[index] = count;
            Paint();
            return;
        }
        for (int i = 0; i < Slots; i++)
        {
            if (string.IsNullOrEmpty(ids[i]) || counts[i] <= 0)
            {
                ids[i] = id;
                counts[i] = count;
                Paint();
                return;
            }
        }
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.Give(id, count);
    }

    void Paint()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        for (int i = 0; i < Slots; i++)
        {
            bool filled = !string.IsNullOrEmpty(ids[i]) && counts[i] > 0;
            if (icons[i] != null)
            {
                icons[i].gameObject.SetActive(filled);
                if (filled)
                {
                    if (pack == null || !pack.PaintItem(ids[i], icons[i], marks[i]))
                    {
                        icons[i].sprite = null;
                        icons[i].color = Color.white;
                        if (marks[i] != null) marks[i].text = "?";
                    }
                }
                else if (marks[i] != null)
                    marks[i].text = "";
            }
            if (countTexts[i] != null)
            {
                countTexts[i].gameObject.SetActive(filled && counts[i] > 1);
                if (filled) countTexts[i].text = counts[i].ToString();
            }
        }
    }

    void BuildUi()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        canvasGo = new GameObject("DeathBagCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        if (YardCozyArt.UiEnabled)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
        }
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }
        canvasGo.AddComponent<GraphicRaycaster>();

        prompt = MakeText("Prompt", canvasGo.transform, "E  Open bag", 22, TextAnchor.MiddleCenter);
        var pr = prompt.rectTransform;
        pr.anchorMin = new Vector2(0.5f, 0f);
        pr.anchorMax = new Vector2(0.5f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 118f);
        pr.sizeDelta = new Vector2(280f, 32f);
        prompt.raycastTarget = false;
        prompt.gameObject.SetActive(false);

        var root = NewImage("BagLoot", canvasGo.transform);
        YardTuning.GridInventoryGroup bagGrid = YardTuning.Current.gridInventory;
        float slot = YardCozyArt.UiEnabled ? bagGrid.EffectiveCellSize : 70f;
        float gap = YardCozyArt.UiEnabled ? Mathf.Max(2f, bagGrid.cellGutter) : 8f;
        float pad = YardCozyArt.UiEnabled ? 38f : 16f;
        float gridW = 5f * slot + 4f * gap;
        float gridH = 4f * slot + 3f * gap;
        float height = gridH + pad * 2f;
        var rt = root.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(28f, -480f);
        rt.sizeDelta = new Vector2(gridW + pad * 2f, height);
        if (!YardInventoryArt.Apply(root, "window/window_frame_9slice", true))
        {
            root.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
            var rim = root.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
            rim.effectDistance = new Vector2(3f, -3f);
        }
        if (YardCozyArt.UiEnabled)
        {
            var header = NewImage("Header", root.transform);
            var hrt = header.rectTransform;
            hrt.anchorMin = new Vector2(0.5f, 1f);
            hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, 6f);
            hrt.sizeDelta = new Vector2(Mathf.Min(bagGrid.headerWidth, gridW + pad), bagGrid.headerHeight);
            header.raycastTarget = false;
            if (!YardInventoryArt.Apply(header, "window/header_plate_9slice", true))
                header.color = new Color(0.16f, 0.14f, 0.11f, 0.96f);
            Text bTitle = MakeText("Title", header.transform, "Death Bag", 18, TextAnchor.MiddleCenter);
            bTitle.rectTransform.anchorMin = Vector2.zero;
            bTitle.rectTransform.anchorMax = Vector2.one;
            bTitle.rectTransform.offsetMin = Vector2.zero;
            bTitle.rectTransform.offsetMax = Vector2.zero;
            bTitle.raycastTarget = false;
        }
        panel = root.gameObject;
        YardWindowFit.Register(root.rectTransform);

        for (int i = 0; i < Slots; i++)
        {
            int col = i % 5;
            int row = i / 5;
            var frame = NewImage("Slot" + i, root.transform);
            var fr = frame.rectTransform;
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(0f, 0f);
            fr.pivot = new Vector2(0.5f, 0.5f);
            fr.anchoredPosition = new Vector2(pad + col * (slot + gap) + slot * 0.5f, height - pad - row * (slot + gap) - slot * 0.5f);
            fr.sizeDelta = new Vector2(slot, slot);
            if (!YardInventoryArt.Apply(frame, "grid/cell_normal", false))
                frame.color = new Color(0.227f, 0.227f, 0.227f, 1f);
            var click = frame.gameObject.AddComponent<DeathBagSlot>();
            click.bag = this;
            click.index = i;

            var icon = NewImage("Icon", frame.transform);
            icon.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
            icon.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
            icon.rectTransform.offsetMin = Vector2.zero;
            icon.rectTransform.offsetMax = Vector2.zero;
            icon.raycastTarget = false;
            icons[i] = icon;

            Text mark = MakeText("Mark", icon.transform, "", 28, TextAnchor.MiddleCenter);
            mark.rectTransform.anchorMin = Vector2.zero;
            mark.rectTransform.anchorMax = Vector2.one;
            mark.rectTransform.offsetMin = Vector2.zero;
            mark.rectTransform.offsetMax = Vector2.zero;
            mark.raycastTarget = false;
            marks[i] = mark;

            Text count = MakeText("Count", frame.transform, "", 16, TextAnchor.LowerRight);
            count.rectTransform.anchorMin = Vector2.zero;
            count.rectTransform.anchorMax = Vector2.one;
            count.rectTransform.offsetMin = new Vector2(0f, 2f);
            count.rectTransform.offsetMax = new Vector2(-4f, 0f);
            count.raycastTarget = false;
            countTexts[i] = count;
        }
        panel.SetActive(false);
        Paint();
    }

    Image NewImage(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.AddComponent<Image>();
    }

    Text MakeText(string name, Transform parent, string value, int size, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = align;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    // Uses Resources/DeathBag. If that sprite is missing, falls back to a small brown sack drawn in code.
    static Sprite BagSprite()
    {
        if (bagSprite != null) return bagSprite;
        bagSprite = Resources.Load<Sprite>("DeathBag");
        if (bagSprite != null) return bagSprite;
        const int w = 24;
        const int h = 22;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.20f, 0.12f, 0.06f, 1f);
        Color cloth = new Color(0.55f, 0.38f, 0.20f, 1f);
        Color light = new Color(0.68f, 0.50f, 0.28f, 1f);
        Color tie = new Color(0.80f, 0.70f, 0.42f, 1f);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = clear;
                float cx = (x + 0.5f - w * 0.5f);
                // Body: a rounded sack, wider at the bottom.
                if (y < 15)
                {
                    float half = 6f + y * 0.35f;
                    if (y < 2) half -= (2 - y) * 1.5f;
                    if (Mathf.Abs(cx) <= half) c = cx < -1f ? light : cloth;
                    if (Mathf.Abs(cx) > half - 1.2f && Mathf.Abs(cx) <= half) c = outline;
                    if (y < 1 && Mathf.Abs(cx) <= half) c = outline;
                }
                else if (y < 17)
                {
                    if (Mathf.Abs(cx) <= 4.5f) c = tie; // tied neck
                }
                else
                {
                    // Open top, flaring out.
                    float half = 3.5f + (y - 17) * 0.8f;
                    if (Mathf.Abs(cx) <= half) c = cloth;
                    if (Mathf.Abs(cx) > half - 1.2f && Mathf.Abs(cx) <= half) c = outline;
                    if (y >= h - 1 && Mathf.Abs(cx) <= half) c = outline;
                }
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        bagSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.1f), 64f);
        bagSprite.name = "DeathBagPlaceholder";
        return bagSprite;
    }
}

public class DeathBagSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    public YardDeathBag bag;
    public int index;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (bag == null) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift) bag.ShiftClick(index);
            else bag.Click(index);
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
            bag.AltClick(index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (bag == null) return;
        string id;
        int count;
        if (!bag.Peek(index, out id, out count)) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.ShowName(pack.ItemName(id), (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null) pack.HideName();
    }
}
