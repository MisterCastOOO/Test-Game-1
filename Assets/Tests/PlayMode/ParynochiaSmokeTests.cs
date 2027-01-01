using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play-mode smoke tests. Run from Window > General > Test Runner > PlayMode.
public class ParynochiaSmokeTests
{
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        YardSave.UseIsolatedSave();
        if (File.Exists(YardSave.FilePath)) File.Delete(YardSave.FilePath);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        // Leave isolation on: quitting Play mode autosaves the test world.
        // The main menu restores the player's save file.
        if (File.Exists(YardSave.FilePath)) File.Delete(YardSave.FilePath);
        yield return null;
    }

    IEnumerator StartNewGame(string seed)
    {
        Assert.IsTrue(YardSave.CreateNew(seed), "CreateNew failed");
        yield return SceneManager.LoadSceneAsync(YardSave.YardScene);
        for (int i = 0; i < 8; i++) yield return null;
    }

    [UnityTest]
    public IEnumerator NewGameStartsWithSeedAndPlayer()
    {
        yield return StartNewGame("424242");
        int seed;
        Assert.IsTrue(YardSave.SavedWorldSeed(out seed), "No world seed was saved");
        Assert.AreEqual(424242, seed);
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsNotNull(player, "Player was not created");
        Assert.IsTrue(player.Alive, "Player is not alive");
    }

    [UnityTest]
    public IEnumerator SaveAndLoadKeepsInventoryAndStats()
    {
        yield return StartNewGame("424242");
        YardPack pack = Object.FindObjectOfType<YardPack>();
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsNotNull(pack);
        Assert.IsNotNull(player);

        pack.Give("log", 3);
        pack.Give("twig", 2);
        int logs = pack.Count("log");
        int twigs = pack.Count("twig");
        int health = player.Health;
        int hunger = player.Hunger;
        int thirst = player.Thirst;

        Assert.IsTrue(YardSave.SaveCurrent(), "Save failed");

        pack.Consume("log", logs);
        Assert.AreEqual(0, pack.Count("log"));

        Assert.IsTrue(YardSave.LoadIntoScene(), "Load failed");
        yield return null;

        pack = Object.FindObjectOfType<YardPack>();
        player = Object.FindObjectOfType<TopDownWalker>();
        Assert.AreEqual(logs, pack.Count("log"), "Logs were not restored");
        Assert.AreEqual(twigs, pack.Count("twig"), "Twigs were not restored");
        Assert.AreEqual(health, player.Health, "Health was not restored");
        Assert.AreEqual(hunger, player.Hunger, "Hunger was not restored");
        Assert.AreEqual(thirst, player.Thirst, "Thirst was not restored");
    }

    [UnityTest]
    public IEnumerator GridPlacementAndRotationWork()
    {
        var grid = new YardGrid(6, 6);
        var dagger = new YardGridItem { id = "dagger", count = 1, x = 0, y = 0 };
        Assert.IsTrue(YardItemShapes.CanRotate("dagger"), "Dagger should be rotatable");
        Assert.IsTrue(grid.Place(dagger), "Could not place dagger");

        int w, h;
        YardItemShapes.Size("dagger", false, out w, out h);
        int rw, rh;
        YardItemShapes.Size("dagger", true, out rw, out rh);
        Assert.AreEqual(h, rw);
        Assert.AreEqual(w, rh);
        Assert.AreNotEqual(w, h, "Dagger footprint should change when rotated");

        dagger.rotated = true;
        Assert.IsTrue(grid.CanPlace(dagger.x, dagger.y, rw, rh, dagger), "Rotated dagger does not fit in its own spot");
        yield return null;
    }

    [UnityTest]
    public IEnumerator CraftingARecipeWorks()
    {
        yield return StartNewGame("424242");
        YardPack pack = Object.FindObjectOfType<YardPack>();
        YardCraft craft = Object.FindObjectOfType<YardCraft>();
        Assert.IsNotNull(pack);
        Assert.IsNotNull(craft);
        pack.Give("log", 1);
        int sticks = pack.Count("stick");
        Assert.IsTrue(craft.TryCraft("stick"), "Stick recipe failed");
        Assert.Greater(pack.Count("stick"), sticks, "Crafting did not add sticks");
    }

    [UnityTest]
    public IEnumerator CampfireBurnsFuel()
    {
        yield return StartNewGame("424242");
        YardPack pack = Object.FindObjectOfType<YardPack>();
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsNotNull(pack);
        pack.Give("starter", 1);
        pack.Give("log", 2);

        var go = new GameObject("SmokeCampfire");
        go.transform.position = player.Feet();
        YardCamp camp = go.AddComponent<YardCamp>();
        yield return null;
        camp.Light();
        Assert.IsTrue(camp.IsLit, "Campfire did not light");
        float before = camp.FuelMinutesLeft;
        Assert.Greater(before, 0f);

        YardTime.Current.AddMinutes(5f);
        camp.ApplyBurn();
        Assert.Less(camp.FuelMinutesLeft, before, "Campfire fuel did not burn down");
    }

    [UnityTest]
    public IEnumerator EatingAndDrinkingChangeNeeds()
    {
        yield return StartNewGame("424242");
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsNotNull(player);

        YardTime.Change("hunger", -20f);
        yield return null;
        int hunger = player.Hunger;
        Assert.IsTrue(player.Eat(10), "Eat failed");
        yield return null;
        Assert.Greater(player.Hunger, hunger, "Eating did not raise hunger");

        if (player.Thirst >= player.maxThirst) YardTime.Change("thirst", -20f);
        yield return null;
        int thirst = player.Thirst;
        Assert.IsTrue(player.Drink(10), "Drink failed");
        yield return null;
        Assert.Greater(player.Thirst, thirst, "Drinking did not raise thirst");
    }

    [UnityTest]
    public IEnumerator DebugEnemyTakesDamage()
    {
        yield return StartNewGame("424242");
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        YardActor enemy = YardDebugBehaviorSpawn.Spawn(YardActorKind.Chaser, player.Feet() + new Vector2(2f, 0f));
        Assert.IsNotNull(enemy, "Debug enemy did not spawn");
        int before = enemy.Health;
        enemy.Hit(5);
        Assert.Less(enemy.Health, before, "Enemy health did not drop");
        yield return null;
    }

    [UnityTest]
    public IEnumerator WarningThresholdsMatchApprovedDesign()
    {
        Assert.AreEqual(YardStatusPanel.WarningLevel.None, YardStatusPanel.StatWarningLevel(31f, 100f));
        Assert.AreEqual(YardStatusPanel.WarningLevel.Yellow, YardStatusPanel.StatWarningLevel(30f, 100f));
        Assert.AreEqual(YardStatusPanel.WarningLevel.Yellow, YardStatusPanel.StatWarningLevel(11f, 100f));
        Assert.AreEqual(YardStatusPanel.WarningLevel.Red, YardStatusPanel.StatWarningLevel(10f, 100f));
        Assert.AreEqual(YardStatusPanel.WarningLevel.Red, YardStatusPanel.StatWarningLevel(0f, 100f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator BodyPartInjuriesAndManaSaveAndLoad()
    {
        yield return StartNewGame("424242");
        YardWounds wounds = YardWounds.Current;
        YardMana mana = YardMana.Current;
        Assert.IsNotNull(wounds, "YardWounds was not created");
        Assert.IsNotNull(mana, "YardMana was not created");
        Assert.IsTrue(!mana.Unlocked, "Mana should start locked");

        Assert.IsTrue(!YardWounds.CanRollFracture(14), "Hits below 15 should not roll fractures");
        Assert.IsTrue(YardWounds.CanRollFracture(15), "Hits of 15+ should allow fractures");
        Assert.IsTrue(Mathf.Abs(0f - YardWounds.WoundChancePercent(4)) < 0.01f, "4 dmg should be 0% wound chance");
        Assert.IsTrue(Mathf.Abs(12f - YardWounds.WoundChancePercent(8)) < 0.01f, "8 dmg should be 12% wound chance");
        Assert.IsTrue(Mathf.Abs(95f - YardWounds.WoundChancePercent(20)) < 0.01f, "20 dmg should be 95% wound chance");

        wounds.ClearAll();
        wounds.Apply(YardWounds.BodyPart.Head, YardWounds.Wound.Bruise);
        wounds.Apply(YardWounds.BodyPart.Torso, YardWounds.Wound.Cut);
        wounds.Apply(YardWounds.BodyPart.RightArm, YardWounds.Wound.Cut);
        wounds.Apply(YardWounds.BodyPart.LeftArm, YardWounds.Wound.Bruise);
        wounds.Apply(YardWounds.BodyPart.RightLeg, YardWounds.Wound.Fracture);

        Assert.Less(wounds.StaminaRegenMultiplier(), 1f, "Head injury should slow stamina regen");
        Assert.Greater(wounds.StaminaMaxPenaltyFraction(), 0f, "Torso injury should reduce max stamina");
        Assert.Less(wounds.AttackSpeedMultiplier(), 1f, "Right arm injury should slow swing");
        Assert.Less(wounds.AttackDamageMultiplier(), 1f, "Right arm injury should lower damage");
        Assert.Greater(wounds.BlockStaminaCostMultiplier(), 1f, "Left arm injury should worsen blocking cost");
        Assert.Less(wounds.BlockDamageReductionMultiplier(), 1f, "Left arm injury should worsen block reduction");
        Assert.IsTrue(!wounds.CanRun(), "Fractured leg should prevent sprinting");
        Assert.Less(wounds.SpeedMultiplier(), 1f, "Leg injury should slow walking");

        mana.Unlock();
        mana.SetValue(64f);

        Assert.IsTrue(YardSave.SaveCurrent(), "Save with injuries and mana failed");
        wounds.ClearAll();
        mana.ResetToStart();
        Assert.IsTrue(!wounds.Any, "Wounds should be cleared before load");
        Assert.IsTrue(!mana.Unlocked, "Mana should be locked before load");

        Assert.IsTrue(YardSave.LoadIntoScene(), "Load with injuries and mana failed");
        yield return null;

        wounds = YardWounds.Current;
        mana = YardMana.Current;
        Assert.IsTrue(wounds.HasBruiseOn(YardWounds.BodyPart.Head), "Head bruise not restored");
        Assert.IsTrue(wounds.HasCutOn(YardWounds.BodyPart.Torso), "Torso cut not restored");
        Assert.IsTrue(wounds.HasCutOn(YardWounds.BodyPart.RightArm), "Right arm cut not restored");
        Assert.IsTrue(wounds.HasBruiseOn(YardWounds.BodyPart.LeftArm), "Left arm bruise not restored");
        Assert.IsTrue(wounds.HasUnsplintedFractureOn(YardWounds.BodyPart.RightLeg), "Right leg fracture not restored");
        Assert.IsTrue(mana.Unlocked, "Mana unlock flag not restored");
        Assert.IsTrue(Mathf.Abs(64f - mana.Value) < 0.5f, "Mana value not restored");

        // Legacy generic wound migration check
        var legacySlot = new YardSave.Slot { hasBodyInjuries = false, legacyCut = true, legacyFracture = true };
        wounds.RestoreFrom(legacySlot);
        Assert.IsTrue(wounds.HasCutOn(YardWounds.BodyPart.Torso), "Legacy cut should migrate to torso");
        Assert.IsTrue(wounds.HasUnsplintedFractureOn(YardWounds.BodyPart.RightLeg), "Legacy fracture should migrate to right leg");
    }

    [UnityTest]
    public IEnumerator FinalInjuryArtAndPulseTiming()
    {
        yield return null;
        foreach (string state in new[] { "mild", "severe" })
        {
            var overlays = new System.Collections.Generic.List<string>
            {
                "injury_pulse_C_" + state + "_01_rest",
                "injury_pulse_C_" + state + "_02_medium",
                "injury_pulse_C_" + state + "_03_peak",
                "head_ghost_mask_" + state,
                "head_vignette_" + state
            };
            foreach (string name in overlays)
            {
                Sprite s = Resources.Load<Sprite>(YardInjuryOverlay.Folder + name);
                Assert.IsNotNull(s, "Missing injury overlay " + name);
                Assert.IsTrue(Mathf.Abs(s.rect.width - 480f) < 0.01f && Mathf.Abs(s.rect.height - 270f) < 0.01f, name);
                Assert.AreEqual(FilterMode.Point, s.texture.filterMode, name);
            }
            for (int i = 1; i <= 8; i++)
            {
                string name = "head_daze_stars_" + state + "_0" + i;
                Sprite s = Resources.Load<Sprite>(YardInjuryOverlay.Folder + name);
                Assert.IsNotNull(s, "Missing daze stars " + name);
                Assert.IsTrue(Mathf.Abs(s.rect.width - 32f) < 0.01f && Mathf.Abs(s.rect.height - 16f) < 0.01f, name);
            }
        }
        Assert.IsNotNull(Resources.Load<Shader>("HeadInjuryGhost"), "Missing head ghost shader");
        float[] times = { 0.1f, 0.46f, 0.57f, 0.70f, 0.80f, 0.93f, 1.3f, 1.7f };
        int[] frames = { 0, 1, 2, 1, 0, 1, 0, 0 };
        for (int i = 0; i < times.Length; i++)
            Assert.AreEqual(frames[i], YardInjuryOverlay.PulseFrame(times[i]), "Wrong injury pulse frame");
        Assert.IsTrue(Mathf.Abs(YardInjuryOverlay.ScreenScale(1920, 1080) - 4f) < 0.001f);
    }

    [UnityTest]
    public IEnumerator BackpackSixBySixSharesTopRowWithHotbar()
    {
        yield return StartNewGame("424242");
        YardPack pack = Object.FindObjectOfType<YardPack>();
        Assert.IsNotNull(pack);
        Assert.AreEqual(6, pack.Grid.Cols);
        Assert.AreEqual(6, pack.Grid.Rows);
        Assert.AreEqual(6, pack.HotbarSlotCount);
        Assert.AreEqual(10, YardTuning.Current.gridInventory.chestCols);
        Assert.AreEqual(7, YardTuning.Current.gridInventory.chestRows);
        Assert.IsTrue(!pack.Grid.CanPlace(6, 0, 1, 1), "Backpack must end after six columns");
        Assert.IsTrue(!pack.Grid.CanPlace(0, 6, 1, 1), "Backpack must end after six rows");

        pack.Grid.Clear();
        pack.Grid.Place(new YardGridItem { id = "axe", count = 1, x = 1, y = 0 });
        pack.Grid.Place(new YardGridItem { id = "dagger", count = 1, x = 5, y = 0 });
        pack.Refresh();

        pack.Click("hot", 2);
        Assert.IsTrue(!pack.Holding, "Only the leftmost cell of a multi-cell item is its hotbar slot");

        pack.Click("hot", 1);
        Assert.IsTrue(pack.Holding);
        Assert.AreEqual("axe", pack.HeldId);
        Assert.IsTrue(pack.Grid.ItemAt(1, 0) == null, "Taking from the hotbar must remove the grid item");
        pack.ReturnHeldToOrigin();
        Assert.IsTrue(pack.Grid.ItemAt(1, 0) != null && pack.Grid.ItemAt(1, 0).id == "axe");

        pack.Click("hot", 5);
        Assert.AreEqual("dagger", pack.HeldId);
        pack.ReturnHeldToOrigin();
        Assert.AreEqual(1, pack.Count("axe"));
        Assert.AreEqual(1, pack.Count("dagger"));

        Assert.IsTrue(YardSave.SaveCurrent());
        Assert.IsTrue(YardSave.LoadIntoScene());
        yield return null;
        pack = Object.FindObjectOfType<YardPack>();
        Assert.IsTrue(pack.Grid.ItemAt(1, 0) != null && pack.Grid.ItemAt(1, 0).id == "axe");
        Assert.IsTrue(pack.Grid.ItemAt(5, 0) != null && pack.Grid.ItemAt(5, 0).id == "dagger");
        Assert.AreEqual(1, pack.Count("axe"));
        Assert.AreEqual(1, pack.Count("dagger"));
    }

    [UnityTest]
    public IEnumerator OldInventoryMigratesAndDropsOverflow()
    {
        yield return StartNewGame("424242");
        YardPack pack = Object.FindObjectOfType<YardPack>();
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsTrue(YardSave.SaveCurrent());
        YardSave.Slot old = JsonUtility.FromJson<YardSave.Slot>(File.ReadAllText(YardSave.FilePath));
        old.unifiedHotbar = false;
        old.hasGridPack = true;
        old.gridBag.Clear();
        old.hot.Clear();
        old.hot.Add(new YardSave.SlotItem { slot = 2, id = "axe", count = 1 });
        old.gridBag.Add(new YardSave.GridItemData { id = "skin", count = 1, x = 9, y = 7, rotated = true, hasFill = true, fill = 1 });
        for (int i = 0; i < 25; i++)
            old.gridBag.Add(new YardSave.GridItemData { id = "leatherCap", count = 1, x = (i % 5) * 2, y = (i / 5) % 4 * 2 });
        var before = new System.Collections.Generic.HashSet<YardTwig>(YardTwig.ActiveDrops);
        File.WriteAllText(YardSave.FilePath, JsonUtility.ToJson(old, true));

        Assert.IsTrue(YardSave.LoadIntoScene(), "Loading the old inventory failed");
        yield return null;
        pack = Object.FindObjectOfType<YardPack>();
        player = Object.FindObjectOfType<TopDownWalker>();
        Assert.IsTrue(pack.Grid.ItemAt(2, 0) != null && pack.Grid.ItemAt(2, 0).id == "axe", "Old hotbar items go into the top row first");
        YardGridItem skin = null;
        foreach (YardGridItem item in pack.Grid.Items)
        {
            Assert.IsTrue(pack.Grid.InBounds(item.x, item.y, item.Width, item.Height));
            if (item.id == "skin") skin = item;
        }
        Assert.IsNotNull(skin);
        Assert.AreEqual(1, skin.fill);

        int dropped = 0;
        foreach (YardTwig drop in YardTwig.ActiveDrops)
        {
            if (drop == null || before.Contains(drop)) continue;
            YardSave.DropData data = drop.Capture();
            if (data.id == "leatherCap")
            {
                dropped += data.count;
                Assert.IsTrue(Vector2.Distance(new Vector2(data.x, data.y), player.Feet()) <= 3f * Mathf.Max(1f, YardFit.TileWorld()));
            }
        }
        Assert.IsTrue(dropped > 0, "Overflow should be dropped on the ground");
        Assert.AreEqual(25, pack.Count("leatherCap") + dropped, "Migration must preserve every item");

        Assert.IsTrue(YardSave.SaveCurrent());
        YardSave.Slot updated = JsonUtility.FromJson<YardSave.Slot>(File.ReadAllText(YardSave.FilePath));
        Assert.IsTrue(updated.unifiedHotbar);
        Assert.AreEqual(0, updated.hot.Count, "New saves should not store a separate hotbar");
        Assert.AreEqual(25, pack.Count("leatherCap") + dropped);
        int carried = pack.Count("leatherCap");
        Assert.IsTrue(YardSave.LoadIntoScene());
        yield return null;
        pack = Object.FindObjectOfType<YardPack>();
        Assert.AreEqual(carried, pack.Count("leatherCap"));
    }
}
