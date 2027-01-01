using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Notice board contracts at each generated town's notice board.
// Each board offers fetch, gather and kill contracts chosen from what is near the town.
// Rewards are items, not coins. Stand by a board and press E to open it.
// In the board window: 1-3 select a contract, Enter accepts or turns in, T tracks, Esc or E closes.
public class YardContracts : MonoBehaviour
{
    public const int Offered = 0;
    public const int Accepted = 1;
    public const int Ready = 2;
    public const int TurnedIn = 3;

    public static YardContracts Current { get; private set; }

    [System.Serializable]
    public class ContractData
    {
        public string id;
        public string townId;
        public string townLabel;
        public string kind;      // fetch, gather, kill
        public string target;    // item id, or rabbit / deer / enemy
        public string targetName;
        public int needed;
        public int progress;
        public string rewardId;
        public string rewardName;
        public int rewardCount;
        public int state;
        public bool tracked;
        public string reason;
    }

    readonly List<ContractData> contracts = new List<ContractData>();
    readonly HashSet<string> generatedTowns = new HashSet<string>();
    readonly List<YardGeneratedTowns.Town> towns = new List<YardGeneratedTowns.Town>();

    TopDownWalker player;
    YardGeneratedTowns.Town openTown;
    int selected;
    GameObject canvasGo;
    Text boardText;
    Text promptText;
    Text trackerText;
    float refreshTimer;

