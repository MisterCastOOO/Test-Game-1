using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Reusable enemy and animal behaviors (card/enemy-behaviors): chase, flee and guard.
//
// Put a YardActor on any enemy or animal, then add ONE behavior component:
//   YardChaseBehavior  walks toward the player once it notices them, and attacks in reach.
//   YardFleeBehavior   runs away from the player when it notices them or is hurt.
//   YardGuardBehavior  stays at its post, chases a player who comes near the post,
//                      and walks back when the player leaves or gets too far away.
// Detection uses the shared hook YardDetection, so sneaking shortens how far they notice
// the player (when card/sneaking is also merged). All numbers are in YardTuning, Enemy Behaviors.
//
// Normal skeleton spawning stays disabled. To try the behaviors, press the debug key
// (F8 by default) to spawn one DEBUG chaser, one DEBUG fleer and one DEBUG guard.

public enum YardActorKind { Chaser, Fleer, Guard }

// Shared body for anything that uses a behavior: health, placeholder look, being hit.
public class YardActor : MonoBehaviour
{
    public static readonly List<YardActor> All = new List<YardActor>();

    public YardActorKind kind;
    public int maxHealth = 40;
    public int Health { get; private set; }
    public bool Alive { get { return Health > 0; } }
    public Vector2 Home { get; private set; }
    public bool Hurt { get; private set; }
    YardChunks areaWorld;
    YardSave.AreaEnemyData areaSpawn;
    public bool IsAreaEnemy { get { return areaSpawn != null; } }
    public bool IsMoving { get { return Time.time - lastMoveTime < 0.12f; } }
    public bool IsHitFlashing { get { return flash > 0f; } }
    public float AttackVisualTime { get { return attackVisualTime; } }
    public Vector2 FacingDir { get { return facingDir; } }
    float lastMoveTime = -10f;
    float attackVisualTime;
    Vector2 facingDir = Vector2.down;

    public void NotifyAttackVisual() { attackVisualTime = 0.35f; }

    public void AttachAreaSpawn(YardChunks world, YardSave.AreaEnemyData data)
    {
        areaWorld = world;
        areaSpawn = data;
        if (data.health > 0) Health = Mathf.Clamp(data.health, 1, maxHealth);
        name = kind == YardActorKind.Chaser ? "Test chaser" : kind == YardActorKind.Fleer ? "Test fleer" : "Test guard";
        TextMesh label = GetComponentInChildren<TextMesh>();
        if (label != null) label.text = name;
    }

    bool CanStep(Vector2 from, Vector2 to)
    {
        if (areaSpawn == null) return true;
        return areaWorld != null && areaWorld.AreaEnemyCanMove(from, to);
    }

    SpriteRenderer body;
    Transform barBack;
    Transform barFill;
    static Sprite square;
    static Sprite barSprite;
    float flash;
    bool dead;
    float tile = 1f;
    CircleCollider2D col;

    static YardTuning.EnemyBehaviorsGroup T { get { return YardTuning.Current.enemyBehaviors; } }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public void Setup(YardActorKind actorKind)
    {
        kind = actorKind;
        maxHealth = Mathf.Max(1, T.debugActorHealth);
        Health = maxHealth;
        Home = transform.position;
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        body = GetComponent<SpriteRenderer>();
        if (body == null) body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = Square();
        body.color = KindColor(kind);
        float size = tile * Mathf.Max(0.1f, T.debugActorSizeTiles);
        float world = body.sprite.rect.width / Mathf.Max(1f, body.sprite.pixelsPerUnit);
        transform.localScale = new Vector3(size / world, size / world, 1f);
        col = GetComponent<CircleCollider2D>();
        if (col == null) col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = world * 0.45f;
        BuildLabel();
        BuildBar();
        if (kind == YardActorKind.Chaser) YardCozyArt.AttachWolf(gameObject, this);
        else if (kind == YardActorKind.Guard) YardCozyArt.AttachActorNpc(gameObject, this, "guard");
        else if (kind == YardActorKind.Fleer) YardCozyArt.AttachActorNpc(gameObject, this, "bandit");
    }

    public static Color KindColor(YardActorKind k)
    {
        if (k == YardActorKind.Chaser) return new Color(0.75f, 0.18f, 0.16f);
        if (k == YardActorKind.Fleer) return new Color(0.85f, 0.75f, 0.35f);
        return new Color(0.25f, 0.35f, 0.80f);
    }

    public static string KindName(YardActorKind k)
    {
        if (k == YardActorKind.Chaser) return "DEBUG chaser";
        if (k == YardActorKind.Fleer) return "DEBUG fleer";
        return "DEBUG guard";
    }

