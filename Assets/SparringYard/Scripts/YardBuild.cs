using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Player-built camp pieces: wood walls, wood doors, camp beds, placed storage chests,
// and placed workbenches. Detects enclosed shelters via grid flood fill and spawns an
// automatic thatch roof that hides while the player is inside. Saved per chunk.
[DefaultExecutionOrder(-15)]
public class YardBuild : MonoBehaviour
{
    public struct TileCoord : System.IEquatable<TileCoord>
    {
        public int x;
        public int y;
        public TileCoord(int x, int y) { this.x = x; this.y = y; }
        public static TileCoord zero { get { return new TileCoord(0, 0); } }
        public static TileCoord operator +(TileCoord a, TileCoord b) { return new TileCoord(a.x + b.x, a.y + b.y); }
        public bool Equals(TileCoord other) { return x == other.x && y == other.y; }
        public override bool Equals(object obj) { return obj is TileCoord && Equals((TileCoord)obj); }
        public override int GetHashCode() { unchecked { return (x * 397) ^ y; } }
    }

    public enum PieceKind
    {
        Wall = 0,
        Door = 1,
        Bed = 2,
        Chest = 3,
        Workbench = 4,
        DryingRack = 5
    }

    public static readonly List<YardBuild> ActivePieces = new List<YardBuild>();

    static bool menuRegistered;
    static Sprite wallSprite;
    static Sprite doorClosedSprite;
    static Sprite doorOpenSprite;
    static Sprite bedSprite;
    static Sprite roofTileSprite;

    // Enclosed shelter detection state.
    class ShelterRegion
    {
        public readonly HashSet<TileCoord> interior = new HashSet<TileCoord>();
        public readonly HashSet<TileCoord> allTiles = new HashSet<TileCoord>();
        public readonly List<SpriteRenderer> roofRenderers = new List<SpriteRenderer>();
        public GameObject roofRoot;
    }

    static readonly List<ShelterRegion> shelters = new List<ShelterRegion>();
    static readonly HashSet<TileCoord> shelteredTiles = new HashSet<TileCoord>();
    static bool sheltersDirty = true;
    static int lastCampCount = -1;
    static int lastRoofUpdateFrame = -1;

    PieceKind kind;
    YardDryingRack rack;
    public YardDryingRack Rack { get { return rack; } }
    bool isOpen;
    SpriteRenderer body;
    TextMesh prompt;
    MeshRenderer promptRend;
    YardChest placedChest;
    YardWorkbench placedBench;

    public PieceKind Kind { get { return kind; } }
    public bool IsOpen { get { return isOpen; } }
    public bool BlocksMovement
    {
        get
        {
            if (kind == PieceKind.Wall || kind == PieceKind.Chest || kind == PieceKind.Workbench || kind == PieceKind.DryingRack) return true;
            if (kind == PieceKind.Door) return !isOpen;
            return false;
        }
    }

    public static bool IsBuildItem(string itemId)
    {
        return itemId == "campWall" || itemId == "campDoor" || itemId == "campBed" || itemId == "dryingRack"
            ;
    }

    public static string KindToItemId(PieceKind k)
    {
        switch (k)
        {
            case PieceKind.Wall: return "campWall";
            case PieceKind.Door: return "campDoor";
            case PieceKind.Bed: return "campBed";
            case PieceKind.Chest: return "chest";
            case PieceKind.Workbench: return "workbench";
            case PieceKind.DryingRack: return "dryingRack";
            default: return "campWall";
        }
    }

    public static string KindDisplayName(PieceKind k)
    {
        switch (k)
        {
            case PieceKind.Wall: return "Wood wall";
            case PieceKind.Door: return "Wood door";
            case PieceKind.Bed: return "Camp bed";
            case PieceKind.Chest: return "Storage chest";
            case PieceKind.Workbench: return "Workbench";
            case PieceKind.DryingRack: return "Drying rack";
            default: return "Structure";
        }
    }

