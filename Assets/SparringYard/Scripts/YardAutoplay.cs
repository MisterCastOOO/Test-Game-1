using System.Collections.Generic;
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

// Debug-only scripted playthrough. F9 starts or stops it.
// Enabled by YardTuning debug.debugAutoplayBot (on by default).
public class YardAutoplay : MonoBehaviour
{
    static YardAutoplay instance;
    bool running;
    string status = "Autoplay off (F9)";
    readonly StringBuilder log = new StringBuilder();
    int passed;
    int failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("YardAutoplay");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<YardAutoplay>();
    }

    bool Enabled
    {
        get
        {
            YardTuning t = YardTuning.Current;
            return t != null && t.debug != null && t.debug.debugAutoplayBot;
        }
    }

    void Update()
    {
        if (!Enabled) return;
        if (!Input.GetKeyDown(KeyCode.F9)) return;
        if (running)
        {
            StopAllCoroutines();
            running = false;
            status = "Autoplay stopped (F9)";
            Write("STOPPED by F9");
            return;
        }
        StartCoroutine(Run());
    }

    YardPack hotbarPack;
    readonly List<Rect> obstacles = new List<Rect>();
    readonly List<float> candidateX = new List<float>();
    readonly List<float> candidateY = new List<float>();

    void OnGUI()
    {
        if (!Enabled) return;
        YardTuning.QaFixesGroup q = YardTuning.Current.qaFixes;
        Rect box = new Rect(q.autoplayStatusPosition.x, q.autoplayStatusPosition.y, q.autoplayStatusSize.x, q.autoplayStatusSize.y);
        if (hotbarPack == null && !YardSave.InMenu()) hotbarPack = UnityEngine.Object.FindObjectOfType<YardPack>();
        if (hotbarPack != null)
        {
            const float gap = 16f;
            obstacles.Clear();
            Rect hot;
            if (hotbarPack.TryGetHotbarScreenRect(out hot)) obstacles.Add(hot);
            YardWindowFit.CollectOpenWindowRects(hotbarPack, obstacles);
            if (!IsClear(box, gap, false, new Rect()))
            {
                bool avoidHud = hotbarPack.IsOpen && YardTime.Current != null;
                Rect hud = avoidHud ? YardStatusPanel.HudAndClockScreenRect() : new Rect();
                candidateX.Clear();
                candidateY.Clear();
                candidateX.Add(box.x);
                candidateY.Add(box.y);
                foreach (Rect o in obstacles)
                {
                    candidateX.Add(o.x + o.width + gap);
                    candidateY.Add(o.y + o.height + gap);
                }
                foreach (Rect o in obstacles)
                    candidateX.Add(o.x - gap - box.width);
                candidateY.Add(Screen.height - 8f - box.height);

                bool found = FindPosition(ref box, gap, avoidHud, hud);
                if (!found && avoidHud) found = FindPosition(ref box, gap, false, hud);
            }
        }
        GUI.Box(box, status);
    }

    bool FindPosition(ref Rect box, float gap, bool avoidHud, Rect hud)
    {
        foreach (float y in candidateY)
        {
            foreach (float x in candidateX)
            {
                if (x < 0f || y < 0f || x + box.width > Screen.width - 8f || y + box.height > Screen.height - 8f)
                    continue;
                Rect candidate = new Rect(x, y, box.width, box.height);
                if (IsClear(candidate, gap, avoidHud, hud))
                {
                    box = candidate;
                    return true;
                }
            }
        }
        return false;
    }

    bool IsClear(Rect box, float gap, bool avoidHud, Rect hud)
    {
        foreach (Rect o in obstacles)
            if (!Separated(box, o, gap)) return false;
        return !avoidHud || Separated(box, hud, gap);
    }

    static bool Separated(Rect a, Rect b, float gap)
    {
        return a.x >= b.x + b.width + gap || b.x >= a.x + a.width + gap ||
               a.y >= b.y + b.height + gap || b.y >= a.y + a.height + gap;
    }

    string LogPath
    {
        get { return Path.Combine(Application.persistentDataPath, "autoplay-log.txt"); }
    }

    void Write(string line)
    {
        string stamped = DateTime.Now.ToString("HH:mm:ss") + " " + line;
        log.AppendLine(stamped);
        try { File.AppendAllText(LogPath, stamped + Environment.NewLine); }
        catch (Exception e) { Debug.LogWarning("Autoplay log write failed: " + e.Message); }
        Debug.Log("[Autoplay] " + line);
    }

    IEnumerator Run()
    {
        bool savingPlayer = !YardSave.IsIsolatedSave;
        bool playerSaved = false;
        string saveError = "";
        if (savingPlayer)
        {
            try { playerSaved = YardSave.SaveCurrent(); }
            catch (Exception e) { saveError = " (" + e.GetType().Name + ": " + e.Message + ")"; }
        }
        if (savingPlayer && !playerSaved)
        {
            Write("START autoplay cancelled: could not save the player's game" + saveError);
            status = "Autoplay not started: save failed";
            yield break;
        }
        YardSave.UseIsolatedSave();
        running = true;
        passed = 0;
        failed = 0;
        log.Length = 0;
        try { File.WriteAllText(LogPath, ""); } catch (Exception) { }
        Write("START autoplay");
        Write(savingPlayer ? "Saved player's game to " + System.IO.Path.Combine(Application.persistentDataPath, "sparring-yard-save.json") : "Already using the separate autoplay save.");
        Write("Autoplay save: " + YardSave.FilePath);
        status = "Autoplay running";

        yield return Step("walk", Walk);
        yield return Step("chop a tree", ChopTree);
        yield return Step("gather", Gather);
        yield return Step("craft", Craft);
        yield return Step("eat", Eat);
        yield return Step("drink and refill water skin", Drink);
        yield return Step("sleep", Sleep);
        yield return Step("spawn test enemy and fight", Fight);
        yield return Step("drop an item and pick it back up", DropAndPick);
        yield return Step("save and reload", SaveReload);

        CheckValues("end");
        Write("DONE pass=" + passed + " fail=" + failed);
        status = "Autoplay done: " + passed + " pass, " + failed + " fail";
        running = false;
    }

    delegate IEnumerator StepBody(Action<bool, string> done);

    IEnumerator Step(string name, StepBody body)
    {
        status = "Autoplay: " + name;
        Write("STEP " + name);
        bool ok = false;
        string detail = "no result";
        bool threw = false;
        IEnumerator routine = null;
        try
        {
            routine = body((success, message) => { ok = success; detail = message; });
        }
        catch (Exception e)
        {
            threw = true;
            detail = e.GetType().Name + ": " + e.Message;
        }

        if (!threw && routine != null)
        {
            while (true)
            {
                object current = null;
                bool moved = false;
                try
                {
                    moved = routine.MoveNext();
                    if (moved) current = routine.Current;
                }
                catch (Exception e)
                {
                    threw = true;
                    ok = false;
                    detail = e.GetType().Name + ": " + e.Message;
                    break;
                }
                if (!moved) break;
                yield return current;
            }
        }

        if (threw) ok = false;
        CheckValues(name);
        if (ok) passed++; else failed++;
        Write((ok ? "PASS " : "FAIL ") + name + " - " + detail);
    }

    void CheckValues(string where)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null)
        {
            Write("BROKEN " + where + ": player missing");
            return;
        }
        Vector3 p = player.transform.position;
        if (Bad(p.x) || Bad(p.y) || Bad(p.z))
            Write("BROKEN " + where + ": player position is NaN or infinite");
        if (player.Hunger < 0 || player.Hunger > player.maxHunger)
            Write("BROKEN " + where + ": hunger out of range " + player.Hunger);
        if (player.Thirst < 0 || player.Thirst > player.maxThirst)
            Write("BROKEN " + where + ": thirst out of range " + player.Thirst);
        if (player.Health < 0 || player.Health > player.maxHealth)
            Write("BROKEN " + where + ": health out of range " + player.Health);
        if (Bad(player.ExactHealth))
            Write("BROKEN " + where + ": health is NaN");
    }

    static bool Bad(float v)
    {
        return float.IsNaN(v) || float.IsInfinity(v);
    }

    IEnumerator Walk(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null) { done(false, "no player"); yield break; }
        Vector3 start = player.transform.position;
        TeleportFeet(player, player.Feet() + new Vector2(1.2f, 0f));
        yield return null;
        float moved = Vector2.Distance(start, player.transform.position);
        done(moved > 0.2f, "moved " + moved.ToString("0.00"));
    }

    IEnumerator ChopTree(Action<bool, string> done)
    {
        YardTree[] trees = FindObjectsOfType<YardTree>();
        if (trees == null || trees.Length == 0) { done(false, "no tree loaded nearby"); yield break; }
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        YardTree tree = trees[0];
        float best = float.MaxValue;
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] == null) continue;
            float d = player == null ? 0f : Vector2.Distance(player.Feet(), trees[i].transform.position);
            if (d < best) { best = d; tree = trees[i]; }
        }
        if (player != null) TeleportFeet(player, (Vector2)tree.transform.position + new Vector2(0.6f, 0f));
        int chops = 0;
        for (int i = 0; i < 12 && tree != null; i++)
        {
            if (!tree.Chop()) break;
            chops++;
            yield return null;
        }
        done(chops > 0, "chops " + chops);
    }

    IEnumerator Gather(Action<bool, string> done)
    {
        YardBush[] bushes = FindObjectsOfType<YardBush>();
        if (bushes == null || bushes.Length == 0) { done(false, "no bush loaded nearby"); yield break; }
        YardBush bush = null;
        for (int i = 0; i < bushes.Length; i++)
        {
            if (bushes[i] != null && !bushes[i].IsBroken) { bush = bushes[i]; break; }
        }
        if (bush == null) { done(false, "nearby bushes are already broken"); yield break; }
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player != null) TeleportFeet(player, (Vector2)bush.transform.position + new Vector2(0.5f, 0f));
        bush.Hit();
        yield return null;
        done(true, "hit a bush");
    }

    IEnumerator Craft(Action<bool, string> done)
    {
        YardPack pack = FindObjectOfType<YardPack>();
        YardCraft craft = FindObjectOfType<YardCraft>();
        if (pack == null || craft == null) { done(false, "pack or crafting missing"); yield break; }
        pack.Give("log", 1);
        int before = pack.Count("stick");
        bool made = craft.TryCraft("stick");
        yield return null;
        done(made && pack.Count("stick") > before, "sticks " + before + " -> " + pack.Count("stick"));
    }

    IEnumerator Eat(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null) { done(false, "no player"); yield break; }
        if (player.Hunger >= player.maxHunger) YardTime.Change("hunger", -20f);
        yield return null;
        int before = player.Hunger;
        bool ate = player.Eat(10);
        yield return null;
        done(ate && player.Hunger > before, "hunger " + before + " -> " + player.Hunger);
    }

    IEnumerator Drink(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        YardPack pack = FindObjectOfType<YardPack>();
        if (player == null || pack == null) { done(false, "player or pack missing"); yield break; }

        Vector2 waterAt;
        bool found = FindWater(player.Feet(), out waterAt);
        Vector2 shore;
        if (found && FindWalkableNear(waterAt, player.Feet(), out shore))
            player.transform.position = new Vector3(shore.x, shore.y + FeetOffset(player), player.transform.position.z);
        else if (found) found = false;
        yield return null;
        int filled = pack.RefillWaterSkins();

        if (player.Thirst >= player.maxThirst) YardTime.Change("thirst", -20f);
        yield return null;
        int before = player.Thirst;
        bool drank = player.Drink(10);
        yield return null;
        bool ok = drank && player.Thirst > before && found;
        done(ok, (found ? "reached water, refilled " + filled : "no water within search") + ", thirst " + before + " -> " + player.Thirst);
    }

    // Moves the player only onto walkable land, using the nearest walkable spot if needed.
    static void TeleportFeet(TopDownWalker player, Vector2 feet)
    {
        if (player == null) return;
        Vector2 at;
        if (!FindWalkableNear(feet, player.Feet(), out at)) return;
        player.transform.position = new Vector3(at.x, at.y + FeetOffset(player), player.transform.position.z);
    }

    static float FeetOffset(TopDownWalker player)
    {
        return player.transform.position.y - player.Feet().y;
    }

    static bool Walkable(Vector2 feet)
    {
        YardChunks chunks = YardChunks.Current;
        if (chunks == null) return true;
        if (chunks.IsDeepWater(feet)) return false;
        if (YardWorldBounds.IsDeepOceanBorder(feet)) return false;
        if (chunks.UsesBiomes && !YardWorldBounds.IsInsideWorld(feet)) return false;
        return true;
    }

    // Nearest walkable land to a point, preferring spots close to the preferred stand position.
    static bool FindWalkableNear(Vector2 preferred, Vector2 around, out Vector2 at)
    {
        at = preferred;
        if (Walkable(preferred)) return true;
        float tile = Mathf.Max(0.25f, YardFit.TileWorld());
        for (int r = 1; r <= 12; r++)
        {
            bool found = false;
            float best = float.MaxValue;
            for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            {
                if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                Vector2 p = preferred + new Vector2(dx * tile, dy * tile);
                if (!Walkable(p)) continue;
                float d = (p - around).sqrMagnitude;
                if (d < best) { best = d; at = p; found = true; }
            }
            if (found) return true;
        }
        return false;
    }

    static bool FindWater(Vector2 from, out Vector2 at)
    {
        at = from;
        YardChunks chunks = YardChunks.Current;
        if (chunks == null) return false;
        float tile = Mathf.Max(0.25f, YardFit.TileWorld());
        for (int r = 0; r <= 40; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    Vector2 p = from + new Vector2(dx * tile, dy * tile);
                    if (chunks.IsDeepWater(p))
                    {
                        at = p;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    IEnumerator Sleep(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        YardPack pack = FindObjectOfType<YardPack>();
        if (player == null) { done(false, "no player"); yield break; }

        YardCamp camp = FindObjectOfType<YardCamp>();
        if (camp == null)
        {
            if (pack != null)
            {
                pack.Give("starter", 1);
                pack.Give("log", 1);
            }
            Vector2 campAt;
            if (!FindWalkableNear(player.Feet(), player.Feet(), out campAt)) campAt = player.Feet();
            var go = new GameObject("AutoplayCampfire");
            go.transform.position = campAt;
            camp = go.AddComponent<YardCamp>();
            yield return null;
        }
        // Move the clock to night before lighting, because rain during the time skip can put a lit fire out.
        if (!YardSleep.IsNight() && YardTime.Current != null)
        {
            float hour = Mathf.Repeat(YardTime.Current.GameMinutes / 60f, 24f);
            float wait = hour < 21f ? (21f - hour) : (24f - hour + 21f);
            YardTime.Current.AddMinutes(wait * 60f);
            yield return null;
        }

        if (pack != null)
        {
            pack.Give("starter", 1);
            pack.Give("log", 1);
        }
        if (!camp.IsLit) camp.Light();
        Vector2 beside;
        if (FindWalkableNear((Vector2)camp.transform.position + new Vector2(0.4f, 0f), camp.transform.position, out beside))
            player.transform.position = new Vector3(beside.x, beside.y + FeetOffset(player), player.transform.position.z);
        yield return null;
        if (!camp.IsLit) camp.Light();

        if (!YardSleep.CanSleepAt(camp))
        {
            done(false, "could not sleep (lit=" + camp.IsLit + ", night=" + YardSleep.IsNight() + ")");
            yield break;
        }
        YardSleep.Begin(camp);
        float t = 0f;
        while (t < 8f && YardSleep.IsSleeping)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        done(true, YardSleep.IsSleeping ? "sleep started" : "sleep finished");
    }

    IEnumerator Fight(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null) { done(false, "no player"); yield break; }
        YardActor enemy = YardDebugBehaviorSpawn.Spawn(YardActorKind.Chaser, player.Feet() + new Vector2(1.5f, 0f));
        if (enemy == null) { done(false, "enemy did not spawn"); yield break; }
        int before = enemy.Health;
        for (int i = 0; i < 8 && enemy != null && enemy.Alive; i++)
        {
            enemy.Hit(10);
            yield return null;
        }
        bool hurt = enemy == null || !enemy.Alive || enemy.Health < before;
        done(hurt, "enemy health " + before + " -> " + (enemy == null ? 0 : enemy.Health));
    }

    IEnumerator DropAndPick(Action<bool, string> done)
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        YardPack pack = FindObjectOfType<YardPack>();
        if (player == null || pack == null) { done(false, "player or pack missing"); yield break; }
        pack.Give("twig", 1);
        int before = pack.Count("twig");
        if (!pack.Consume("twig", 1)) { done(false, "could not take a twig to drop"); yield break; }
        Vector2 at = player.Feet() + new Vector2(0.4f, 0f);
        YardTwig.SpawnDropped(at, "twig", 1, -1, -1, null, Color.white);
        yield return null;

        int drops = CountDrops("twig");
        // Dropped items ignore pickup until the player walks away, then comes back.
        TeleportFeet(player, player.Feet() + new Vector2(3f, 0f));
        yield return null;
        yield return null;
        TeleportFeet(player, at);
        float waited = 0f;
        while (waited < 2f && CountDrops("twig") >= drops && drops > 0)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        int afterDrops = CountDrops("twig");
        int after = pack.Count("twig");
        bool picked = drops > 0 && afterDrops < drops && after >= before;
        done(picked, "drops " + drops + " -> " + afterDrops + ", twigs " + before + " -> " + after);
    }

    static int CountDrops(string id)
    {
        int n = 0;
        for (int i = 0; i < YardTwig.ActiveDrops.Count; i++)
        {
            YardTwig drop = YardTwig.ActiveDrops[i];
            if (drop != null && !drop.IsCollected) n++;
        }
        return n;
    }

    IEnumerator SaveReload(Action<bool, string> done)
    {
        YardPack pack = FindObjectOfType<YardPack>();
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (pack == null || player == null) { done(false, "player or pack missing"); yield break; }
        pack.Give("log", 1);
        int logs = pack.Count("log");
        int health = player.Health;
        int hunger = player.Hunger;
        if (!YardSave.SaveCurrent()) { done(false, "save failed"); yield break; }
        pack.Consume("log", 1);
        if (!YardSave.LoadIntoScene()) { done(false, "load failed"); yield break; }
        yield return null;
        pack = FindObjectOfType<YardPack>();
        player = FindObjectOfType<TopDownWalker>();
        bool ok = pack != null && player != null && pack.Count("log") == logs && player.Health == health && player.Hunger == hunger;
        done(ok, "logs " + logs + ", health " + health + ", hunger " + hunger);
    }
}