    public static YardTuning.ContractsGroup T
    {
        get
        {
            if (YardTuning.Current.contracts == null) YardTuning.Current.contracts = new YardTuning.ContractsGroup();
            return YardTuning.Current.contracts;
        }
    }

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
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.contracts) return;
        if (FindObjectOfType<YardContracts>() != null) return;
        new GameObject("YardContracts").AddComponent<YardContracts>();
    }

    void Awake() { Current = this; }
    void OnDestroy() { if (Current == this) Current = null; }

    static float Tile { get { return Mathf.Max(0.0001f, YardFit.TileWorld()); } }

    static int StableHash(string s)
    {
        unchecked
        {
            uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++) h = (h ^ s[i]) * 16777619u;
            return (int)(h & 0x7fffffff);
        }
    }

    // ------------------------------------------------------------ nearby check

    // Looks at the placed regions and terrain around a town and builds its three offers.
    void GenerateForTown(YardGeneratedTowns.Town town)
    {
        YardChunks chunks = YardChunks.Current;
        if (chunks == null || !chunks.UsesBiomes) return;
        generatedTowns.Add(town.id);
        int seed = chunks.WorldSeed;
        var rng = new System.Random(unchecked(seed * 486187739 + StableHash(town.id)));
        float radius = Mathf.Max(1f, T.nearbyRadiusChunks) * YardWorldBounds.ChunkSizeTiles;
        List<YardSave.LocationData> near = YardWorldGen.FindLocationsWithin(seed, null, town.centerTiles, radius);

        bool bandits = false, wild = false, castle = false;
        string banditLabel = "", wildLabel = "";
        foreach (YardSave.LocationData loc in near)
        {
            if (loc.type == YardWorldGen.LocBanditGround) { bandits = true; banditLabel = loc.label; }
            else if (loc.type == YardWorldGen.LocWildArea) { wild = true; wildLabel = loc.label; }
            else if (loc.type == YardWorldGen.LocCastle) castle = true;
        }

        var votes = new int[4];
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            float d = radius * 0.35f;
            YardWorldGen.Sample s = YardWorldGen.At(seed, town.centerTiles.x + Mathf.Cos(a) * d, town.centerTiles.y + Mathf.Sin(a) * d);
            if (s.Dominant != YardWorldGen.Biome.Water) votes[(int)s.Dominant]++;
        }
        int biome = 0;
        for (int i = 1; i < 4; i++) if (votes[i] > votes[biome]) biome = i;

        // Gather: resources that grow in the nearby terrain.
        string gatherId, gatherName;
        if (biome == (int)YardWorldGen.Biome.Hills) { gatherId = "stone"; gatherName = "stone"; }
        else if (biome == (int)YardWorldGen.Biome.Plains) { gatherId = "twig"; gatherName = "twigs"; }
        else { gatherId = "stick"; gatherName = "sticks"; }
        int gatherN = Mathf.Max(1, T.gatherCount) + rng.Next(0, 3);
        Add(town, "gather", gatherId, gatherName, gatherN, "log", "logs", Mathf.Max(1, T.gatherRewardLogs),
            "Gathered from the nearby " + BiomeName(biome) + ".");

        // Fetch: bring goods that come from hunting or the nearby castle.
        string fetchId, fetchName, fetchReason;
        if (castle) { fetchId = "stone"; fetchName = "stone"; fetchReason = "Stone for repairs at the nearby castle."; }
        else if (biome == (int)YardWorldGen.Biome.DeepWoods || biome == (int)YardWorldGen.Biome.Forest) { fetchId = "hide"; fetchName = "hides"; fetchReason = "Hides from animals in the nearby woods."; }
        else { fetchId = "log"; fetchName = "logs"; fetchReason = "Logs for the town's buildings."; }
        int fetchN = Mathf.Max(1, T.fetchCount) + rng.Next(0, 2);
        Add(town, "fetch", fetchId, fetchName, fetchN, "rawmeat", "raw meat", Mathf.Max(1, T.fetchRewardMeat), fetchReason);

        // Kill: threats near the town, otherwise animals.
        string killId, killName, killReason;
        int killN;
        if (bandits) { killId = "enemy"; killName = "test enemies"; killN = Mathf.Max(1, T.killEnemyCount); killReason = "Threats from the nearby " + banditLabel + "."; }
        else if (wild) { killId = "deer"; killName = "deer"; killN = Mathf.Max(1, T.killAnimalCount); killReason = "Deer in the nearby " + wildLabel + "."; }
        else if (biome == (int)YardWorldGen.Biome.Plains) { killId = "rabbit"; killName = "rabbits"; killN = Mathf.Max(1, T.killAnimalCount) + 1; killReason = "Rabbits in the nearby plains."; }
        else { killId = "deer"; killName = "deer"; killN = Mathf.Max(1, T.killAnimalCount); killReason = "Deer in the nearby woods."; }
        Add(town, "kill", killId, killName, killN, "hide", "hides", Mathf.Max(1, T.killRewardHides), killReason);
    }

    static string BiomeName(int biome)
    {
        if (biome == (int)YardWorldGen.Biome.DeepWoods) return "deep woods";
        if (biome == (int)YardWorldGen.Biome.Plains) return "plains";
        if (biome == (int)YardWorldGen.Biome.Hills) return "hills";
        return "forest";
    }

    void Add(YardGeneratedTowns.Town town, string kind, string target, string targetName, int needed,
        string rewardId, string rewardName, int rewardCount, string reason)
    {
        contracts.Add(new ContractData
        {
            id = town.id + "_" + kind,
            townId = town.id,
            townLabel = town.label,
            kind = kind,
            target = target,
            targetName = targetName,
            needed = needed,
            rewardId = rewardId,
            rewardName = rewardName,
            rewardCount = rewardCount,
            state = Offered,
            reason = reason
        });
    }

    List<ContractData> ForTown(string townId)
    {
        var list = new List<ContractData>();
        foreach (ContractData c in contracts) if (c.townId == townId) list.Add(c);
        return list;
    }

    // ------------------------------------------------------------ progress

    static bool IsItemContract(ContractData c) { return c.kind == "fetch" || c.kind == "gather"; }

    void RefreshProgress()
    {
        YardPack pack = FindObjectOfType<YardPack>();
        foreach (ContractData c in contracts)
        {
            if (c.state != Accepted && c.state != Ready) continue;
            if (IsItemContract(c) && pack != null) c.progress = Mathf.Min(c.needed, pack.Count(c.target));
            c.state = c.progress >= c.needed ? Ready : Accepted;
        }
    }

    public static void NotifyKill(string target)
    {
        if (Current == null) return;
        foreach (ContractData c in Current.contracts)
        {
            if (c.kind != "kill" || c.state != Accepted || c.target != target) continue;
            c.progress++;
            if (c.progress >= c.needed)
            {
                c.state = Ready;
                YardHud.ShowMessage("Contract ready to turn in: " + Describe(c));
            }
        }
    }

    public static void NotifyEnemyKill() { NotifyKill("enemy"); }

    static string Describe(ContractData c)
    {
        string verb = c.kind == "kill" ? "Kill" : c.kind == "gather" ? "Gather" : "Fetch";
        return verb + " " + c.needed + " " + c.targetName;
    }

    // ------------------------------------------------------------ input

    public static bool TryNearestBoardDistance(Vector2 playerPos, out float distance)
    {
        distance = 0f;
        YardContracts self = Current;
        if (self == null || self.openTown != null || YardGeneratedTowns.Current == null) return false;
        self.towns.Clear();
        YardGeneratedTowns.Current.CopyActiveTowns(self.towns);
        float best = Mathf.Max(0.5f, T.interactRangeTiles) * Tile;
        bool found = false;
        foreach (YardGeneratedTowns.Town town in self.towns)
        {
            float d = Vector2.Distance(playerPos, self.BoardPos(town));
            if (d <= best) { best = d; found = true; }
        }
        distance = best;
        return found;
    }

    YardGeneratedTowns.Town NearestBoard()
    {
        if (player == null || YardGeneratedTowns.Current == null) return null;
        YardGeneratedTowns.Current.CopyActiveTowns(towns);
        YardGeneratedTowns.Town best = null;
        float bestD = Mathf.Max(0.5f, T.interactRangeTiles) * Tile;
        foreach (YardGeneratedTowns.Town town in towns)
        {
            Vector2 board;
            if (!YardGeneratedTowns.Current.TryGetNoticeBoard(town, out board)) continue;
            float d = Vector2.Distance(player.Feet(), board);
            if (d <= bestD) { bestD = d; best = town; }
        }
        return best;
    }

    void Update()
    {
        if (!YardTuning.ForestOnly.contracts) return;
        if (player == null) player = FindObjectOfType<TopDownWalker>();
        if (YardGeneratedTowns.Current != null)
        {
            YardGeneratedTowns.Current.CopyActiveTowns(towns);
            foreach (YardGeneratedTowns.Town town in towns)
                if (!generatedTowns.Contains(town.id)) GenerateForTown(town);
        }

        refreshTimer -= Time.deltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 0.5f;
            RefreshProgress();
        }

        if (openTown != null)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                YardInteract.ConsumeEsc();
                Close();
            }
            else if (Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.ClosedWindow)) { YardInteract.ConsumeE(); Close(); }
            else if (Input.GetKeyDown(KeyCode.Alpha1)) selected = 0;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) selected = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) selected = 2;
            else if (Input.GetKeyDown(KeyCode.T)) ToggleTrack();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) AcceptOrTurnIn();
            if (player != null && NearestBoard() != openTown && openTown != null) Close();
            DrawBoard();
        }
        else
        {
            YardGeneratedTowns.Town board = NearestBoard();
            if (board != null && Input.GetKeyDown(KeyCode.E) && !YardInteract.EConsumedFor(YardInteract.EKind.Board) && !YardInteract.BlocksWorldE
                && !YardTownServices.AnyWindowOpen)
            {
                YardInteract.ConsumeE();
                if (YardNotoriety.RefusesService)
                {
                    YardHud.ShowMessage("The town will not offer contracts to a known criminal.");
                    return;
                }
                openTown = board;
                selected = 0;
            }
            SetPrompt(board != null && openTown == null);
        }
        DrawTracker();
    }

    Vector2 BoardPos(YardGeneratedTowns.Town town)
    {
        Vector2 p;
        if (YardGeneratedTowns.Current != null && YardGeneratedTowns.Current.TryGetNoticeBoard(town, out p)) return p;
        return town.centerTiles * Tile;
    }

    ContractData Selected()
    {
        if (openTown == null) return null;
        List<ContractData> list = ForTown(openTown.id);
        if (list.Count == 0) return null;
        selected = Mathf.Clamp(selected, 0, list.Count - 1);
        return list[selected];
    }

    void ToggleTrack()
    {
        ContractData c = Selected();
        if (c == null || c.state == Offered || c.state == TurnedIn) return;
        bool on = !c.tracked;
        foreach (ContractData o in contracts) o.tracked = false;
        c.tracked = on;
    }

    void AcceptOrTurnIn()
    {
        ContractData c = Selected();
        if (c == null) return;
        if (c.state == Offered)
        {
            int active = 0;
            foreach (ContractData o in contracts) if (o.state == Accepted || o.state == Ready) active++;
            if (active >= Mathf.Max(1, T.maxActiveContracts))
            {
                YardHud.ShowMessage("You already have " + active + " active contracts.");
                return;
            }
            c.state = Accepted;
            bool anyTracked = contracts.Exists(o => o.tracked);
            if (!anyTracked) c.tracked = true;
            RefreshProgress();
            YardHud.ShowMessage("Contract accepted: " + Describe(c));
            return;
        }
        if (c.state == Ready)
        {
            YardPack pack = FindObjectOfType<YardPack>();
            if (pack == null) return;
            if (IsItemContract(c))
            {
                if (pack.Count(c.target) < c.needed) { c.state = Accepted; return; }
                pack.Consume(c.target, c.needed);
            }
            pack.Give(c.rewardId, c.rewardCount);
            c.state = TurnedIn;
            c.tracked = false;
            YardHud.ShowMessage("Contract turned in. Reward: " + c.rewardCount + " " + c.rewardName + ".");
        }
    }

    public bool IsWindowOpen { get { return openTown != null; } }
    public static bool AnyWindowOpen { get { return Current != null && Current.IsWindowOpen; } }
    public void CloseWindow() { Close(); }

    void Close()
    {
        openTown = null;
        Show(boardText, false);
        if (canvasGo != null) canvasGo.SetActive(true);
        DrawTracker();
    }

    // ------------------------------------------------------------ display

    void EnsureUi()
    {
        if (canvasGo != null) return;
        canvasGo = new GameObject("NoticeBoardCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        boardText = MakeText("Board", new Vector2(0.5f, 0.5f), new Vector2(760f, 420f), Vector2.zero, 24, TextAnchor.UpperLeft, true);
        promptText = MakeText("Prompt", new Vector2(0.5f, 0f), new Vector2(700f, 40f), new Vector2(0f, 120f), 24, TextAnchor.MiddleCenter, false);
        trackerText = MakeText("Tracker", new Vector2(0f, 1f), new Vector2(520f, 70f), new Vector2(20f, -150f), 20, TextAnchor.UpperLeft, false);
    }

    Text MakeText(string name, Vector2 anchor, Vector2 size, Vector2 offset, int fontSize, TextAnchor align, bool panel)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        if (panel)
        {
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.11f, 0.07f, 0.94f);
            bg.raycastTarget = false;
        }
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = offset;

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var text = textGo.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.alignment = align;
        text.color = new Color(0.98f, 0.94f, 0.82f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(18f, 12f);
        trt.offsetMax = new Vector2(-18f, -12f);
        go.SetActive(false);
        return text;
    }

    static void Show(Text t, bool on)
    {
        if (t != null && t.transform.parent.gameObject.activeSelf != on) t.transform.parent.gameObject.SetActive(on);
    }

    void SetPrompt(bool on)
    {
        if (!on && canvasGo == null) return;
        EnsureUi();
        Show(promptText, on);
        if (on) promptText.text = "Press E to read the notice board";
    }

    static string StateText(ContractData c)
    {
        switch (c.state)
        {
            case Accepted: return "accepted " + Mathf.Min(c.progress, c.needed) + "/" + c.needed;
            case Ready: return "ready to turn in";
            case TurnedIn: return "turned in";
            default: return "available";
        }
    }

    void DrawBoard()
    {
        if (openTown == null) return;
        EnsureUi();
        canvasGo.SetActive(true);
        Show(boardText, true);
        Show(promptText, false);
        RefreshProgress();
        List<ContractData> list = ForTown(openTown.id);
        var sb = new System.Text.StringBuilder();
        sb.Append(openTown.label).Append(" Notice Board\n\n");
        for (int i = 0; i < list.Count; i++)
        {
            ContractData c = list[i];
            sb.Append(i == selected ? "> " : "   ").Append(i + 1).Append(". ");
            sb.Append(char.ToUpperInvariant(c.kind[0])).Append(c.kind.Substring(1)).Append(": ").Append(Describe(c));
            sb.Append("  [").Append(StateText(c)).Append(c.tracked ? ", tracked" : "").Append("]\n");
            sb.Append("      Reward: ").Append(c.rewardCount).Append(" ").Append(c.rewardName).Append(".  ").Append(c.reason).Append("\n");
        }
        sb.Append("\n1-3 select    Enter accept / turn in    T track    E or Esc close");
        boardText.text = sb.ToString();
    }

    void DrawTracker()
    {
        ContractData tracked = null;
        foreach (ContractData c in contracts)
            if (c.tracked && (c.state == Accepted || c.state == Ready)) { tracked = c; break; }
        if (tracked == null && canvasGo == null) return;
        EnsureUi();
        if (tracked != null) canvasGo.SetActive(true);
        Show(trackerText, tracked != null);
        if (tracked == null) return;
        RefreshProgress();
        trackerText.text = "Contract (" + tracked.townLabel + "): " + Describe(tracked) + "  "
            + Mathf.Min(tracked.progress, tracked.needed) + "/" + tracked.needed
            + (tracked.state == Ready ? "  - return to the notice board" : "");
    }

    // ------------------------------------------------------------ save

    public static void Capture(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.contracts = new List<ContractData>();
        slot.contractTowns = new List<string>();
        if (Current == null) return;
        foreach (ContractData c in Current.contracts) slot.contracts.Add(c);
        foreach (string id in Current.generatedTowns) slot.contractTowns.Add(id);
    }

    public static void Restore(YardSave.Slot slot)
    {
        if (Current == null || slot == null) return;
        Current.Close();
        Current.contracts.Clear();
        Current.generatedTowns.Clear();
        if (slot.contracts != null)
            foreach (ContractData c in slot.contracts)
                if (c != null && !string.IsNullOrEmpty(c.id)) Current.contracts.Add(c);
        if (slot.contractTowns != null)
            foreach (string id in slot.contractTowns)
                if (!string.IsNullOrEmpty(id)) Current.generatedTowns.Add(id);
    }
}
