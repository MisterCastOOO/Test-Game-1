using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Bow and arrows (card/bow-arrows).
// With the bow selected on the hotbar, an attack (left click, Space or J) shoots one arrow
// toward the mouse cursor. The arrow flies in a straight line and hits the first living
// skeleton, debug enemy, or the practice dummy in its path. Damage uses the Bow weapon skill.
// Where the arrow stops it is either left on the ground as a pickup (recoverable) or lost,
// rolled with the YardTuning chance. All numbers are in YardTuning, Bow group.
public class YardBow : MonoBehaviour
{
    static YardBow current;
    static Sprite arrowSprite;

    TopDownWalker walker;
    YardPack pack;
    SwordSwing swing;
    float shotStart = -1f;
    bool shotDone;
    YardWeaponStats shotStats;
    string message;
    float messageUntil;
    Text banner;
    readonly List<YardArrowFlight> flying = new List<YardArrowFlight>();

    static YardTuning.BowGroup T { get { return YardTuning.Current.bow; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (current != null) return;
        current = FindObjectOfType<YardBow>();
        if (current == null) current = new GameObject("YardBow").AddComponent<YardBow>();
    }

    public static bool HoldingBow()
    {
        return YardWeapons.SelectedId() == "bow";
    }

    // Called by the player when an attack starts with the bow selected.
    // Returns false when there is no arrow to shoot, so no stamina is spent.
    public static bool CanShoot()
    {
        YardPack p = FindObjectOfType<YardPack>();
        if (p != null && p.Count("arrow") > 0) return true;
        if (current != null) current.Say("No arrows");
        return false;
    }

    public static void BeginShot(YardWeaponStats stats)
    {
        if (current == null) return;
        current.shotStart = Time.time;
        current.shotDone = false;
        current.shotStats = stats;
    }

    public static void CancelShot()
    {
        if (current == null) return;
        current.shotStart = -1f;
        current.shotDone = true;
    }

    void Awake()
    {
        if (current == null) current = this;
    }

    void Update()
    {
        if (walker == null) walker = FindObjectOfType<TopDownWalker>();
        if (walker == null) return;
        if (!walker.Attacking)
        {
            shotStart = -1f;
            shotDone = false;
            return;
        }
        if (shotDone || shotStart < 0f) return;
        if (shotStats.type != YardWeaponType.Bow) return;
        if (Time.time - shotStart < shotStats.hitContactSeconds / Mathf.Max(0.01f, walker.AttackSpeed)) return;
        shotDone = true;
        Shoot();
    }

    void Shoot()
    {
        if (pack == null) pack = FindObjectOfType<YardPack>();
        if (pack == null) return;
        if (!pack.Consume("arrow", 1))
        {
            Say("No arrows");
            return;
        }
        Vector2 dir = AimAtMouse();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 start = (Vector2)walker.transform.position + dir * tile * 0.4f;
        int damage = YardWeaponSkills.DamageWithSkill(shotStats);
        var go = new GameObject("Arrow (flying)");
        go.transform.position = start;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ArrowSprite();
        sr.sortingOrder = 300;
        float world = sr.sprite.rect.width / Mathf.Max(1f, sr.sprite.pixelsPerUnit);
        float s = tile * Mathf.Max(0.05f, T.arrowLengthTiles) / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        YardCozyArt.AttachProp(go, "arrowFlight");
        var flight = go.AddComponent<YardArrowFlight>();
        flight.Begin(start, dir, damage, tile);
        flying.Add(flight);
    }

    Vector2 AimAtMouse()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 m = Input.mousePosition;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(m.x, m.y, -cam.transform.position.z));
            Vector2 d = (Vector2)w - (Vector2)walker.transform.position;
            if (d.sqrMagnitude > 0.0004f) return d.normalized;
        }
        return walker.AimDirection();
    }

    public void Forget(YardArrowFlight f)
    {
        flying.Remove(f);
    }

    // Arrows still in the air when the game saves are written as ground arrows where they are,
    // so quitting mid-flight does not lose them.
    public static void AppendFlyingToSave(YardSave.Slot slot)
    {
        if (current == null || slot == null || YardChunks.Current == null) return;
        foreach (YardArrowFlight f in current.flying)
        {
            if (f == null || f.Done) continue;
            // Same recover chance as when the arrow lands, so saving mid-flight does not always keep it.
            float chance = Mathf.Clamp(T.arrowRecoverChancePercent, 0f, 100f) / 100f;
            if (Random.Range(0f, 1f) >= chance) continue;
            YardChunks.ChunkCoord c = YardChunks.Current.WorldToChunk(f.Position);
            YardSave.ChunkData data = null;
            foreach (YardSave.ChunkData cd in slot.chunks)
                if (cd != null && cd.cx == c.x && cd.cy == c.y) { data = cd; break; }
            if (data == null)
            {
                data = new YardSave.ChunkData { cx = c.x, cy = c.y };
                slot.chunks.Add(data);
            }
            data.drops.Add(YardArrowFlight.DropDataAt(f.Position));
        }
    }

    public static Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        Sprite loaded = Resources.Load<Sprite>("Items/Arrow");
        if (loaded != null) { arrowSprite = loaded; return arrowSprite; }
        // Placeholder: a thin brown shaft with a grey head, pointing right.
        const int w = 32;
        const int h = 6;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[w * h];
        Color shaft = new Color(0.55f, 0.38f, 0.20f, 1f);
        Color head = new Color(0.75f, 0.76f, 0.80f, 1f);
        Color fletch = new Color(0.85f, 0.85f, 0.80f, 1f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = new Color(0f, 0f, 0f, 0f);
                if (y >= 2 && y <= 3 && x < 28) c = shaft;
                if (x >= 27 && y >= 1 && y <= 4) c = head;
                if (x < 5 && (y == 1 || y == 4)) c = fletch;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 64f);
        return arrowSprite;
    }

    void Say(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + Mathf.Max(0.1f, T.noArrowsMessageSeconds);
    }

    void LateUpdate()
    {
        bool show = !string.IsNullOrEmpty(message) && Time.unscaledTime <= messageUntil;
        if (!show)
        {
            if (banner != null && banner.gameObject.activeSelf) banner.gameObject.SetActive(false);
            return;
        }
        if (banner == null) BuildBanner();
        if (banner == null) return;
        banner.text = message;
        if (!banner.gameObject.activeSelf) banner.gameObject.SetActive(true);
    }

    void BuildBanner()
    {
        var canvasGo = new GameObject("BowCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 141;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var go = new GameObject("NoArrows");
        go.transform.SetParent(canvasGo.transform, false);
        banner = go.AddComponent<Text>();
        banner.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (banner.font == null) banner.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        banner.fontSize = 26;
        banner.alignment = TextAnchor.MiddleCenter;
        banner.color = new Color(1f, 0.85f, 0.7f);
        banner.raycastTarget = false;
        banner.horizontalOverflow = HorizontalWrapMode.Overflow;
        var rt = banner.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 140f);
        rt.sizeDelta = new Vector2(600f, 40f);
    }
}

