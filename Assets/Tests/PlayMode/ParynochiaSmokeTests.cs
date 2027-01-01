using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Play-mode smoke tests. Run from Window > General > Test Runner > PlayMode.
public class ParynochiaSmokeTests
{
    string backupPath;
    bool hadBackup;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        backupPath = YardSave.FilePath + ".smoke-backup";
        hadBackup = File.Exists(YardSave.FilePath);
        if (hadBackup) File.Copy(YardSave.FilePath, backupPath, true);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (hadBackup && File.Exists(backupPath))
        {
            File.Copy(backupPath, YardSave.FilePath, true);
            File.Delete(backupPath);
        }
        else if (!hadBackup && File.Exists(YardSave.FilePath))
        {
            File.Delete(YardSave.FilePath);
        }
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
        var grid = new YardGrid(10, 8);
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
}