    public static bool ItemIdToKind(string id, out PieceKind k)
    {
        if (id == "campWall") { k = PieceKind.Wall; return true; }
        if (id == "campDoor") { k = PieceKind.Door; return true; }
        if (id == "campBed") { k = PieceKind.Bed; return true; }
        if (id == "campChest") { k = PieceKind.Chest; return true; }
        if (id == "campBench") { k = PieceKind.Workbench; return true; }
        if (id == "dryingRack") { k = PieceKind.DryingRack; return true; }
        k = PieceKind.Wall;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!menuRegistered)
        {
            menuRegistered = true;
            YardDefense.RegisterObjectMenu(() => UnderCursor() != null);
        }
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (YardSave.InMenu())
        {
            ActivePieces.Clear();
            ClearShelters();
            sheltersDirty = true;
        }
    }

    void OnEnable()
    {
        if (!ActivePieces.Contains(this)) ActivePieces.Add(this);
        sheltersDirty = true;
    }

    void OnDisable()
    {
        ActivePieces.Remove(this);
        sheltersDirty = true;
        if (ActivePieces.Count == 0) ClearShelters();
    }

    void Init(PieceKind pieceKind, bool openState, List<YardSave.SlotItem> savedChestItems)
    {
        kind = pieceKind;
        isOpen = openState;
        EnsureSprites();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        if (kind == PieceKind.Chest)
        {
            var sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = YardFit.FootOrder(transform.position.y);
            body = sr;
            placedChest = gameObject.AddComponent<YardChest>();
            placedChest.isPlaced = true;
            if (savedChestItems != null && savedChestItems.Count > 0)
                placedChest.RestoreLoot(savedChestItems);
        }
        else if (kind == PieceKind.Workbench)
        {
            placedBench = gameObject.AddComponent<YardWorkbench>();
            placedBench.isPlaced = true;
        }
        else if (kind == PieceKind.DryingRack)
        {
            body = gameObject.AddComponent<SpriteRenderer>();
            body.sprite = YardDryingRack.PlaceholderSprite();
            YardCozyArt.AttachProp(gameObject, "dryingRack");
            body.sortingOrder = YardFit.FootOrder(transform.position.y);
            transform.localScale = new Vector3(tile, tile, 1f);
            rack = gameObject.AddComponent<YardDryingRack>();
        }
        else
        {
            body = gameObject.AddComponent<SpriteRenderer>();
            transform.localScale = new Vector3(tile, tile, 1f);
            Paint();
            string cozyKind = kind == PieceKind.Wall ? "campWall" : kind == PieceKind.Door ? "campDoor" : kind == PieceKind.Bed ? "campBed" : null;
            if (cozyKind != null) YardCozyArt.AttachProp(gameObject, cozyKind);
        }

        if (kind == PieceKind.Door || kind == PieceKind.Bed)
        {
            var pGo = new GameObject("Prompt");
            pGo.transform.SetParent(transform, false);
            pGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            pGo.transform.localScale = Vector3.one;
            prompt = pGo.AddComponent<TextMesh>();
            prompt.characterSize = BuildTuning().labelCharacterSize;
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (builtin != null) prompt.font = builtin;
            prompt.alignment = TextAlignment.Center;
            prompt.anchor = TextAnchor.LowerCenter;
            prompt.fontSize = 36;
            prompt.color = new Color(0.98f, 0.96f, 0.88f, 1f);
            promptRend = pGo.GetComponent<MeshRenderer>();
            if (promptRend != null) promptRend.sortingOrder = 16000;
            pGo.SetActive(false);
        }

        sheltersDirty = true;
    }

    void Paint()
    {
        if (body == null) return;
        if (kind == PieceKind.Wall) body.sprite = wallSprite;
        else if (kind == PieceKind.Door) body.sprite = isOpen ? doorOpenSprite : doorClosedSprite;
        else if (kind == PieceKind.Bed) body.sprite = bedSprite;

        int order = YardFit.FootOrder(transform.position.y);
        if (kind == PieceKind.Bed) order -= 5;
        body.sortingOrder = order;
    }

    public string CozyWallPath()
    {
        TileCoord self = WorldToTile(transform.position);
        bool horiz = false, vert = false;
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild other = ActivePieces[i];
            if (other == null || other == this) continue;
            if (other.kind != PieceKind.Wall && other.kind != PieceKind.Door) continue;
            TileCoord o = WorldToTile(other.transform.position);
            int dx = Mathf.Abs(o.x - self.x);
            int dy = Mathf.Abs(o.y - self.y);
            if (dx == 1 && dy == 0) horiz = true;
            else if (dx == 0 && dy == 1) vert = true;
        }
        if (horiz && vert) return "Camp/camp_wall_post";
        if (vert && !horiz) return "Camp/camp_wall_v";
        return "Camp/camp_wall_h";
    }

    void Update()
    {
        if (YardCamp.ActiveCamps.Count != lastCampCount)
        {
            lastCampCount = YardCamp.ActiveCamps.Count;
            sheltersDirty = true;
        }
        if (sheltersDirty)
            RefreshShelters();

        if (lastRoofUpdateFrame != Time.frameCount)
        {
            lastRoofUpdateFrame = Time.frameCount;
            UpdateShelterRoofs();
        }

        if (kind == PieceKind.Door || kind == PieceKind.Bed)
            UpdateInteract();
    }


    static int buildClaimFrame = -1;
    public static bool ClaimedE { get { return buildClaimFrame == Time.frameCount; } }

    // The single door or bed that receives E this frame. Nearest interactable wins,
    // independent of script execution order. Open windows keep E for closing them.
    static int targetFrame = -1;
    static YardBuild cachedTarget;

    public static YardBuild InteractTarget()
    {
        if (targetFrame == Time.frameCount) return cachedTarget != null ? cachedTarget : null;
        targetFrame = Time.frameCount;
        cachedTarget = FindInteractTarget();
        return cachedTarget;
    }

    static YardBuild FindInteractTarget()
    {
        if (ActivePieces.Count == 0 || YardDeath.InDeath || YardSleep.IsSleeping) return null;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return null;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 feet = walker.Feet();

        YardBuild best = null;
        float bestD = tile * BuildTuning().interactRangeTiles;
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild p = ActivePieces[i];
            if (p == null || (p.kind != PieceKind.Door && p.kind != PieceKind.Bed)) continue;
            float d = Vector2.Distance(feet, p.transform.position);
            if (d <= bestD && (best == null || d < bestD)) { best = p; bestD = d; }
        }
        if (best == null) return null;
        if (YardChest.AnyBusy() || YardCamp.Opened() != null || YardDeathBag.Opened() != null || YardCamp.IsMoving)
            return null;

        YardChest chest = YardChest.Relevant();
        if (chest != null && Vector2.Distance(chest.transform.position, walker.transform.position) <= tile * 1.25f
            && Vector2.Distance(chest.transform.position, feet) < bestD) return null;

        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
        {
            YardCamp c = YardCamp.ActiveCamps[i];
            if (c == null) continue;
            float d = Vector2.Distance(c.transform.position, feet);
            if (d <= tile * 1.35f && d < bestD) return null;
        }
        foreach (YardDeathBag bag in Object.FindObjectsOfType<YardDeathBag>())
        {
            if (bag == null) continue;
            float d = Vector2.Distance(bag.transform.position, feet);
            if (d <= tile * 1.35f && d < bestD) return null;
        }
        return best;
    }

    public static bool HasPriorityE()
    {
        return ClaimedE || InteractTarget() != null;
    }

    void UpdateInteract()
    {
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive || YardSleep.IsSleeping || YardDeath.InDeath)
        {
            if (prompt != null) prompt.gameObject.SetActive(false);
            return;
        }

        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = tile * BuildTuning().interactRangeTiles;
        bool inRange = Vector2.Distance(walker.Feet(), transform.position) <= range;
        bool near = inRange && InteractTarget() == this;

        if (prompt != null)
        {
            prompt.gameObject.SetActive(near);
            if (near)
            {
                if (kind == PieceKind.Door)
                    prompt.text = isOpen ? "[E] Close door" : "[E] Open door";
                else if (kind == PieceKind.Bed)
                    prompt.text = IsBedSheltered(this) ? "[E] Sleep (Sheltered)" : "Bed (Enclose with walls, door & campfire)";
            }
        }

        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool packOpen = pack != null && pack.IsOpen;
        if (near && Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.Build, this) && !YardInteract.BlocksWorldE && !ClaimedE && !packOpen && !YardAct.IsOpen)
        {
            buildClaimFrame = Time.frameCount;
            YardInteract.ConsumeE();
            if (kind == PieceKind.Door)
            {
                ToggleDoor();
            }
            else if (kind == PieceKind.Bed)
            {
                TrySleepInBed();
            }
        }
    }

    public void ToggleDoor()
    {
        if (this == null || kind != PieceKind.Door) return;
        if (!InReach(BuildTuning().interactRangeTiles, "Move closer to use this door.")) return;
        isOpen = !isOpen;
        Paint();
    }

    public void TrySleepInBed()
    {
        if (this == null || kind != PieceKind.Bed) return;
        if (!InReach(BuildTuning().interactRangeTiles, "Move closer to the bed.")) return;
        if (!IsBedSheltered(this))
        {
            YardHud.ShowMessage("Finish enclosing the shelter (walls, door, campfire, and bed) to sleep safely.");
            return;
        }
        if (!YardSleep.IsNight())
        {
            YardHud.ShowMessage("You can sleep in your shelter bed at night (after 20:00).");
            return;
        }
        YardSleep.BeginAtBed(this);
    }

    bool InReach(float rangeTiles, string message)
    {
        if (this == null) return false;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive || YardDeath.InDeath) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), transform.position) > tile * rangeTiles)
        {
            YardHud.ShowMessage(message);
            return false;
        }
        return true;
    }

    public void TryRemove()
    {
        if (this == null || removed) return;
        if (!InReach(BuildTuning().placementRangeTiles, "Move closer to remove this piece.")) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return;
        if (kind == PieceKind.Chest && placedChest != null)
        {
            if (!placedChest.IsEmpty())
            {
                YardHud.ShowMessage("Empty the chest before removing it.");
                return;
            }
            placedChest.CloseFromKey();
        }
        string itemId = KindToItemId(kind);
        if (!pack.Give(itemId, 1))
        {
            YardHud.ShowMessage("Your pack is full — make room to pick this up.");
            return;
        }
        removed = true;
        ActivePieces.Remove(this);
        sheltersDirty = true;
        Destroy(gameObject);
        if (kind == PieceKind.Bed && Vector2.Distance(transform.position, YardDeath.RespawnBedPosition) < YardFit.TileWorld() * 0.5f)
            YardDeath.ForgetBed();
        YardDeath.CheckRespawnBed();
    }

    bool removed;

    public static Vector3 PushOutOfBuildings(Vector3 position, float pad)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float half = tile * 0.46f + pad;
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild p = ActivePieces[i];
            if (p == null || !p.BlocksMovement) continue;
            Vector3 c = p.transform.position;
            float left = position.x - (c.x - half);
            float right = (c.x + half) - position.x;
            float down = position.y - (c.y - half);
            float up = (c.y + half) - position.y;
            if (left <= 0f || right <= 0f || down <= 0f || up <= 0f) continue;
            float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
            if (nearest == left) position.x = c.x - half;
            else if (nearest == right) position.x = c.x + half;
            else if (nearest == down) position.y = c.y - half;
            else position.y = c.y + half;
        }
        return position;
    }

    public Bounds SolidBounds()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float half = tile * 0.46f;
        var b = new Bounds();
        b.SetMinMax(
            new Vector3(transform.position.x - half, transform.position.y - half, -1f),
            new Vector3(transform.position.x + half, transform.position.y + half, 1f));
        return b;
    }

    public YardSave.BuildPieceData Capture()
    {
        var data = new YardSave.BuildPieceData
        {
            x = transform.position.x,
            y = transform.position.y,
            kind = (int)kind,
            isOpen = isOpen
        };
        if (kind == PieceKind.Chest && placedChest != null)
            data.chestItems = placedChest.CaptureLoot();
        if (kind == PieceKind.DryingRack && rack != null)
            rack.Capture(data);
        return data;
    }

    public static YardBuild Restore(YardSave.BuildPieceData data, Transform parent = null)
    {
        PieceKind k = (PieceKind)Mathf.Clamp(data.kind, 0, 5);
        var go = new GameObject("Build_" + k);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(data.x, data.y, 0f);
        YardBuild piece = go.AddComponent<YardBuild>();
        piece.Init(k, data.isOpen, data.chestItems);
        if (piece.rack != null) piece.rack.Restore(data);
        return piece;
    }

    public static bool Occupies(Vector2 at)
    {
        float minDist = Mathf.Max(0.0001f, YardFit.TileWorld()) * 0.72f;
        for (int i = 0; i < ActivePieces.Count; i++)
            if (ActivePieces[i] != null && Vector2.Distance(ActivePieces[i].transform.position, at) < minDist) return true;
        return false;
    }

    public static bool CanPlaceAt(TopDownWalker walker, Vector2 at)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (walker != null)
        {
            float dist = Vector2.Distance(walker.Feet(), at);
            if (dist > tile * BuildTuning().placementRangeTiles) return false;
            if (dist < tile * 0.55f || WorldToTile(walker.Feet()).Equals(WorldToTile(new Vector3(at.x, at.y, 0f)))) return false;
        }
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return false;

        float minDist = tile * 0.72f;
        for (int i = 0; i < ActivePieces.Count; i++)
            if (ActivePieces[i] != null && Vector2.Distance(ActivePieces[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            if (YardCamp.ActiveCamps[i] != null && Vector2.Distance(YardCamp.ActiveCamps[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Trees.Count; i++)
            if (YardSolids.Trees[i] != null && Vector2.Distance(YardSolids.Trees[i].transform.position, at) < minDist) return false;
        YardChest starterChest = YardChest.Starter();
        if (starterChest != null && Vector2.Distance(starterChest.transform.position, at) < minDist) return false;
        foreach (YardWorkbench bench in Object.FindObjectsOfType<YardWorkbench>())
            if (bench != null && !bench.isPlaced && Vector2.Distance(bench.transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Stumps.Count; i++)
            if (YardSolids.Stumps[i] != null && Vector2.Distance(YardSolids.Stumps[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Bushes.Count; i++)
            if (YardSolids.Bushes[i] != null && !YardSolids.Bushes[i].IsBroken && Vector2.Distance(YardSolids.Bushes[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Boulders.Count; i++)
            if (YardSolids.Boulders[i] != null && !YardSolids.Boulders[i].IsBroken && Vector2.Distance(YardSolids.Boulders[i].transform.position, at) < minDist) return false;
        return true;
    }

    public static bool TryPlace(TopDownWalker walker, string itemId)
    {
        PieceKind k;
        if (!ItemIdToKind(itemId, out k)) return false;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return false;
        if (!CanPlaceAt(walker, at)) return false;

        var go = new GameObject("Build_" + k);
        go.transform.position = new Vector3(at.x, at.y, 0f);
        YardBuild piece = go.AddComponent<YardBuild>();
        piece.Init(k, false, null);
        return true;
    }

    public static YardBuild UnderCursor()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        YardBuild best = null;
        float bestD = 999f;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild piece = ActivePieces[i];
            if (piece == null) continue;
            float d = Vector2.Distance(world, piece.transform.position);
            if (d > tile * 0.65f || d >= bestD) continue;
            bestD = d;
            best = piece;
        }
        return best;
    }

    public void OpenMenu()
    {
        if (YardChest.AnyBusy() || YardCamp.Opened() != null || YardCamp.IsMoving || YardSleep.IsSleeping || YardDeathBag.Opened() != null)
        {
            YardAct.Hide();
            return;
        }
        var choices = new List<YardAct.Choice>();
        if (kind == PieceKind.Door)
            choices.Add(new YardAct.Choice { label = isOpen ? "Close door" : "Open door", act = ToggleDoor });
        else if (kind == PieceKind.Bed)
            choices.Add(new YardAct.Choice { label = IsBedSheltered(this) ? "Sleep in bed" : "Sleep (needs enclosed shelter)", act = TrySleepInBed });
        else if (kind == PieceKind.DryingRack && rack != null)
            rack.AddChoices(choices);

        choices.Add(new YardAct.Choice { label = "Remove " + KindDisplayName(kind), act = TryRemove });
        YardAct.Show(Input.mousePosition, choices);
    }

    // --- Enclosed shelter detection (grid flood fill) ---

    public static TileCoord WorldToTile(Vector3 pos)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        return new TileCoord(Mathf.FloorToInt(pos.x / tile), Mathf.FloorToInt(pos.y / tile));
    }

    public static Vector3 TileToWorld(TileCoord t)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        return new Vector3(t.x * tile + tile * 0.5f, t.y * tile + tile * 0.5f, 0f);
    }

    // Public API for weather and warmth systems: true when worldPos is inside a finished shelter.
    public static bool IsSheltered(Vector3 worldPos)
    {
        if (sheltersDirty) RefreshShelters();
        return shelteredTiles.Contains(WorldToTile(worldPos));
    }

    public static bool IsBedSheltered(YardBuild bed)
    {
        if (bed == null || bed.kind != PieceKind.Bed) return false;
        return IsSheltered(bed.transform.position);
    }

    public static YardBuild FindBedNear(Vector2 worldPos)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild p = ActivePieces[i];
            if (p != null && p.kind == PieceKind.Bed && Vector2.Distance(p.transform.position, worldPos) <= tile * 0.8f)
                return p;
        }
        return null;
    }

    static void ClearShelters()
    {
        for (int i = 0; i < shelters.Count; i++)
            if (shelters[i].roofRoot != null) Object.Destroy(shelters[i].roofRoot);
        shelters.Clear();
        shelteredTiles.Clear();
    }

    public static bool FindRespawnBed(Vector2 worldPos, out Vector3 position)
    {
        position = Vector3.zero;
        YardBuild loaded = FindBedNear(worldPos);
        if (loaded != null)
        {
            if (!IsBedSheltered(loaded)) return false;
            position = loaded.transform.position;
            return true;
        }
        // The player may die far from camp. Rebuild detection from saved chunks too.
        sheltersDirty = true;
        RefreshShelters();
        TileCoord target = WorldToTile(new Vector3(worldPos.x, worldPos.y, 0f));
        if (!unloadedBeds.Contains(target) || !shelteredTiles.Contains(target)) return false;
        position = new Vector3(worldPos.x, worldPos.y, 0f);
        return true;
    }

    static readonly HashSet<TileCoord> unloadedBeds = new HashSet<TileCoord>();

    public static void MarkSheltersDirty()
    {
        sheltersDirty = true;
    }

    public static void RefreshShelters()
    {
        sheltersDirty = false;
        ClearShelters();
        unloadedBeds.Clear();

        var pieces = new List<YardSave.BuildPieceData>();
        var fires = new List<YardSave.CampData>();
        if (YardChunks.Current != null) YardChunks.Current.AddUnloadedBuildingData(pieces, fires);

        var wallOrDoor = new Dictionary<TileCoord, PieceKind>();
        var beds = new List<TileCoord>();
        var loadedBedTiles = new HashSet<TileCoord>();
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild p = ActivePieces[i];
            if (p == null) continue;
            TileCoord t = WorldToTile(p.transform.position);
            if (p.kind == PieceKind.Wall || p.kind == PieceKind.Door)
                wallOrDoor[t] = p.kind;
            else if (p.kind == PieceKind.Bed)
            {
                beds.Add(t);
                loadedBedTiles.Add(t);
            }
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            YardSave.BuildPieceData p = pieces[i];
            TileCoord t = WorldToTile(new Vector3(p.x, p.y, 0f));
            PieceKind k = (PieceKind)p.kind;
            if (k == PieceKind.Wall || k == PieceKind.Door)
                wallOrDoor[t] = k;
            else if (k == PieceKind.Bed)
            {
                beds.Add(t);
                unloadedBeds.Add(t);
            }
        }
        if (beds.Count == 0 || wallOrDoor.Count < 8) return;

        var campTiles = new HashSet<TileCoord>();
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            if (YardCamp.ActiveCamps[i] != null)
                campTiles.Add(WorldToTile(YardCamp.ActiveCamps[i].transform.position));
        for (int i = 0; i < fires.Count; i++)
            campTiles.Add(WorldToTile(new Vector3(fires[i].x, fires[i].y, 0f)));
        if (campTiles.Count == 0) return;

        int maxTiles = Mathf.Clamp(BuildTuning().maxShelterTiles, 4, 256);
        var checkedInterior = new HashSet<TileCoord>();
        TileCoord[] dirs = { new TileCoord(1, 0), new TileCoord(-1, 0), new TileCoord(0, 1), new TileCoord(0, -1) };

        EnsureSprites();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        for (int b = 0; b < beds.Count; b++)
        {
            TileCoord start = beds[b];
            if (checkedInterior.Contains(start) || wallOrDoor.ContainsKey(start)) continue;

            var visited = new HashSet<TileCoord>();
            var boundary = new HashSet<TileCoord>();
            var queue = new Queue<TileCoord>();
            visited.Add(start);
            queue.Enqueue(start);

            bool leaked = false;
            bool hasDoor = false;
            bool hasCamp = false;

            while (queue.Count > 0)
            {
                TileCoord cur = queue.Dequeue();
                if (campTiles.Contains(cur)) hasCamp = true;
                if (visited.Count > maxTiles)
                {
                    leaked = true;
                    break;
                }
                for (int d = 0; d < 4; d++)
                {
                    TileCoord nxt = cur + dirs[d];
                    PieceKind bk;
                    if (wallOrDoor.TryGetValue(nxt, out bk))
                    {
                        boundary.Add(nxt);
                        if (bk == PieceKind.Door) hasDoor = true;
                        continue;
                    }
                    if (!visited.Contains(nxt))
                    {
                        visited.Add(nxt);
                        queue.Enqueue(nxt);
                    }
                }
            }

            foreach (TileCoord t in visited) checkedInterior.Add(t);
            if (leaked || !hasDoor || !hasCamp) continue;

            var region = new ShelterRegion();
            region.roofRoot = new GameObject("ShelterRoof");
            foreach (TileCoord t in visited)
            {
                region.interior.Add(t);
                region.allTiles.Add(t);
                shelteredTiles.Add(t);

                var tileGo = new GameObject("RoofTile");
                tileGo.transform.SetParent(region.roofRoot.transform, false);
                tileGo.transform.position = TileToWorld(t);
                tileGo.transform.localScale = new Vector3(tile, tile, 1f);
                var sr = tileGo.AddComponent<SpriteRenderer>();
                sr.sprite = roofTileSprite;
                sr.sortingOrder = 5000;
                YardCozyArt.AttachProp(tileGo, "campRoof");
                region.roofRenderers.Add(sr);
            }
            int roofOrder = YardFit.FootOrder(TileToWorld(start).y);
            foreach (TileCoord bt in boundary)
            {
                region.allTiles.Add(bt);
                shelteredTiles.Add(bt);
                // Draw above the contents, but behind objects standing south of the shelter.
                int order = YardFit.FootOrder(TileToWorld(bt).y - tile * 0.5f) + 4;
                if (order > roofOrder) roofOrder = order;
            }
            bool anyLoaded = false;
            foreach (TileCoord t in region.allTiles)
                if (YardChunks.Current == null || YardChunks.Current.IsPositionLoaded(TileToWorld(t))) { anyLoaded = true; break; }
            if (!anyLoaded)
            {
                Object.Destroy(region.roofRoot);
                region.roofRoot = null;
                region.roofRenderers.Clear();
            }
            foreach (SpriteRenderer roof in region.roofRenderers)
                roof.sortingOrder = Mathf.Clamp(roofOrder, -32768, 32767);
            shelters.Add(region);
        }

        UpdateShelterRoofs();
    }

    static void UpdateShelterRoofs()
    {
        if (shelters.Count == 0) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        bool hasPlayer = walker != null;
        TileCoord pTile = hasPlayer ? WorldToTile(walker.Feet()) : TileCoord.zero;

        for (int i = 0; i < shelters.Count; i++)
        {
            ShelterRegion reg = shelters[i];
            bool playerInside = hasPlayer && reg.allTiles.Contains(pTile);
            for (int r = 0; r < reg.roofRenderers.Count; r++)
            {
                SpriteRenderer sr = reg.roofRenderers[r];
                if (sr != null) sr.enabled = !playerInside;
            }
        }
    }

    static YardTuning.CampBuildGroup BuildTuning()
    {
        return YardTuning.Current.campBuild != null ? YardTuning.Current.campBuild : new YardTuning.CampBuildGroup();
    }

    static void EnsureSprites()
    {
        if (wallSprite != null) return;
        wallSprite = MakeWallSprite();
        doorClosedSprite = MakeDoorSprite(false);
        doorOpenSprite = MakeDoorSprite(true);
        bedSprite = MakeBedSprite();
        roofTileSprite = MakeRoofSprite();
    }

    static Sprite MakeWallSprite()
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color log = new Color(0.46f, 0.30f, 0.16f);
        Color dark = new Color(0.32f, 0.20f, 0.10f);
        Color thatch = new Color(0.72f, 0.62f, 0.28f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                bool edge = x == 0 || x == 15 || y == 0 || y == 15;
                bool plank = y % 4 == 0;
                Color c = edge ? dark : (y >= 13 ? thatch : (plank ? dark : log));
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }

    static Sprite MakeDoorSprite(bool open)
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color frame = new Color(0.34f, 0.22f, 0.11f);
        Color panel = new Color(0.58f, 0.40f, 0.22f);
        Color latch = new Color(0.78f, 0.72f, 0.32f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (open)
                {
                    bool posts = x < 3 || x >= 13 || y >= 13;
                    tex.SetPixel(x, y, posts ? frame : clear);
                }
                else
                {
                    bool edge = x <= 1 || x >= 14 || y <= 1 || y >= 14;
                    bool handle = x == 11 && (y == 7 || y == 8);
                    tex.SetPixel(x, y, handle ? latch : (edge ? frame : panel));
                }
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }

    static Sprite MakeBedSprite()
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color frame = new Color(0.42f, 0.26f, 0.14f);
        Color straw = new Color(0.78f, 0.68f, 0.32f);
        Color blanket = new Color(0.56f, 0.24f, 0.20f);
        Color pillow = new Color(0.92f, 0.90f, 0.84f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (x < 2 || x > 13 || y < 1 || y > 14) { tex.SetPixel(x, y, clear); continue; }
                bool edge = x == 2 || x == 13 || y == 1 || y == 14;
                Color c = edge ? frame : (y >= 11 ? pillow : (y >= 5 ? blanket : straw));
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }

    static Sprite MakeRoofSprite()
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color thatchA = new Color(0.68f, 0.56f, 0.24f, 0.92f);
        Color thatchB = new Color(0.58f, 0.46f, 0.18f, 0.92f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, ((x + y * 2) % 4 == 0) ? thatchB : thatchA);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }
}