    static Sprite Square()
    {
        if (square != null) return square;
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[16 * 16];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                px[y * 16 + x] = (x == 0 || y == 0 || x == 15 || y == 15) ? new Color(0.08f, 0.06f, 0.05f) : Color.white;
        tex.SetPixels(px);
        tex.Apply();
        square = Sprite.Create(tex, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f), 64f);
        return square;
    }

    void BuildLabel()
    {
        var go = new GameObject("DebugLabel");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        var tm = go.AddComponent<TextMesh>();
        tm.text = KindName(kind);
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (tm.font == null) tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        tm.fontSize = 32;
        tm.characterSize = 0.035f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 450;
    }

    static Sprite BarSprite()
    {
        if (barSprite != null) return barSprite;
        var tex = new Texture2D(1, 1);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        barSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0f, 0.5f), 1f);
        return barSprite;
    }

    Transform MakeBar(string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = BarSprite();
        sr.color = color;
        sr.sortingOrder = 400;
        return go.transform;
    }

    void BuildBar()
    {
        barBack = MakeBar("BarBack", new Color(0.16f, 0.05f, 0.05f, 1f));
        barFill = MakeBar("BarFill", new Color(0.80f, 0.13f, 0.11f, 1f));
    }

    public void Hit(int amount)
    {
        if (!Alive) return;
        Health = Mathf.Max(0, Health - Mathf.Max(0, amount));
        YardHitFeedback.OnHit(transform.position, "enemy");
        Hurt = true;
        flash = 0.12f;
        if (!Alive)
        {
            if (areaSpawn != null)
            {
                areaSpawn.dead = true;
                areaSpawn.health = 0;
                areaSpawn.diedAt = YardAnimal.Now;
                areaSpawn.x = transform.position.x;
                areaSpawn.y = transform.position.y;
            }
            if (col != null) col.enabled = false;
            // Looting (card/loot-bodies): the dead enemy stays as a body the player can loot.
            foreach (YardBehavior b in GetComponentsInChildren<YardBehavior>()) b.enabled = false;
            if (body != null) body.color = new Color(0.35f, 0.30f, 0.28f, 1f);
            string k = kind == YardActorKind.Chaser ? "chaser" : kind == YardActorKind.Fleer ? "fleer" : "guard";
            YardLootBody.MakeBody(gameObject, k);
            if (IsAreaEnemy) YardContracts.NotifyEnemyKill();
            dead = true;
        }
    }

    // Called by the behavior after it has reacted to being hurt.
    public void ClearHurt() { Hurt = false; }

    // Move toward a world point at a speed in tiles per second. Stops at stopDistance tiles.
    public void MoveToward(Vector2 target, float tilesPerSecond, float stopDistanceTiles)
    {
        Vector2 here = transform.position;
        Vector2 to = target - here;
        float dist = to.magnitude;
        float stop = stopDistanceTiles * tile;
        if (dist <= stop || dist < 0.0001f) return;
        Vector2 step = to / dist * tilesPerSecond * tile * Time.deltaTime * YardTraps.SpeedMultiplier(here);
        if (step.magnitude > dist - stop) step = to / dist * (dist - stop);
        if (CanStep(here, here + step)) { transform.position = here + step; lastMoveTime = Time.time; facingDir = to.normalized; }
    }

    public void MoveAway(Vector2 threat, float tilesPerSecond)
    {
        Vector2 here = transform.position;
        Vector2 away = here - threat;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.right;
        Vector2 next = here + away.normalized * tilesPerSecond * tile * Time.deltaTime * YardTraps.SpeedMultiplier(here);
        if (CanStep(here, next)) { transform.position = next; lastMoveTime = Time.time; facingDir = away.normalized; }
    }

    void Update()
    {
        if (attackVisualTime > 0f) attackVisualTime -= Time.deltaTime;
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            if (body != null) body.color = new Color(1f, 0.65f, 0.65f);
        }
        else if (body != null) body.color = dead ? new Color(0.35f, 0.30f, 0.28f, 1f) : KindColor(kind);
    }

    void LateUpdate()
    {
        if (body != null) body.sortingOrder = YardFit.FootOrder(transform.position.y - tile * 0.3f);
        if (barBack == null) return;
        float s = Mathf.Max(0.001f, transform.lossyScale.x);
        float width = tile * 0.72f / s;
        float height = tile * 0.07f / s;
        float y = tile * 0.55f / s;
        float frac = maxHealth <= 0 ? 0f : Mathf.Clamp01((float)Health / maxHealth);
        barBack.localPosition = new Vector3(-width * 0.5f, y, 0f);
        barBack.localScale = new Vector3(width, height, 1f);
        barFill.localPosition = barBack.localPosition;
        barFill.localScale = new Vector3(Mathf.Max(0.0001f, width * frac), height * 0.62f, 1f);
    }
}

