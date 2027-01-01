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
        Workbench = 4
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
            if (kind == PieceKind.Wall || kind == PieceKind.Chest || kind == PieceKind.Workbench) return true;
            if (kind == PieceKind.Door) return !isOpen;
            return false;
        }
    }

    public static bool IsBuildItem(string itemId)
    {
        return itemId == "campWall" || itemId == "campDoor" || itemId == "campBed"
            || itemId == "campChest" || itemId == "campBench";
    }

    public static string KindToItemId(PieceKind k)
    {
        switch (k)
        {
            case PieceKind.Wall: return "campWall";
            case PieceKind.Door: return "campDoor";
            case PieceKind.Bed: return "campBed";
            case PieceKind.Chest: return "campChest";
            case PieceKind.Workbench: return "campBench";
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
        else
        {
            body = gameObject.AddComponent<SpriteRenderer>();
            transform.localScale = new Vector3(tile, tile, 1f);
            Paint();
        }

        if (kind == PieceKind.Door || kind == PieceKind.Bed)
        {
            var pGo = new GameObject("Prompt");
            pGo.transform.SetParent(transform, false);
            pGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            pGo.transform.localScale = Vector3.one * 0.055f;
            prompt = pGo.AddComponent<TextMesh>();
            prompt.alignment = TextAlignment.Center;
            prompt.anchor = TextAnchor.LowerCenter;
            prompt.fontSize = 36;
            prompt.color = new Color(0.98f, 0.96f, 0.88f, 1f);
            promptRend = pGo.GetComponent<MeshRenderer>();
            if (promptRend != null) promptRend.sortingOrder = 5500;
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
        bool near = Vector2.Distance(walker.Feet(), transform.position) <= range;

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

        if (near && Input.GetKeyDown(KeyCode.E) && !YardSkills.BlocksInput && !YardCamp.ClaimedE)
        {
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
        if (kind != PieceKind.Door) return;
        isOpen = !isOpen;
        Paint();
    }

    public void TrySleepInBed()
    {
        if (kind != PieceKind.Bed) return;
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

    public void TryRemove()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (kind == PieceKind.Chest && placedChest != null && !placedChest.IsEmpty())
        {
            YardHud.ShowMessage("Empty the chest before removing it.");
            return;
        }
        string itemId = KindToItemId(kind);
        if (pack != null && !pack.Give(itemId, 1))
        {
            YardHud.ShowMessage("Your pack is full — make room to pick this up.");
            return;
        }
        Destroy(gameObject);
        sheltersDirty = true;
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
        return data;
    }

    public static YardBuild Restore(YardSave.BuildPieceData data, Transform parent = null)
    {
        PieceKind k = (PieceKind)Mathf.Clamp(data.kind, 0, 4);
        var go = new GameObject("Build_" + k);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(data.x, data.y, 0f);
        YardBuild piece = go.AddComponent<YardBuild>();
        piece.Init(k, data.isOpen, data.chestItems);
        return piece;
    }

    public static bool CanPlaceAt(TopDownWalker walker, Vector2 at)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (walker != null)
        {
            float dist = Vector2.Distance(walker.Feet(), at);
            if (dist > tile * BuildTuning().placementRangeTiles) return false;
            if (dist < tile * 0.55f) return false; // Refuse placing on the player.
        }
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return false;

        float minDist = tile * 0.72f;
        for (int i = 0; i < ActivePieces.Count; i++)
            if (ActivePieces[i] != null && Vector2.Distance(ActivePieces[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            if (YardCamp.ActiveCamps[i] != null && Vector2.Distance(YardCamp.ActiveCamps[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Trees.Count; i++)
            if (YardSolids.Trees[i] != null && Vector2.Distance(YardSolids.Trees[i].transform.position, at) < minDist) return false;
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
        var choices = new List<YardAct.Choice>();
        if (kind == PieceKind.Door)
            choices.Add(new YardAct.Choice { label = isOpen ? "Close door" : "Open door", act = ToggleDoor });
        else if (kind == PieceKind.Bed)
            choices.Add(new YardAct.Choice { label = IsBedSheltered(this) ? "Sleep in bed" : "Sleep (needs enclosed shelter)", act = TrySleepInBed });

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

    public static void RefreshShelters()
    {
        sheltersDirty = false;
        ClearShelters();
        if (ActivePieces.Count == 0) return;

        var wallOrDoor = new Dictionary<TileCoord, PieceKind>();
        var beds = new List<YardBuild>();
        for (int i = 0; i < ActivePieces.Count; i++)
        {
            YardBuild p = ActivePieces[i];
            if (p == null) continue;
            TileCoord t = WorldToTile(p.transform.position);
            if (p.kind == PieceKind.Wall || p.kind == PieceKind.Door)
                wallOrDoor[t] = p.kind;
            else if (p.kind == PieceKind.Bed)
                beds.Add(p);
        }
        if (beds.Count == 0 || wallOrDoor.Count < 8) return;

        var campTiles = new HashSet<TileCoord>();
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            if (YardCamp.ActiveCamps[i] != null)
                campTiles.Add(WorldToTile(YardCamp.ActiveCamps[i].transform.position));
        if (campTiles.Count == 0) return;

        int maxTiles = Mathf.Clamp(BuildTuning().maxShelterTiles, 4, 256);
        var checkedInterior = new HashSet<TileCoord>();
        TileCoord[] dirs = { new TileCoord(1, 0), new TileCoord(-1, 0), new TileCoord(0, 1), new TileCoord(0, -1) };

        EnsureSprites();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        for (int b = 0; b < beds.Count; b++)
        {
            TileCoord start = WorldToTile(beds[b].transform.position);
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
                region.roofRenderers.Add(sr);
            }
            foreach (TileCoord bt in boundary)
            {
                region.allTiles.Add(bt);
                shelteredTiles.Add(bt);
            }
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
