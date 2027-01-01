using System.Collections.Generic;
using UnityEngine;

// Shared learned recipes. Skill books and future town trainers both unlock recipes
// through YardCraft.Learn. Recipe ids are stable strings for the save system.
public static class YardKnownRecipes
{
    static readonly HashSet<string> learned = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        learned.Clear();
    }

    public static bool Contains(string recipeId)
    {
        return !string.IsNullOrEmpty(recipeId) && learned.Contains(recipeId);
    }

    public static bool Learn(string recipeId)
    {
        if (string.IsNullOrEmpty(recipeId) || !YardCraft.IsLearnable(recipeId)) return false;
        return learned.Add(recipeId);
    }

    // For saving: copy this list into the save file.
    public static List<string> Capture()
    {
        var ids = new List<string>(learned);
        ids.Sort(System.StringComparer.Ordinal);
        return ids;
    }

    // For loading: older saves have no list and start with only the basic recipes.
    public static void Restore(IEnumerable<string> recipeIds)
    {
        var restored = new List<string>();
        if (recipeIds != null)
            foreach (string id in recipeIds)
                if (YardCraft.IsLearnable(id)) restored.Add(id);
        learned.Clear();
        foreach (string id in restored) learned.Add(id);
    }
}

// Each book teaches exactly one recipe. Books do not award XP.
public static class YardSkillBooks
{
    public class Book
    {
        public string item;
        public string recipe;
        public string sprite;
    }

    static readonly Book[] books =
    {
        new Book { item = "bookHeartyMeal", recipe = "heartyMeal", sprite = "Items/BookHeartyMeal" },
        new Book { item = "bookLeatherArmor", recipe = "leatherArmor", sprite = "Items/BookLeatherArmor" },
        new Book { item = "bookBow", recipe = "bow", sprite = "Items/BookBow" }
    };

    public static int Count { get { return books.Length; } }

    public static Book Get(int index) { return books[index]; }

    public static string RecipeFor(string item)
    {
        foreach (Book b in books)
            if (b.item == item) return b.recipe;
        return null;
    }

    // Item ids for future town sellers, especially the scribe.
    public static List<string> MerchantStock()
    {
        var ids = new List<string>();
        foreach (Book b in books) ids.Add(b.item);
        return ids;
    }

    // Call once when a loot chest is generated and keep the result in that chest.
    // Returns null when the chest gets no book.
    public static string RollLootBook()
    {
        float chance = Mathf.Clamp(YardTuning.Current.skillBooks.lootChestChancePercent, 0f, 100f);
        if (chance <= 0f || books.Length == 0) return null;
        if (chance < 100f && Random.Range(0f, 100f) >= chance) return null;
        return books[Random.Range(0, books.Length)].item;
    }

    // Returns true only when a new recipe was learned; the caller then consumes one book.
    public static bool Read(string item, string recipeName)
    {
        string recipe = RecipeFor(item);
        if (recipe == null) return false;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null || !player.Alive) return false;
        if (string.IsNullOrEmpty(recipeName)) recipeName = recipe;
        if (YardCraft.Knows(recipe))
        {
            YardHud.ShowMessage("You already know the recipe for " + recipeName + ".");
            return false;
        }
        if (!YardKnownRecipes.Learn(recipe)) return false;
        YardHud.ShowMessage("You learned a new recipe: " + recipeName + ".");
        return true;
    }
}