// Base class: finds the player and offers helpers. Behaviors decide movement in Tick.
public abstract class YardBehavior : MonoBehaviour
{
    protected YardActor actor;
    protected TopDownWalker player;
    protected float attackCooldown;

    protected static YardTuning.EnemyBehaviorsGroup T { get { return YardTuning.Current.enemyBehaviors; } }
    protected float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    protected virtual void Awake()
    {
        actor = GetComponent<YardActor>();
    }

    protected bool PlayerReady()
    {
        if (actor == null) actor = GetComponent<YardActor>();
        if (player == null) player = FindObjectOfType<TopDownWalker>();
        return actor != null && actor.Alive && player != null && player.Alive && !YardDeath.InDeath;
    }

    protected float DistanceToPlayerTiles()
    {
        return Vector2.Distance(transform.position, player.transform.position) / Tile;
    }

    // Uses the shared detection hook when it exists (card/sneaking). Without it, the plain range.
    protected bool NoticesPlayer(float baseRangeTiles)
    {
        return YardEnemySight.Notices(transform.position, baseRangeTiles);
    }

    protected void TryAttack(int damage)
    {
        attackCooldown -= Time.deltaTime;
        if (attackCooldown > 0f) return;
        if (DistanceToPlayerTiles() > T.attackReachTiles) return;
        if (actor.IsAreaEnemy && YardChunks.Current != null && YardChunks.Current.SpawnAreaExcluded(player.Feet(), true)) return;
        attackCooldown = Mathf.Max(0.1f, T.attackCooldownSeconds);
        if (actor != null) actor.NotifyAttackVisual();
        player.CombatHit(damage, transform.position);
    }

    void Update()
    {
        if (!PlayerReady()) return;
        Tick();
    }

    protected abstract void Tick();
}

// Detection helper. card/sneaking replaces the body with the shared hook.
public static class YardEnemySight
{
    public static bool Notices(Vector2 observer, float baseRangeTiles)
    {
        return YardDetection.NoticesPlayer(observer, baseRangeTiles);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RegisterArrowTargets()
    {
        YardArrowTargets.Register((hit, damage) =>
        {
            if (hit == null) return false;
            YardActor actor = hit.GetComponent<YardActor>();
            if (actor == null || !actor.Alive) return false;
            actor.Hit(damage);
            return true;
        });
    }
}

// Chase: once the player is noticed, follow them and attack when close. Gives up when the
// player gets farther than giveUpTiles.
public class YardChase : YardBehavior
{
    public float detectionTiles = -1f;
    public float giveUpTiles = -1f;
    public float speedTilesPerSecond = -1f;
    public int damage = -1;
    bool chasing;

    public bool Chasing { get { return chasing; } }

    protected override void Tick()
    {
        float detect = detectionTiles > 0f ? detectionTiles : T.chaseDetectionTiles;
        float giveUp = giveUpTiles > 0f ? giveUpTiles : T.chaseGiveUpTiles;
        float speed = speedTilesPerSecond > 0f ? speedTilesPerSecond : T.chaseSpeedTilesPerSecond;
        int dmg = damage >= 0 ? damage : T.chaseDamage;
        float dist = DistanceToPlayerTiles();
        if (!chasing && NoticesPlayer(detect)) chasing = true;
        else if (chasing && dist > Mathf.Max(detect, giveUp)) chasing = false;
        if (!chasing) return;
        actor.MoveToward(player.transform.position, speed, T.attackReachTiles * 0.8f);
        TryAttack(dmg);
    }
}

// Flee: runs away from the player while the player is noticed, or for a short time after being hurt.
public class YardFlee : YardBehavior
{
    public float detectionTiles = -1f;
    public float speedTilesPerSecond = -1f;
    float scaredUntil;

    public bool Fleeing { get; private set; }

    protected override void Tick()
    {
        float detect = detectionTiles > 0f ? detectionTiles : T.fleeDetectionTiles;
        float speed = speedTilesPerSecond > 0f ? speedTilesPerSecond : T.fleeSpeedTilesPerSecond;
        if (actor.Hurt)
        {
            actor.ClearHurt();
            scaredUntil = Time.time + Mathf.Max(0f, T.fleeAfterHitSeconds);
        }
        Fleeing = NoticesPlayer(detect) || Time.time < scaredUntil;
        if (Fleeing) actor.MoveAway(player.transform.position, speed);
    }
}

// Guard: stays at its post. Chases a player who comes within guardRadiusTiles of the post,
// and returns to the post when the player leaves or the guard is pulled farther than leashTiles.
public class YardGuard : YardBehavior
{
    public float guardRadiusTiles = -1f;
    public float leashTiles = -1f;
    public float speedTilesPerSecond = -1f;
    public int damage = -1;
    bool engaged;