// One arrow in flight.
public class YardArrowFlight : MonoBehaviour
{
    Vector2 pos;
    Vector2 dir;
    int damage;
    float tile = 1f;
    float travelled;
    bool done;
    SpriteRenderer body;

    public bool Done { get { return done; } }
    public Vector2 Position { get { return pos; } }

    static YardTuning.BowGroup T { get { return YardTuning.Current.bow; } }

    public void Begin(Vector2 start, Vector2 direction, int hitDamage, float tileSize)
    {
        pos = start;
        dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
        damage = hitDamage;
        tile = tileSize;
        body = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        if (done) return;
        float step = tile * Mathf.Max(0.1f, T.arrowSpeedTilesPerSecond) * Time.deltaTime;
        float range = tile * Mathf.Max(0.5f, T.arrowRangeTiles);
        if (travelled + step > range) step = range - travelled;

        // Check a few points along this frame's movement so fast arrows do not skip a target.
        int samples = Mathf.Max(1, Mathf.CeilToInt(step / (tile * 0.2f)));
        for (int i = 1; i <= samples; i++)
        {
            Vector2 at = pos + dir * (step * i / samples);
            if (TryHit(at))
            {
                pos = at;
                Finish(true);
                return;
            }
        }
        pos += dir * step;
        travelled += step;
        transform.position = pos;
        if (travelled >= range - 0.0001f) Finish(false);
    }

    bool TryHit(Vector2 at)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(at, tile * Mathf.Max(0.05f, T.arrowHitRadiusTiles));
        if (hits == null) return false;
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            SkeletonEnemy bone = hit.GetComponent<SkeletonEnemy>();
            if (bone != null && bone.Alive)
            {
                bone.Hit(damage);
                YardWeaponSkills.AwardHit(YardWeaponType.Bow);
                return true;
            }
            PracticeDummy dummy = hit.GetComponent<PracticeDummy>();
            if (dummy != null)
            {
                dummy.Hit(damage);
                return true;
            }
            if (YardArrowTargets.Hit(hit, damage)) return true;
        }
        return false;
    }

    // hitTarget: the arrow struck something. Either way it may be recovered from the ground.
    void Finish(bool hitTarget)
    {
        done = true;
        float chance = Mathf.Clamp(T.arrowRecoverChancePercent, 0f, 100f) / 100f;
        if (Random.Range(0f, 1f) < chance)
        {
            Vector2 at = pos;
            if (hitTarget) at -= dir * tile * 0.3f;
            YardTwig.Restore(DropDataAt(at));
        }
        YardBow bow = FindObjectOfType<YardBow>();
        if (bow != null) bow.Forget(this);
        Destroy(gameObject);
    }

    public static YardSave.DropData DropDataAt(Vector2 at)
    {
        return new YardSave.DropData
        {
            id = "arrow",
            spritePath = "Items/Arrow",
            lengthTiles = Mathf.Max(0.05f, T.arrowGroundLengthTiles),
            x = at.x,
            y = at.y,
            count = 1
        };
    }
}

// Other cards (debug enemies, animals) can register targets that arrows can hit.
public static class YardArrowTargets
{
    public delegate bool HitHandler(Collider2D hit, int damage);
    static readonly List<HitHandler> handlers = new List<HitHandler>();

    public static void Register(HitHandler handler)
    {
        if (handler != null && !handlers.Contains(handler)) handlers.Add(handler);
    }

    public static bool Hit(Collider2D hit, int damage)
    {
        for (int i = 0; i < handlers.Count; i++)
            if (handlers[i](hit, damage)) return true;
        return false;
    }
}