    public bool Engaged { get { return engaged; } }

    protected override void Tick()
    {
        float radius = guardRadiusTiles > 0f ? guardRadiusTiles : T.guardRadiusTiles;
        float leash = leashTiles > 0f ? leashTiles : T.guardLeashTiles;
        float speed = speedTilesPerSecond > 0f ? speedTilesPerSecond : T.guardSpeedTilesPerSecond;
        int dmg = damage >= 0 ? damage : T.guardDamage;
        Vector2 home = actor.Home;
        float playerFromHome = Vector2.Distance(player.transform.position, home) / Tile;
        float selfFromHome = Vector2.Distance(transform.position, home) / Tile;

        if (!engaged && playerFromHome <= radius && NoticesPlayer(radius)) engaged = true;
        else if (engaged && (playerFromHome > Mathf.Max(radius, T.guardGiveUpTiles) || selfFromHome > leash)) engaged = false;

        if (engaged)
        {
            actor.MoveToward(player.transform.position, speed, T.attackReachTiles * 0.8f);
            TryAttack(dmg);
        }
        else if (selfFromHome > 0.1f)
        {
            actor.MoveToward(home, T.guardReturnSpeedTilesPerSecond, 0.05f);
        }
    }
}

// DEBUG ONLY. Press the debug spawn key (F8) to place one chaser, one fleer and one guard
// near the player. Press it again to remove them. Nothing spawns unless the key is pressed,
// and normal skeleton spawning stays disabled.
public class YardDebugBehaviorSpawn : MonoBehaviour
{
    readonly List<YardActor> spawned = new List<YardActor>();
    Text label;

    static YardTuning.EnemyBehaviorsGroup T { get { return YardTuning.Current.enemyBehaviors; } }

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
        if (FindObjectOfType<YardDebugBehaviorSpawn>() != null) return;
        new GameObject("DEBUG Enemy Behaviors").AddComponent<YardDebugBehaviorSpawn>();
    }

    void Update()
    {
        if (!T.debugSpawnKeyEnabled) return;
        KeyCode key = T.debugSpawnKey;
        if (key == KeyCode.None || !Input.GetKeyDown(key)) return;
        spawned.RemoveAll(a => a == null);
        if (spawned.Count > 0)
        {
            // Dead test enemies are lootable bodies. Leave them so their loot is not lost.
            foreach (YardActor a in spawned) if (a != null && a.Alive) Destroy(a.gameObject);
            spawned.Clear();
            return;
        }
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float d = Mathf.Max(1f, T.debugSpawnDistanceTiles) * tile;
        Vector2 p = player.transform.position;
        spawned.Add(Spawn(YardActorKind.Chaser, p + new Vector2(-d, d * 0.6f)));
        spawned.Add(Spawn(YardActorKind.Fleer, p + new Vector2(d, d * 0.6f)));
        spawned.Add(Spawn(YardActorKind.Guard, p + new Vector2(0f, d * 1.4f)));
    }

    public static YardActor Spawn(YardActorKind kind, Vector2 at)
    {
        var go = new GameObject(YardActor.KindName(kind));
        go.transform.position = at;
        YardActor actor = go.AddComponent<YardActor>();
        actor.Setup(kind);
        if (kind == YardActorKind.Chaser) go.AddComponent<YardChase>();
        else if (kind == YardActorKind.Fleer) go.AddComponent<YardFlee>();
        else go.AddComponent<YardGuard>();
        return actor;
    }

    void LateUpdate()
    {
        bool show = T.debugSpawnKeyEnabled;
        if (!show)
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }
        if (label == null) BuildLabel();
        if (label != null && !label.gameObject.activeSelf) label.gameObject.SetActive(true);
    }

    void BuildLabel()
    {
        var canvasGo = new GameObject("DebugBehaviorCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Below the inventory canvas (120) so the banner never covers the inventory hints.
        canvas.sortingOrder = 110;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var go = new GameObject("DebugHint");
        go.transform.SetParent(canvasGo.transform, false);
        label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 18;
        label.alignment = TextAnchor.UpperLeft;
        label.color = new Color(1f, 0.9f, 0.4f);
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.text = "DEBUG: press " + T.debugSpawnKey + " to spawn or remove test enemies (chaser, fleer, guard)";
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = YardTuning.Current.qaFixes.debugBannerPosition;
        rt.sizeDelta = new Vector2(800f, 30f);
    }
}
