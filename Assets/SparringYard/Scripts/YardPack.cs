using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class YardPack : MonoBehaviour
{
    const int BagCount = 20;
    const int HotCount = 5;
    const float Slot = 70f;
    const float Gap = 8f;

    class Def
    {
        public string name;
        public string kind;
        public int heal;
        public int drink;
        public int food;
        public Color color;
        public string mark;
        public Sprite sprite;
        public Sprite emptySprite;
        public bool stack;
        public bool usable;
        public string bookRecipe;
    }

    class Stack
    {
        public string id;
        public int count;
        // Drinks left in this one water skin. -1 means "not set yet", which counts as full.
        // Other items ignore it. Water skins do not stack, so each skin keeps its own amount.
        public int fill = -1;

        // Remaining hits of this individual tool. -1 means full. Separate from water skin fill.
        public int durability = -1;
    }

    class SlotView
    {
        public Image frame;
        public Image icon;
        public Text mark;
        public Text count;
        public string area;
        public int index;
        public Image waterBack;
        public RectTransform waterFill;
    }

    static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
    readonly Stack[] bag = new Stack[BagCount];
    readonly Stack[] hot = new Stack[HotCount];
    Stack weapon;
    Stack armor;
    Stack hand;
    Text tip;

    readonly List<SlotView> views = new List<SlotView>();
    GameObject sheet;
    RectTransform handRt;
    Image handIcon;
    Text handMark;
    Text handName;
    Text handCount;
    Font font;
    bool open;
    bool dragging;
    string originArea;
    int originIndex;
    bool fromChest;
    int chestIndex;
    // The chest or death bag the held stack came from, while fromChest is true.
    IYardStore loot;
    RectTransform panelRt;

    public bool IsOpen { get { return open; } }

    public RectTransform PanelRoot { get { return panelRt; } }

    public void CapturePack(YardSave.Slot slot)
    {
        slot.bag.Clear();
        slot.hot.Clear();
        var bagCopy = new Stack[BagCount];
        var hotCopy = new Stack[HotCount];
        for (int i = 0; i < BagCount; i++)
            if (bag[i] != null && bag[i].count > 0 && !string.IsNullOrEmpty(bag[i].id))
                bagCopy[i] = new Stack { id = bag[i].id, count = bag[i].count, fill = bag[i].fill, durability = bag[i].durability };
        for (int i = 0; i < HotCount; i++)
            if (hot[i] != null && hot[i].count > 0 && !string.IsNullOrEmpty(hot[i].id))
                hotCopy[i] = new Stack { id = hot[i].id, count = hot[i].count, fill = hot[i].fill, durability = hot[i].durability };
        Stack weaponCopy = weapon != null && weapon.count > 0 && !string.IsNullOrEmpty(weapon.id)
            ? new Stack { id = weapon.id, count = weapon.count, fill = weapon.fill, durability = weapon.durability } : null;
        Stack armorCopy = armor != null && armor.count > 0 && !string.IsNullOrEmpty(armor.id)
            ? new Stack { id = armor.id, count = armor.count, fill = armor.fill } : null;

        // If the player is holding an item on the cursor when saving, preserve it in the snapshot
        // without disturbing the live cursor.
        if (hand != null && hand.count > 0 && !string.IsNullOrEmpty(hand.id))
        {
            bool placed = false;
            if (!fromChest)
            {
                if (originArea == "bag" && originIndex >= 0 && originIndex < BagCount && bagCopy[originIndex] == null)
                {
                    bagCopy[originIndex] = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                    placed = true;
                }
                else if (originArea == "hot" && originIndex >= 0 && originIndex < HotCount && hotCopy[originIndex] == null)
                {
                    hotCopy[originIndex] = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                    placed = true;
                }
                else if (originArea == "weapon" && weaponCopy == null)
                {
                    weaponCopy = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                    placed = true;
                }
                else if (originArea == "armor" && armorCopy == null)
                {
                    armorCopy = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                    placed = true;
                }
            }
            if (!placed)
            {
                for (int i = 0; i < BagCount && !placed; i++)
                {
                    if (bagCopy[i] == null)
                    {
                        bagCopy[i] = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                        placed = true;
                    }
                }
            }
            if (!placed)
            {
                for (int i = 0; i < HotCount && !placed; i++)
                {
                    if (hotCopy[i] == null)
                    {
                        hotCopy[i] = new Stack { id = hand.id, count = hand.count, fill = hand.fill, durability = hand.durability };
                        placed = true;
                    }
                }
            }
            if (!placed)
            {
                // Preserve a split stack even when every pack slot is occupied.
                slot.heldId = hand.id;
                slot.heldCount = hand.count;
                slot.hasHeldFill = true;
                slot.heldFill = hand.fill;
                slot.hasHeldDurability = true;
                slot.heldDurability = hand.durability;
            }
        }

        for (int i = 0; i < BagCount; i++)
            if (bagCopy[i] != null)
                slot.bag.Add(new YardSave.SlotItem { slot = i, id = bagCopy[i].id, count = bagCopy[i].count, hasFill = true, fill = bagCopy[i].fill, hasDurability = true, durability = bagCopy[i].durability });
        for (int i = 0; i < HotCount; i++)
            if (hotCopy[i] != null)
                slot.hot.Add(new YardSave.SlotItem { slot = i, id = hotCopy[i].id, count = hotCopy[i].count, hasFill = true, fill = hotCopy[i].fill, hasDurability = true, durability = hotCopy[i].durability });

        slot.weaponId = weaponCopy != null ? weaponCopy.id : "";
        slot.weaponCount = weaponCopy != null ? weaponCopy.count : 0;
        slot.hasWeaponDurability = weaponCopy != null;
        slot.weaponDurability = weaponCopy != null ? weaponCopy.durability : -1;
        slot.armorId = armorCopy != null ? armorCopy.id : "";
        slot.armorCount = armorCopy != null ? armorCopy.count : 0;
        slot.selectedHot = selectedHot;
    }

    public void RestorePack(YardSave.Slot slot)
    {
        if (hand != null) ClearHand();
        for (int i = 0; i < BagCount; i++) bag[i] = null;
        for (int i = 0; i < HotCount; i++) hot[i] = null;
        weapon = null;
        armor = null;

        if (slot.bag != null)
        {
            for (int i = 0; i < slot.bag.Count; i++)
            {
                YardSave.SlotItem item = slot.bag[i];
                if (item == null || item.slot < 0 || item.slot >= BagCount) continue;
                if (string.IsNullOrEmpty(item.id) || item.count <= 0 || !defs.ContainsKey(item.id)) continue;
                bag[item.slot] = new Stack { id = item.id, count = item.count, fill = item.hasFill ? item.fill : -1, durability = item.hasDurability ? item.durability : -1 };
            }
        }
        if (slot.hot != null)
        {
            for (int i = 0; i < slot.hot.Count; i++)
            {
                YardSave.SlotItem item = slot.hot[i];
                if (item == null || item.slot < 0 || item.slot >= HotCount) continue;
                if (string.IsNullOrEmpty(item.id) || item.count <= 0 || !defs.ContainsKey(item.id)) continue;
                hot[item.slot] = new Stack { id = item.id, count = item.count, fill = item.hasFill ? item.fill : -1, durability = item.hasDurability ? item.durability : -1 };
            }
        }
        if (!string.IsNullOrEmpty(slot.weaponId) && slot.weaponCount > 0 && defs.ContainsKey(slot.weaponId))
            weapon = new Stack { id = slot.weaponId, count = slot.weaponCount, durability = slot.hasWeaponDurability ? slot.weaponDurability : -1 };
        if (!string.IsNullOrEmpty(slot.armorId) && slot.armorCount > 0 && defs.ContainsKey(slot.armorId))
            armor = new Stack { id = slot.armorId, count = slot.armorCount };

        if (!string.IsNullOrEmpty(slot.heldId) && slot.heldCount > 0 && defs.ContainsKey(slot.heldId))
        {
            hand = new Stack { id = slot.heldId, count = slot.heldCount, fill = slot.hasHeldFill ? slot.heldFill : -1, durability = slot.hasHeldDurability ? slot.heldDurability : -1 };
            fromChest = false;
            originArea = "bag";
            originIndex = -1;
            dragging = true;
        }
        selectedHot = Mathf.Clamp(slot.selectedHot, 0, HotCount - 1);
        Refresh();
    }

    public void SetOpen(bool value)
    {
        if (hand != null) ReturnHeld();
        open = value;
        if (sheet != null) sheet.SetActive(open);
        HideName();
        Refresh();
    }

    public void ShiftClick(string area, int index)
    {
        if (hand != null) return;
        if (area != "bag" && area != "hot") return;
        Stack slot = Get(area, index);
        if (slot == null) return;
        YardCamp camp = YardCamp.Opened();
        if (camp != null && camp.AcceptShift(slot.id, slot.count))
        {
            Set(area, index, null);
            Refresh();
            return;
        }
        if (!MoveToTopDurable(slot.id, slot.count, area, index, slot.durability, slot.fill)) return;
        Set(area, index, null);
        Refresh();
    }

    public void ShiftFromChest(int index)
    {
        ShiftFromStore(Object.FindObjectOfType<YardChest>(), index);
    }

    public void ShiftFromStore(IYardStore chest, int index)
    {
        if (hand != null) return;
        string id;
        int count;
        int fill;
        if (chest == null || !chest.Peek(index, out id, out count)) return;
        if (!CanMoveToTop(id, count, null, -1)) return;
        int durability = chest is YardChest ? ((YardChest)chest).DurabilityAt(index) : -1;
        if (!chest.Lift(index, out id, out count, out fill)) return;
        if (!MoveToTopDurable(id, count, null, -1, durability, fill))
        {
            if (chest is YardChest) ((YardChest)chest).RestoreDurable(index, id, count, durability, fill);
            else chest.Restore(index, id, count, fill);
        }
        Refresh();
    }

    public void Click(string area, int index)
    {
        if (hand == null) TakeAll(area, index);
        else DropOnPack(area, index);
        Refresh();
    }

    public void AltClick(string area, int index)
    {
        if (hand == null && (area == "bag" || area == "hot"))
        {
            Stack book = Get(area, index);
            Def bookDef;
            if (book != null && defs.TryGetValue(book.id, out bookDef) && bookDef.kind == "book")
            {
                Use(area, index);
                return;
            }
        }
        if (CanTakeAnother(area, index)) TakeOne(area, index);
        else PlaceOneOn(area, index);
        Refresh();
    }

    public void ClickChest(int index)
    {
        ClickStore(Object.FindObjectOfType<YardChest>(), index);
    }

    public void ClickStore(IYardStore chest, int index)
    {
        if (chest == null) return;
        if (hand == null) TakeAllChest(chest, index);
        else DropOnChest(chest, index);
        Refresh();
    }

    public void AltClickChest(int index)
    {
        AltClickStore(Object.FindObjectOfType<YardChest>(), index);
    }

    public void AltClickStore(IYardStore chest, int index)
    {
        if (chest == null) return;
        if (CanTakeAnotherChest(chest, index)) TakeOneChest(chest, index);
        else PlaceOneChest(chest, index);
        Refresh();
    }

    void TakeAll(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return;
        hand = slot;
        originArea = area;
        originIndex = index;
        fromChest = false;
        loot = null;
        dragging = true;
        Set(area, index, null);
    }

    void TakeAllChest(IYardStore chest, int index)
    {
        string id;
        int count;
        int fill;
        int durability = chest is YardChest ? ((YardChest)chest).DurabilityAt(index) : -1;
        if (chest == null || !chest.Lift(index, out id, out count, out fill)) return;
        hand = new Stack { id = id, count = count, fill = fill, durability = durability };
        fromChest = true;
        loot = chest;
        chestIndex = index;
        dragging = true;
    }

    bool CanTakeAnother(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return false;
        if (hand == null) return true;
        if (fromChest || area != originArea || index != originIndex) return false;
        return hand.id == slot.id;
    }

    bool CanTakeAnotherChest(IYardStore chest, int index)
    {
        string id;
        int count;
        if (!chest.Peek(index, out id, out count)) return false;
        if (hand == null) return true;
        if (!fromChest || loot != chest || index != chestIndex) return false;
        return hand.id == id;
    }

    void TakeOne(string area, int index)
    {
        Stack slot = Get(area, index);
        if (slot == null) return;
        if (hand != null && hand.id != slot.id) return;
        if (hand == null)
        {
            hand = new Stack { id = slot.id, count = 0, fill = slot.fill, durability = slot.durability };
            originArea = area;
            originIndex = index;
            fromChest = false;
            dragging = true;
        }
        hand.count++;
        slot.count--;
        if (slot.count <= 0) Set(area, index, null);
    }

    void TakeOneChest(IYardStore chest, int index)
    {
        string id;
        int fill;
        int durability = chest is YardChest ? ((YardChest)chest).DurabilityAt(index) : -1;
        if (!chest.LiftOne(index, out id, out fill)) return;
        if (hand != null && hand.id != id)
        {
            if (chest is YardChest) ((YardChest)chest).RestoreDurable(index, id, 1, durability, fill);
            else chest.Restore(index, id, 1, fill);
            return;
        }
        if (hand == null)
        {
            hand = new Stack { id = id, count = 0, fill = fill, durability = durability };
            fromChest = true;
            loot = chest;
            chestIndex = index;
            dragging = true;
        }
        hand.count++;
    }

    void PlaceOneOn(string area, int index)
    {
        if (hand == null || !TryPlaceOne(area, index)) return;
        hand.count--;
        if (hand.count <= 0) ClearHand();
    }

    void PlaceOneChest(IYardStore chest, int index)
    {
        if (hand == null) return;
        bool placedOne = chest is YardChest ? ((YardChest)chest).PlaceOneDurable(index, hand.id, hand.durability, hand.fill) : chest.PlaceOne(index, hand.id, hand.fill);
        if (!placedOne) return;
        hand.count--;
        if (hand.count <= 0) ClearHand();
    }

    public string SelectedItemId()
    {
        if (selectedHot < 0 || selectedHot >= hot.Length) return null;
        Stack slot = hot[selectedHot];
        return slot == null ? null : slot.id;
    }

    public bool UseSelected()
    {
        if (hand != null) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || !defs.ContainsKey(slot.id)) return true;
        Def def = defs[slot.id];
        if (slot.id == "hoe")
        {
            TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
            YardFarmPlot.TryTill(p);
            return false;
        }
        if (def.kind == "seed")
        {
            TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
            if (YardFarmPlot.TryPlant(p, slot.id))
            {
                slot.count--;
                if (slot.count <= 0) hot[selectedHot] = null;
                Refresh();
            }
            return false;
        }
        if (def.kind == "water" && YardFarmPlot.UnderCursor() != null)
        {
            TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
            YardFarmPlot.TryWaterWithSkin(p, this);
            return false;
        }
        if (def.kind == "book")
        {
            // Reading a book never swings, even when the recipe is already known.
            ConsumeSelected();
            return false;
        }
        if (def.usable) return !ConsumeSelected();
        return def.kind == "weapon";
    }

    bool ConsumeSelected()
    {
        if (hand != null) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || !defs.ContainsKey(slot.id)) return false;
        Def def = defs[slot.id];
        if (!def.usable) return false;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (def.kind == "potion")
        {
            if (player == null || !player.Heal(def.heal)) return false;
        }
        else if (def.kind == "water")
        {
            // The skin is reusable: a drink uses one of its drinks and the skin stays.
            if (SkinDrinks(slot) <= 0) return false;
            if (player == null || !player.Drink(def.drink)) return false;
            slot.fill = SkinDrinks(slot) - 1;
            Refresh();
            return true;
        }
        else if (def.kind == "food")
        {
            if (player == null || !player.Eat(def.food)) return false;
        }
        else if (def.kind == "book")
        {
            if (slot.count <= 0 || !YardSkillBooks.Read(slot.id, ItemName(def.bookRecipe))) return false;
        }
        else return false;
        slot.count--;
        if (slot.count <= 0) hot[selectedHot] = null;
        Refresh();
        return true;
    }

    public bool Stacks(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) && def.stack;
    }

    static readonly Color SlotColor = new Color(0.227f, 0.227f, 0.227f, 1f);
    static readonly Color SlotHover = new Color(0.32f, 0.33f, 0.30f, 1f);
    static readonly Color SlotSelected = new Color(0.46f, 0.40f, 0.18f, 1f);
    static readonly Color Ink = new Color(0.96f, 0.94f, 0.88f, 1f);
    int selectedHot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardPack>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardPack");
        go.AddComponent<YardPack>();
    }

    void Awake()
    {
        defs["tonic"] = new Def { name = "Health potion", kind = "potion", heal = YardTuning.Current.consumables.potionHealth, color = new Color(0.80f, 0.16f, 0.13f), mark = "T", stack = true, usable = true };
        defs["sword"] = new Def { name = "Sword", kind = "weapon", color = new Color(0.78f, 0.80f, 0.84f), mark = "S" };
        defs["mail"] = new Def { name = "Mail", kind = "armor", color = new Color(0.42f, 0.55f, 0.64f), mark = "M" };
        defs["stone"] = new Def { name = "Stone", kind = "material", color = new Color(0.60f, 0.62f, 0.64f), mark = "o", stack = true };
        defs["axe"] = new Def { name = "Axe", kind = "weapon", color = new Color(0.55f, 0.56f, 0.58f), mark = "A" };
        defs["pick"] = new Def { name = "Pickaxe", kind = "weapon", color = new Color(0.62f, 0.64f, 0.68f), mark = "P" };
        defs["crudeAxe"] = new Def { name = "Crude axe", kind = "weapon", color = new Color(0.55f, 0.45f, 0.30f), mark = "A" };
        defs["crudePick"] = new Def { name = "Crude pickaxe", kind = "weapon", color = new Color(0.55f, 0.45f, 0.30f), mark = "P" };
        defs["stick"] = new Def { name = "Stick", kind = "material", color = new Color(0.62f, 0.46f, 0.26f), mark = "/", stack = true };
        defs["skin"] = new Def { name = "Water skin", kind = "water", drink = YardTuning.Current.consumables.waterSkinThirst, color = new Color(0.23f, 0.48f, 0.72f), mark = "W", stack = false, usable = true };
        defs["dagger"] = new Def { name = "Dagger", kind = "weapon", color = new Color(0.70f, 0.72f, 0.76f), mark = "D" };
        defs["mace"] = new Def { name = "Mace", kind = "weapon", color = new Color(0.50f, 0.50f, 0.54f), mark = "m" };
        defs["spear"] = new Def { name = "Spear", kind = "weapon", color = new Color(0.60f, 0.45f, 0.25f), mark = "/" };
        defs["bread"] = new Def { name = "Bread", kind = "food", food = YardTuning.Current.consumables.breadHunger, color = new Color(0.72f, 0.48f, 0.22f), mark = "B", stack = true, usable = true };
        defs["twig"] = new Def { name = "Twig", kind = "material", color = new Color(0.55f, 0.36f, 0.18f), mark = "l", stack = true };
        defs["log"] = new Def { name = "Log", kind = "material", color = new Color(0.45f, 0.28f, 0.14f), mark = "L", stack = true };
        defs["thatch"] = new Def { name = "Thatch", kind = "material", color = new Color(0.72f, 0.62f, 0.28f), mark = "h", stack = true };
        defs["flint"] = new Def { name = "Flint", kind = "material", color = new Color(0.35f, 0.36f, 0.38f), mark = "f", stack = true };
        defs["starter"] = new Def { name = "Fire starter", kind = "tool", color = new Color(0.85f, 0.55f, 0.22f), mark = "F", stack = true };
        defs["shield"] = new Def { name = "Shield", kind = "shield", color = new Color(0.62f, 0.45f, 0.26f), mark = "Sh" };
        defs["shield"].sprite = Resources.Load<Sprite>("Items/Shield");
        defs["camp"] = new Def { name = "Campfire", kind = "place", color = new Color(0.55f, 0.32f, 0.16f), mark = "C", stack = true };
        YardTuning.SkillBooksGroup bookTuning = YardTuning.Current.skillBooks;
        if (bookTuning == null) bookTuning = new YardTuning.SkillBooksGroup();
        defs["leather"] = new Def { name = "Leather", kind = "material", color = new Color(0.60f, 0.38f, 0.20f), mark = "Le", stack = true };
        defs["bowstring"] = new Def { name = "Bowstring", kind = "material", color = new Color(0.72f, 0.70f, 0.58f), mark = "Bs", stack = true };
        defs["heartyMeal"] = new Def { name = "Hearty campfire meal", kind = "food", food = bookTuning.heartyMealHunger, color = new Color(0.70f, 0.30f, 0.16f), mark = "Hm", stack = true, usable = true };
        defs["leatherArmor"] = new Def { name = "Leather armor", kind = "armor", color = new Color(0.52f, 0.32f, 0.18f), mark = "La" };
        defs["bow"] = new Def { name = "Bow", kind = "weapon", color = new Color(0.65f, 0.48f, 0.28f), mark = "Bw" };
        Color[] bookColors =
        {
            new Color(0.62f, 0.24f, 0.18f),
            new Color(0.42f, 0.30f, 0.16f),
            new Color(0.20f, 0.42f, 0.30f)
        };
        for (int i = 0; i < YardSkillBooks.Count; i++)
        {
            YardSkillBooks.Book book = YardSkillBooks.Get(i);
            defs[book.item] = new Def
            {
                name = "Book: " + ItemName(book.recipe),
                kind = "book",
                bookRecipe = book.recipe,
                color = bookColors[i % bookColors.Length],
                mark = "Bk",
                stack = true,
                usable = true,
                sprite = Resources.Load<Sprite>(book.sprite)
            };
        }
        defs["tonic"].sprite = Resources.Load<Sprite>("Items/HealthPotion");
        defs["stone"].sprite = Resources.Load<Sprite>("Items/Stone");
        defs["axe"].sprite = Resources.Load<Sprite>("Items/Axe");
        defs["pick"].sprite = Resources.Load<Sprite>("Items/Pickaxe");
        defs["crudeAxe"].sprite = Resources.Load<Sprite>("Items/CrudeAxe");
        defs["crudePick"].sprite = Resources.Load<Sprite>("Items/CrudePickaxe");
        defs["stick"].sprite = Resources.Load<Sprite>("Items/Stick");
        defs["sword"].sprite = Resources.Load<Sprite>("Items/Sword");
        defs["dagger"].sprite = Resources.Load<Sprite>("Items/Dagger");
        defs["mace"].sprite = Resources.Load<Sprite>("Items/Mace");
        defs["spear"].sprite = Resources.Load<Sprite>("Items/Spear");
        defs["skin"].sprite = Resources.Load<Sprite>("Items/WaterSkin");
        defs["skin"].emptySprite = Resources.Load<Sprite>("Items/WaterSkinEmpty");
        defs["bread"].sprite = Resources.Load<Sprite>("Items/Bread");
        defs["twig"].sprite = Resources.Load<Sprite>("Items/Twig");
        defs["log"].sprite = Resources.Load<Sprite>("Items/Log");
        defs["thatch"].sprite = Resources.Load<Sprite>("Items/Thatch");
        defs["flint"].sprite = Resources.Load<Sprite>("Items/Flint");
        defs["starter"].sprite = Resources.Load<Sprite>("Items/Starter");
        defs["camp"].sprite = Resources.Load<Sprite>("World/CampFresh");
        YardTuning.CookingGroup cook = YardTuning.Current.cooking;
        defs["rawmeat"] = new Def { name = "Raw meat", kind = "food", food = cook.rawMeatHunger, color = new Color(0.80f, 0.30f, 0.30f), mark = "r", stack = true, usable = true };
        defs["cookedmeat"] = new Def { name = "Cooked meat", kind = "food", food = cook.cookedMeatHunger, color = new Color(0.47f, 0.26f, 0.14f), mark = "c", stack = true, usable = true };
        defs["berries"] = new Def { name = "Berries", kind = "food", food = cook.berriesHunger, color = new Color(0.59f, 0.12f, 0.24f), mark = "b", stack = true, usable = true };
        defs["driedberries"] = new Def { name = "Dried berries", kind = "food", food = cook.driedBerriesHunger, color = new Color(0.31f, 0.14f, 0.27f), mark = "d", stack = true, usable = true };
        defs["rawmeat"].sprite = Resources.Load<Sprite>("Items/RawMeat");
        defs["cookedmeat"].sprite = Resources.Load<Sprite>("Items/CookedMeat");
        defs["berries"].sprite = Resources.Load<Sprite>("Items/Berries");
        defs["driedberries"].sprite = Resources.Load<Sprite>("Items/DriedBerries");
        YardTuning.FarmingGroup farm = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
        defs["hoe"] = new Def { name = "Hoe", kind = "tool", color = new Color(0.55f, 0.42f, 0.24f), mark = "Ho", stack = false };
        defs["turnipSeed"] = new Def { name = "Turnip seeds", kind = "seed", color = new Color(0.68f, 0.46f, 0.64f), mark = "ts", stack = true };
        defs["wheatSeed"] = new Def { name = "Wheat seeds", kind = "seed", color = new Color(0.84f, 0.74f, 0.34f), mark = "ws", stack = true };
        defs["turnip"] = new Def { name = "Turnip", kind = "food", food = farm.turnipHunger, color = new Color(0.74f, 0.44f, 0.70f), mark = "Tu", stack = true, usable = true };
        defs["wheat"] = new Def { name = "Wheat", kind = "material", color = new Color(0.90f, 0.76f, 0.24f), mark = "Wh", stack = true };
    }

    void Start()
    {
        armor = new Stack { id = "mail", count = 1 };
        hot[0] = new Stack { id = "tonic", count = 3 };
        bag[0] = new Stack { id = "tonic", count = 1 };

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("PackCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        BuildPack(canvasGo.transform);
        BuildHand(canvasGo.transform);
        sheet.SetActive(false);
        Refresh();
    }

    void Update()
    {
        if (YardDeath.InDeath || YardSkills.BlocksInput) return;
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            YardCamp fire = YardCamp.Opened();
            if (fire != null)
            {
                fire.Close();
                return;
            }
            YardChest chest = Object.FindObjectOfType<YardChest>();
            if (chest != null && chest.IsOpen)
            {
                chest.CloseFromKey();
                return;
            }
            YardDeathBag deathBag = YardDeathBag.Opened();
            if (deathBag != null)
            {
                deathBag.CloseStore();
                return;
            }
            SetOpen(!open);
        }
        for (int i = 0; i < HotCount; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                if (selectedHot == i) ConsumeSelected();
                else selectedHot = i;
                Refresh();
            }
        }
        if (handRt != null)
        {
            bool show = hand != null;
            handRt.gameObject.SetActive(show);
            if (show)
            {
                RectTransform canvasRt = handRt.parent as RectTransform;
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Input.mousePosition, null, out local);
                handRt.anchoredPosition = local + new Vector2(18f, -18f);
            }
        }
    }

    void BuildPack(Transform canvas)
    {
        const float pad = 16f;
        const float equipW = 110f;
        const float gapCol = 16f;
        float gridW = HotCount * Slot + (HotCount - 1) * Gap;
        float gridH = 4 * Slot + 3 * Gap;
        float width = pad + equipW + gapCol + gridW + pad;
        float height = 12f + Slot + 26f + gridH + 36f + 30f;

        var rootGo = new GameObject("PackRoot");
        rootGo.transform.SetParent(canvas, false);
        var rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.anchoredPosition = new Vector2(28f, -24f);
        rootRt.sizeDelta = new Vector2(width, height);
        panelRt = rootRt;

        var backdrop = NewImage("Pack", rootGo.transform, null);
        var brt = backdrop.rectTransform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;
        backdrop.color = new Color(0.10f, 0.11f, 0.09f, 0.94f);
        var rim = backdrop.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);
        sheet = backdrop.gameObject;

        float gridLeft = pad;
        float hotY = height - 12f - Slot * 0.5f;
        for (int i = 0; i < HotCount; i++)
        {
            float x = gridLeft + i * (Slot + Gap) + Slot * 0.5f;
            SlotView view = MakeSlot(rootGo.transform, "hot", i, new Vector2(x, hotY));
            Text key = MakeText("Key", view.frame.transform, (i + 1).ToString(), 16, TextAnchor.UpperLeft);
            var krt = key.rectTransform;
            krt.anchorMin = Vector2.zero;
            krt.anchorMax = Vector2.one;
            krt.offsetMin = new Vector2(4f, 0f);
            krt.offsetMax = new Vector2(0f, -2f);
            key.color = new Color(1f, 1f, 1f, 0.55f);
            key.raycastTarget = false;
        }

        Text title = MakeText("Title", backdrop.transform, "PACK", 28, TextAnchor.MiddleLeft);
        title.rectTransform.anchorMin = new Vector2(0f, 0f);
        title.rectTransform.anchorMax = new Vector2(0f, 0f);
        title.rectTransform.pivot = new Vector2(0f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(pad + gridW + gapCol, hotY);
        title.rectTransform.sizeDelta = new Vector2(equipW, 34f);
        title.raycastTarget = false;

        Text hint = MakeText("Hint", backdrop.transform, "1-5 selects a slot    Left click uses it", 16, TextAnchor.LowerLeft);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(pad, 8f);
        hint.rectTransform.sizeDelta = new Vector2(-pad * 2f, 24f);
        hint.color = new Color(0.75f, 0.74f, 0.66f, 1f);
        hint.raycastTarget = false;

        weightText = MakeWeightText("Weight", backdrop.transform, pad, 48f, 220f, TextAnchor.MiddleLeft);
        weightWarning = MakeWeightText("WeightWarning", backdrop.transform, pad, 48f, width - pad * 2f, TextAnchor.MiddleRight);
        weightText.fontSize = 16;
        weightWarning.fontSize = 16;
        closedWeightWarning = MakeWeightText("ClosedWeightWarning", rootGo.transform, pad + gridW + gapCol, hotY, 360f, TextAnchor.MiddleLeft);
        var warningOutline = closedWeightWarning.gameObject.AddComponent<Outline>();
        warningOutline.effectColor = new Color(0.08f, 0.12f, 0.05f, 1f);
        warningOutline.effectDistance = new Vector2(2f, -2f);
        closedWeightWarning.gameObject.SetActive(false);

        float equipX = pad + gridW + gapCol + equipW * 0.5f;
        float bagTop = hotY - Slot * 0.5f - 26f - Slot * 0.5f;
        MakeEquip(backdrop.transform, "ARMOR", "armor", new Vector2(equipX, bagTop));

        int n = 0;
        for (int row = 0; row < 4; row++)
        {
            for (int col = 0; col < HotCount; col++)
            {
                float x = gridLeft + col * (Slot + Gap) + Slot * 0.5f;
                float y = bagTop - row * (Slot + Gap);
                MakeSlot(backdrop.transform, "bag", n, new Vector2(x, y));
                n++;
            }
        }
    }

    void MakeEquip(Transform parent, string label, string area, Vector2 center)
    {
        Text text = MakeText(label, parent, label, 16, TextAnchor.LowerCenter);
        text.rectTransform.anchorMin = new Vector2(0f, 0f);
        text.rectTransform.anchorMax = new Vector2(0f, 0f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.anchoredPosition = new Vector2(center.x, center.y + Slot * 0.5f + 2f);
        text.rectTransform.sizeDelta = new Vector2(100f, 20f);
        text.raycastTarget = false;
        MakeSlot(parent, area, 0, center);
    }

    SlotView MakeSlot(Transform parent, string area, int index, Vector2 center)
    {
        var frame = NewImage(area + index, parent, null);
        var rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        rt.sizeDelta = new Vector2(Slot, Slot);
        frame.color = SlotColor;
        var click = frame.gameObject.AddComponent<PackSlot>();
        click.pack = this;
        click.area = area;
        click.index = index;

        var icon = NewImage("Icon", frame.transform, null);
        icon.rectTransform.anchorMin = new Vector2(0.18f, 0.18f);
        icon.rectTransform.anchorMax = new Vector2(0.82f, 0.82f);
        icon.rectTransform.offsetMin = Vector2.zero;
        icon.rectTransform.offsetMax = Vector2.zero;
        icon.raycastTarget = false;

        Text mark = MakeText("Mark", icon.transform, "", 28, TextAnchor.MiddleCenter);
        mark.rectTransform.anchorMin = Vector2.zero;
        mark.rectTransform.anchorMax = Vector2.one;
        mark.rectTransform.offsetMin = Vector2.zero;
        mark.rectTransform.offsetMax = Vector2.zero;
        mark.raycastTarget = false;

        Text count = MakeText("Count", frame.transform, "", 16, TextAnchor.LowerRight);
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = new Vector2(0f, 2f);
        count.rectTransform.offsetMax = new Vector2(-4f, 0f);
        count.raycastTarget = false;

        // Small blue water bar along the bottom of the slot, shown only for a water skin.
        var waterBack = NewImage("WaterBar", frame.transform, null);
        var wbrt = waterBack.rectTransform;
        wbrt.anchorMin = new Vector2(0.10f, 0.04f);
        wbrt.anchorMax = new Vector2(0.90f, 0.12f);
        wbrt.offsetMin = Vector2.zero;
        wbrt.offsetMax = Vector2.zero;
        waterBack.color = new Color(0.05f, 0.07f, 0.10f, 0.9f);
        waterBack.raycastTarget = false;
        var waterFill = NewImage("WaterFill", waterBack.transform, null);
        var wfrt = waterFill.rectTransform;
        wfrt.anchorMin = Vector2.zero;
        wfrt.anchorMax = Vector2.one;
        wfrt.offsetMin = Vector2.zero;
        wfrt.offsetMax = Vector2.zero;
        waterFill.color = new Color(0.22f, 0.55f, 0.95f, 1f);
        waterFill.raycastTarget = false;
        waterBack.gameObject.SetActive(false);

        var view = new SlotView { frame = frame, icon = icon, mark = mark, count = count, area = area, index = index, waterBack = waterBack, waterFill = wfrt };
        views.Add(view);
        return view;
    }

    void BuildHand(Transform canvas)
    {
        // Draw the held item above the campfire window (140), below the action menu (220).
        // No GraphicRaycaster: clicks pass through to the slots underneath.
        var handCanvasGo = new GameObject("HandCanvas");
        handCanvasGo.transform.SetParent(canvas.parent, false);
        var handCanvas = handCanvasGo.AddComponent<Canvas>();
        handCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        handCanvas.sortingOrder = 150;
        var handScaler = handCanvasGo.AddComponent<CanvasScaler>();
        handScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        handScaler.referenceResolution = new Vector2(1920f, 1080f);
        handScaler.matchWidthOrHeight = 0.5f;

        handIcon = NewImage("Hand", handCanvasGo.transform, null);
        handRt = handIcon.rectTransform;
        handRt.anchorMin = new Vector2(0.5f, 0.5f);
        handRt.anchorMax = new Vector2(0.5f, 0.5f);
        handRt.pivot = new Vector2(0f, 1f);
        handRt.sizeDelta = new Vector2(36f, 36f);
        handIcon.raycastTarget = false;
        handMark = MakeText("Mark", handIcon.transform, "", 20, TextAnchor.MiddleCenter);
        handMark.rectTransform.anchorMin = Vector2.zero;
        handMark.rectTransform.anchorMax = Vector2.one;
        handMark.rectTransform.offsetMin = Vector2.zero;
        handMark.rectTransform.offsetMax = Vector2.zero;
        handMark.raycastTarget = false;
        handName = MakeText("Name", handIcon.transform, "", 16, TextAnchor.MiddleLeft);
        handName.rectTransform.anchorMin = new Vector2(1f, 0.5f);
        handName.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        handName.rectTransform.pivot = new Vector2(0f, 0.5f);
        handName.rectTransform.anchoredPosition = new Vector2(6f, 0f);
        handName.rectTransform.sizeDelta = new Vector2(160f, 24f);
        handName.alignment = TextAnchor.MiddleLeft;
        handName.raycastTarget = false;
        handCount = MakeText("Count", handIcon.transform, "", 16, TextAnchor.LowerRight);
        handCount.rectTransform.anchorMin = Vector2.zero;
        handCount.rectTransform.anchorMax = Vector2.one;
        handCount.rectTransform.offsetMin = new Vector2(0f, -2f);
        handCount.rectTransform.offsetMax = new Vector2(4f, 0f);
        handCount.raycastTarget = false;
        tip = MakeText("Tip", canvas, "", 18, TextAnchor.MiddleLeft);
        tip.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        tip.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        tip.rectTransform.pivot = new Vector2(0f, 0f);
        tip.rectTransform.sizeDelta = new Vector2(220f, 24f);
        tip.raycastTarget = false;
        tip.gameObject.SetActive(false);
    }

    public string ItemName(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) ? def.name : null;
    }

    public void ShowName(string itemName, RectTransform slot)
    {
        if (tip == null || string.IsNullOrEmpty(itemName) || slot == null)
        {
            HideName();
            return;
        }
        RectTransform canvasRt = tip.rectTransform.parent as RectTransform;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, slot.position);
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, null, out local);
        tip.text = itemName;
        // Tool tooltips have a second line showing the remaining durability.
        tip.rectTransform.sizeDelta = itemName.Contains("\n") ? new Vector2(YardTuning.Current.durability.tooltipWidth, YardTuning.Current.durability.tooltipHeight) : new Vector2(220f, 24f);
        tip.rectTransform.anchoredPosition = local + new Vector2(slot.rect.width * 0.5f + 8f, 0f);
        tip.gameObject.SetActive(true);
    }

    public void ShowItem(string id, RectTransform slot)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def))
        {
            HideName();
            return;
        }
        ShowName(def.name + ": " + FormatKg(UnitWeight(id)) + (def.stack ? " kg each" : " kg"), slot);
    }

    // Hover text. A weapon with its own skill also shows that skill's level and XP.
    string WeaponTip(string id)
    {
        string label = ItemName(id);
        YardWeaponType type = YardWeapons.TypeOf(id);
        YardWeaponStats stats = YardWeapons.StatsFor(id, false);
        if (!stats.IsWeaponSkill) return label;
        string skill = YardWeaponSkills.Name(type);
        int lvl = YardWeaponSkills.GetLevel(type);
        string xp = lvl >= YardWeaponSkills.MaxLevel ? "Max level" : YardWeaponSkills.GetXp(type) + "/" + YardWeaponSkills.XpToNext(type) + " XP";
        return label + "\n" + skill + " skill: level " + lvl + " (" + xp + ")";
    }

    public void ShowItemFull(string id, int durability, RectTransform slot)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def))
        {
            HideName();
            return;
        }
        string text = def.name + ": " + FormatKg(UnitWeight(id)) + (def.stack ? " kg each" : " kg");
        if (YardDurability.IsTool(id))
            text += "\nDurability: " + YardDurability.Remaining(id, durability) + " / " + YardDurability.Max(id);
        YardWeaponType type = YardWeapons.TypeOf(id);
        YardWeaponStats stats = YardWeapons.StatsFor(id, false);
        if (stats.IsWeaponSkill)
        {
            string skill = YardWeaponSkills.Name(type);
            int lvl = YardWeaponSkills.GetLevel(type);
            string xp = lvl >= YardWeaponSkills.MaxLevel ? "Max level" : YardWeaponSkills.GetXp(type) + "/" + YardWeaponSkills.XpToNext(type) + " XP";
            text += "\n" + skill + " skill: level " + lvl + " (" + xp + ")";
        }
        if (Kind(id) == "book") text += "\n(right-click to read)";
        ShowName(text, slot);
    }

    public void HideName()
    {
        if (tip != null) tip.gameObject.SetActive(false);
    }

    public void Hover(string area, int index, bool over)
    {
        RectTransform slot = null;
        foreach (var view in views)
        {
            if (view.area != area || view.index != index) continue;
            view.frame.color = FrameColor(area, index, over);
            slot = view.frame.rectTransform;
        }
        if (!over || slot == null)
        {
            HideName();
            return;
        }
        Stack held = Get(area, index);
        if (held == null) ShowName(null, slot);
        else ShowItemFull(held.id, held.durability, slot);
    }

    void CancelDrag()
    {
        if (dragging) ReturnHeld();
    }

    bool TryPlaceOne(string area, int index)
    {
        if (hand == null || !Accepts(area, hand)) return false;
        Stack slot = Get(area, index);
        if (slot == null)
        {
            Set(area, index, new Stack { id = hand.id, count = 1, fill = hand.fill, durability = hand.durability });
            return true;
        }
        if (slot.id == hand.id && defs[hand.id].stack)
        {
            slot.count++;
            return true;
        }
        return false;
    }

    void DropOnPack(string area, int index)
    {
        if (!fromChest && area == originArea && index == originIndex)
        {
            ReturnHeld();
            return;
        }
        if (!Accepts(area, hand))
        {
            ReturnHeld();
            return;
        }
        Stack slot = Get(area, index);
        if (slot == null)
        {
            Set(area, index, hand);
            ClearHand();
            return;
        }
        if (slot.id == hand.id && defs[hand.id].stack)
        {
            slot.count += hand.count;
            ClearHand();
            return;
        }
        Stack displaced = slot;
        Set(area, index, hand);
        if (fromChest)
        {
            IYardStore source = LiveStore();
            if (source is YardChest) ((YardChest)source).RestoreDurable(chestIndex, displaced.id, displaced.count, displaced.durability, displaced.fill);
            else if (source != null) source.Restore(chestIndex, displaced.id, displaced.count, displaced.fill);
            else GiveDurable(displaced.id, displaced.count, displaced.durability, displaced.fill);
        }
        else Set(originArea, originIndex, displaced);
        ClearHand();
    }

    void DropOnChest(IYardStore chest, int index)
    {
        string displacedId;
        int displacedCount;
        displacedId = null;
        displacedCount = 0;
        int displacedFill = -1;
        int displacedDurability = -1;
        bool placed = chest is YardChest
            ? ((YardChest)chest).PlaceDurable(index, hand.id, hand.count, hand.durability, hand.fill, out displacedId, out displacedCount, out displacedDurability, out displacedFill)
            : (chest != null && chest.Place(index, hand.id, hand.count, hand.fill, out displacedId, out displacedCount, out displacedFill));
        if (chest == null || hand == null || !placed)
        {
            ReturnHeld();
            return;
        }
        if (!string.IsNullOrEmpty(displacedId))
        {
            IYardStore source = LiveStore();
            if (fromChest && source is YardChest) ((YardChest)source).RestoreDurable(chestIndex, displacedId, displacedCount, displacedDurability, displacedFill);
            else if (fromChest && source != null) source.Restore(chestIndex, displacedId, displacedCount, displacedFill);
            else if (fromChest) GiveDurable(displacedId, displacedCount, displacedDurability, displacedFill);
            else Set(originArea, originIndex, new Stack { id = displacedId, count = displacedCount, fill = displacedFill, durability = displacedDurability });
        }
        ClearHand();
    }

    void ReturnHeld()
    {
        if (hand == null)
        {
            dragging = false;
            fromChest = false;
            return;
        }
        if (fromChest)
        {
            IYardStore source = LiveStore();
            if (source is YardChest) ((YardChest)source).RestoreDurable(chestIndex, hand.id, hand.count, hand.durability, hand.fill);
            else if (source != null) source.Restore(chestIndex, hand.id, hand.count, hand.fill);
            else GiveDurable(hand.id, hand.count, hand.durability, hand.fill);
        }
        else
        {
            if (originIndex < 0)
            {
                if (GiveDurable(hand.id, hand.count, hand.durability, hand.fill)) ClearHand();
                return;
            }
            Stack occupied = Get(originArea, originIndex);
            if (occupied == null) Set(originArea, originIndex, hand);
            else if (occupied.id == hand.id && defs[hand.id].stack) occupied.count += hand.count;
            else GiveDurable(hand.id, hand.count, hand.durability, hand.fill);
        }
        ClearHand();
    }

    bool CanMoveToTop(string id, int count, string skipArea, int skipIndex)
    {
        int hotIndex;
        int bagIndex;
        bool merge;
        return FindTop(id, skipArea, skipIndex, out hotIndex, out bagIndex, out merge);
    }

    bool MoveToTop(string id, int count, string skipArea, int skipIndex, int fill = -1)
    {
        int hotIndex;
        int bagIndex;
        bool merge;
        if (!FindTop(id, skipArea, skipIndex, out hotIndex, out bagIndex, out merge)) return false;
        if (merge)
        {
            if (hotIndex >= 0) hot[hotIndex].count += count;
            else bag[bagIndex].count += count;
            return true;
        }
        Stack made = new Stack { id = id, count = count, fill = fill, durability = movingDurability };
        if (hotIndex >= 0) hot[hotIndex] = made;
        else bag[bagIndex] = made;
        return true;
    }

    bool FindTop(string id, string skipArea, int skipIndex, out int hotIndex, out int bagIndex, out bool merge)
    {
        hotIndex = -1;
        bagIndex = -1;
        merge = false;
        int limit = RankOf(skipArea, skipIndex);
        bool stackable = defs.ContainsKey(id) && defs[id].stack;
        for (int i = 0; i < hot.Length; i++)
        {
            if (RankOf("hot", i) >= limit) break;
            if (stackable && hot[i] != null && hot[i].id == id)
            {
                hotIndex = i;
                merge = true;
                return true;
            }
            if (hot[i] == null)
            {
                hotIndex = i;
                return true;
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (RankOf("bag", i) >= limit) break;
            if (stackable && bag[i] != null && bag[i].id == id)
            {
                bagIndex = i;
                merge = true;
                return true;
            }
            if (bag[i] == null)
            {
                bagIndex = i;
                return true;
            }
        }
        return false;
    }

    int RankOf(string area, int index)
    {
        if (area == "hot") return index;
        if (area == "bag") return hot.Length + index;
        return int.MaxValue;
    }

    void ClearHand()
    {
        hand = null;
        dragging = false;
        fromChest = false;
    }

    // The chest or death bag the held stack came from, or null if it came from the pack.
    public IYardStore HeldFrom { get { return hand != null && fromChest ? loot : null; } }

    // Puts a stack held on the cursor back where it came from (used when the player dies).
    public void ReturnHeldToOrigin()
    {
        if (hand != null) ReturnHeld();
        Refresh();
    }

    // Death penalty. Picks floor(occupied pack slots * share) of the occupied slots in the
    // 5x4 pack at random and removes those whole stacks, handing them back in ids/counts.
    // A stack held on the cursor goes back to its slot first. Hotbar and equipment are not touched.
    public void TakeDeathDrop(float share, List<string> ids, List<int> counts)
    {
        ReturnHeldToOrigin();
        var occupied = new List<int>();
        for (int i = 0; i < bag.Length; i++)
            if (bag[i] != null && bag[i].count > 0) occupied.Add(i);
        int take = Mathf.FloorToInt(occupied.Count * Mathf.Clamp01(share) + 0.0001f);
        take = Mathf.Clamp(take, 0, occupied.Count);
        for (int i = 0; i < take; i++)
        {
            int j = Random.Range(i, occupied.Count);
            int tmp = occupied[i];
            occupied[i] = occupied[j];
            occupied[j] = tmp;
            int slot = occupied[i];
            ids.Add(bag[slot].id);
            counts.Add(bag[slot].count);
            bag[slot] = null;
        }
        Refresh();
    }

    // The store the held stack came from, or null if it is gone (for example an expired bag).
    IYardStore LiveStore()
    {
        if (loot == null) return null;
        UnityEngine.Object obj = loot as UnityEngine.Object;
        if (obj == null) return null;
        return loot;
    }

    public bool Holding { get { return hand != null; } }
    public string HeldId { get { return hand == null ? null : hand.id; } }
    public int HeldCount { get { return hand == null ? 0 : hand.count; } }

    public void SetHeld(string id, int count)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return;
        hand = new Stack { id = id, count = count };
        dragging = true;
        fromChest = false;
        originArea = "bag";
        originIndex = -1;
        Refresh();
    }

    public void ClearHeld()
    {
        ClearHand();
        Refresh();
    }

    public int Count(string id)
    {
        int n = 0;
        for (int i = 0; i < bag.Length; i++)
            if (bag[i] != null && bag[i].id == id) n += bag[i].count;
        for (int i = 0; i < hot.Length; i++)
            if (hot[i] != null && hot[i].id == id) n += hot[i].count;
        return n;
    }

    public bool Consume(string id, int count)
    {
        if (count <= 0) return true;
        if (Count(id) < count) return false;
        int left = Drain(bag, id, count);
        left = Drain(hot, id, left);
        Refresh();
        return left <= 0;
    }

    public bool ConsumeSelectedOne()
    {
        if (selectedHot < 0 || selectedHot >= hot.Length) return false;
        Stack slot = hot[selectedHot];
        if (slot == null || slot.count <= 0) return false;
        slot.count--;
        if (slot.count <= 0) hot[selectedHot] = null;
        Refresh();
        return true;
    }

    public bool ConsumeHeldOne()
    {
        if (hand == null || hand.count <= 0) return false;
        hand.count--;
        if (hand.count <= 0) ClearHand();
        Refresh();
        return true;
    }

    public string Kind(string id)
    {
        Def def;
        return defs.TryGetValue(id, out def) ? def.kind : null;
    }

    static int Drain(Stack[] slots, string id, int left)
    {
        for (int i = 0; i < slots.Length && left > 0; i++)
        {
            if (slots[i] == null || slots[i].id != id) continue;
            int take = Mathf.Min(left, slots[i].count);
            slots[i].count -= take;
            left -= take;
            if (slots[i].count <= 0) slots[i] = null;
        }
        return left;
    }

    public Sprite ItemSprite(string id)
    {
        Def def;
        if (string.IsNullOrEmpty(id) || !defs.TryGetValue(id, out def)) return null;
        return def.sprite;
    }

    public bool Give(string id, int count, int fill = -1)
    {
        if (count <= 0 || !defs.ContainsKey(id)) return false;
        Def def = defs[id];
        if (def.stack)
        {
            for (int i = 0; i < bag.Length; i++)
            {
                if (bag[i] != null && bag[i].id == id)
                {
                    bag[i].count += count;
                    Refresh();
                    return true;
                }
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (bag[i] == null)
            {
                bag[i] = new Stack { id = id, count = count, fill = fill, durability = givingDurability };
                Refresh();
                return true;
            }
        }
        return false;
    }

    void Use(string area, int index)
    {
        if (hand != null) return;
        Stack slot = Get(area, index);
        if (slot == null || !defs.ContainsKey(slot.id)) return;
        Def def = defs[slot.id];
        if (def.kind == "book")
        {
            HideName();
            if (slot.count > 0 && YardSkillBooks.Read(slot.id, ItemName(def.bookRecipe)))
            {
                slot.count--;
                if (slot.count <= 0) Set(area, index, null);
                Refresh();
            }
            return;
        }
        if (def.kind == "potion")
        {
            TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
            if (player == null || !player.Heal(def.heal)) return;
            slot.count--;
            if (slot.count <= 0) Set(area, index, null);
            Refresh();
            return;
        }
        if (def.kind != "weapon" && def.kind != "armor") return;
        if (area == def.kind) return;
        Stack worn = Get(def.kind, 0);
        if (worn != null && !Accepts(area, worn)) return;
        Set(def.kind, 0, slot);
        Set(area, index, worn);
    }

    bool Accepts(string area, Stack stack)
    {
        if (stack == null || !defs.ContainsKey(stack.id)) return false;
        if (area == "bag" || area == "hot") return true;
        return defs[stack.id].kind == area;
    }

    Stack Get(string area, int index)
    {
        if (area == "bag") return bag[index];
        if (area == "hot") return hot[index];
        if (area == "weapon") return weapon;
        return armor;
    }

    void Set(string area, int index, Stack stack)
    {
        if (area == "bag") bag[index] = stack;
        else if (area == "hot") hot[index] = stack;
        else if (area == "weapon") weapon = stack;
        else if (area == "armor") armor = stack;
    }

    // Weight is always derived from what the player carries now, including after loading a save.
    // Chests and campfires are not part of these slots.
    public float TotalWeight
    {
        get
        {
            decimal total = 0m;
            for (int i = 0; i < bag.Length; i++) total += StackWeight(bag[i]);
            for (int i = 0; i < hot.Length; i++) total += StackWeight(hot[i]);
            total += StackWeight(weapon);
            total += StackWeight(armor);
            total += StackWeight(hand);
            return (float)total;
        }
    }

    decimal StackWeight(Stack stack)
    {
        if (stack == null || stack.count <= 0 || string.IsNullOrEmpty(stack.id)) return 0m;
        return (decimal)UnitWeight(stack.id) * stack.count;
    }

    public float UnitWeight(string id)
    {
        Def def;
        string kind = id != null && defs.TryGetValue(id, out def) ? def.kind : null;
        return YardTuning.Current.carryWeight.WeightOf(id, kind);
    }

    // 0 = normal, 1 = overloaded, 2 = far over the limit.
    public int CarryLoadLevel
    {
        get
        {
            YardTuning.CarryWeightGroup tuning = YardTuning.Current.carryWeight;
            float total = TotalWeight;
            if (total > tuning.farOverLimitKg) return 2;
            if (total > tuning.carryLimitKg) return 1;
            return 0;
        }
    }

    public static float CarrySlowdown(int level)
    {
        YardTuning.CarryWeightGroup tuning = YardTuning.Current.carryWeight;
        float slowdown = level == 2 ? tuning.farOverSlowdown : level == 1 ? tuning.overloadSlowdown : 0f;
        return Mathf.Clamp01(slowdown);
    }

    static string FormatKg(float kg)
    {
        return kg.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    Text weightText;
    Text weightWarning;
    Text closedWeightWarning;

    Text MakeWeightText(string name, Transform parent, float x, float y, float width, TextAnchor anchor)
    {
        Text text = MakeText(name, parent, "", 17, anchor);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.zero;
        text.rectTransform.pivot = new Vector2(0f, 0.5f);
        text.rectTransform.anchoredPosition = new Vector2(x, y);
        text.rectTransform.sizeDelta = new Vector2(width, 24f);
        text.raycastTarget = false;
        return text;
    }

    void LateUpdate()
    {
        TickBrokenMessage();
        // Also reflects changes made directly in the tuning table or the inventory while playing.
        UpdateWeightUi();
    }

    void UpdateWeightUi()
    {
        if (weightText == null) return;
        float total = TotalWeight;
        int level = CarryLoadLevel;
        string warning = "";
        if (level == 1) warning = "Overloaded: " + FormatKg(CarrySlowdown(level) * 100f) + "% slower";
        else if (level == 2) warning = "Overloaded: " + FormatKg(CarrySlowdown(level) * 100f) + "% slower, can't run";
        Color color = level == 2 ? new Color(0.95f, 0.45f, 0.36f, 1f)
            : level == 1 ? new Color(0.96f, 0.78f, 0.35f, 1f) : Ink;

        SetText(weightText, "Weight: " + FormatKg(total) + " / " + FormatKg(YardTuning.Current.carryWeight.carryLimitKg) + " kg");
        SetText(weightWarning, warning);
        weightText.color = color;
        weightWarning.color = color;
        SetText(closedWeightWarning, warning);
        closedWeightWarning.color = color;
        bool showClosed = !open && level > 0;
        if (closedWeightWarning.gameObject.activeSelf != showClosed)
            closedWeightWarning.gameObject.SetActive(showClosed);
    }

    static void SetText(Text label, string value)
    {
        if (label.text != value) label.text = value;
    }

    // Drinks a full water skin holds.
    public static int SkinCapacity
    {
        get { return Mathf.Max(1, YardTuning.Current.consumables.waterSkinDrinks); }
    }

    static int SkinDrinks(Stack stack)
    {
        if (stack == null) return 0;
        int cap = SkinCapacity;
        if (stack.fill < 0) return cap;
        return Mathf.Min(stack.fill, cap);
    }

    static bool IsSkin(Stack stack)
    {
        return stack != null && stack.id == "skin";
    }

    // Consumes 1 drink from a water skin (preferring selected hotbar slot, then hotbar, then bag).
    public bool ConsumeWaterSkinDrink()
    {
        if (IsSkin(hot[selectedHot]) && SkinDrinks(hot[selectedHot]) > 0)
        {
            hot[selectedHot].fill = SkinDrinks(hot[selectedHot]) - 1;
            Refresh();
            return true;
        }
        for (int i = 0; i < hot.Length; i++)
        {
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) > 0)
            {
                hot[i].fill = SkinDrinks(hot[i]) - 1;
                Refresh();
                return true;
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (IsSkin(bag[i]) && SkinDrinks(bag[i]) > 0)
            {
                bag[i].fill = SkinDrinks(bag[i]) - 1;
                Refresh();
                return true;
            }
        }
        return false;
    }

    // Checks whether two item grants (e.g. harvested crops + seed) can both fit in hotbar/bag.
    public bool HasFitForTwo(string idA, int countA, string idB, int countB)
    {
        int freeSlots = 0;
        bool hasA = false;
        bool hasB = false;
        for (int i = 0; i < hot.Length; i++)
        {
            if (hot[i] == null) freeSlots++;
            else
            {
                if (hot[i].id == idA) hasA = true;
                if (hot[i].id == idB) hasB = true;
            }
        }
        for (int i = 0; i < bag.Length; i++)
        {
            if (bag[i] == null) freeSlots++;
            else
            {
                if (bag[i].id == idA) hasA = true;
                if (bag[i].id == idB) hasB = true;
            }
        }
        int needed = 0;
        if (countA > 0 && !string.IsNullOrEmpty(idA))
        {
            if (Stacks(idA)) { if (!hasA) needed++; }
            else needed += countA;
        }
        if (countB > 0 && !string.IsNullOrEmpty(idB))
        {
            if (Stacks(idB)) { if (!hasB && idB != idA) needed++; }
            else needed += countB;
        }
        return freeSlots >= needed;
    }

    // True if the pack, hotbar, or cursor holds at least one water skin.
    public bool HasWaterSkin()
    {
        if (IsSkin(hand)) return true;
        for (int i = 0; i < bag.Length; i++) if (IsSkin(bag[i])) return true;
        for (int i = 0; i < hot.Length; i++) if (IsSkin(hot[i])) return true;
        return false;
    }

    // True if the pack, hotbar, or cursor holds a water skin that is not full.
    public bool HasRefillableWaterSkin()
    {
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) return true;
        for (int i = 0; i < bag.Length; i++)
            if (IsSkin(bag[i]) && SkinDrinks(bag[i]) < SkinCapacity) return true;
        for (int i = 0; i < hot.Length; i++)
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) < SkinCapacity) return true;
        return false;
    }

    // Fills every water skin in the pack, hotbar, and on the cursor. Returns how many were not full.
    public int RefillWaterSkins()
    {
        int filled = 0;
        if (IsSkin(hand) && SkinDrinks(hand) < SkinCapacity) { hand.fill = SkinCapacity; filled++; }
        for (int i = 0; i < bag.Length; i++)
            if (IsSkin(bag[i]) && SkinDrinks(bag[i]) < SkinCapacity) { bag[i].fill = SkinCapacity; filled++; }
        for (int i = 0; i < hot.Length; i++)
            if (IsSkin(hot[i]) && SkinDrinks(hot[i]) < SkinCapacity) { hot[i].fill = SkinCapacity; filled++; }
        if (filled > 0) Refresh();
        return filled;
    }

    void PaintWater(SlotView view, Stack stack)
    {
        if (view.waterBack == null) return;
        bool skin = IsSkin(stack);
        view.waterBack.gameObject.SetActive(skin);
        if (!skin || view.waterFill == null) return;
        float frac = SkinDrinks(stack) / (float)SkinCapacity;
        view.waterFill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
        view.waterFill.offsetMin = Vector2.zero;
        view.waterFill.offsetMax = Vector2.zero;
    }

    void Refresh()
    {
        UpdateWeightUi();
        foreach (var view in views)
        {
            Paint(view, Get(view.area, view.index));
            PaintWater(view, Get(view.area, view.index));
        }
        HighlightHotbar();
        if (handRt != null) YardDurability.PaintBar(handRt, hand != null ? hand.id : null, hand != null ? hand.durability : -1);
        if (hand == null || !defs.ContainsKey(hand.id)) return;
        Def def = defs[hand.id];
        ApplyIcon(handIcon, handMark, def, hand.fill);
        handRt.sizeDelta = handIcon.sprite != null ? new Vector2(48f, 48f) : new Vector2(36f, 36f);
        handName.text = YardDurability.Describe(hand.id, def.name, hand.durability);
        if (handCount != null)
        {
            handCount.text = hand.count.ToString();
            handCount.gameObject.SetActive(hand.count > 1);
        }
    }

    void HighlightHotbar()
    {
        foreach (var view in views)
        {
            if (view.area == "hot")
                view.frame.color = FrameColor("hot", view.index, false);
        }
    }

    Color FrameColor(string area, int index, bool over)
    {
        if (area == "hot" && index == selectedHot)
            return over ? new Color(0.56f, 0.48f, 0.22f, 1f) : SlotSelected;
        return over ? SlotHover : SlotColor;
    }

    public bool PaintItem(string id, Image icon, Text mark, int fill = -1)
    {
        Def def;
        if (icon == null || !defs.TryGetValue(id, out def)) return false;
        if (mark == null) return false;
        ApplyIcon(icon, mark, def, fill);
        RectTransform rt = icon.rectTransform;
        if (def.sprite != null || IsEmptySkin(def, fill))
        {
            rt.anchorMin = new Vector2(0.08f, 0.08f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
        }
        else
        {
            rt.anchorMin = new Vector2(0.18f, 0.18f);
            rt.anchorMax = new Vector2(0.82f, 0.82f);
        }
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return true;
    }

    void Paint(SlotView view, Stack stack)
    {
        bool filled = stack != null && defs.ContainsKey(stack.id);
        YardDurability.PaintBar(view.frame.transform, filled ? stack.id : null, filled ? stack.durability : -1);
        view.icon.gameObject.SetActive(filled);
        view.count.gameObject.SetActive(filled && stack.count > 1);
        if (!filled) return;
        Def def = defs[stack.id];
        ApplyIcon(view.icon, view.mark, def, stack.fill);
        RectTransform rt = view.icon.rectTransform;
        if (def.sprite != null || IsEmptySkin(def, stack.fill))
        {
            rt.anchorMin = new Vector2(0.08f, 0.08f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
        }
        else
        {
            rt.anchorMin = new Vector2(0.18f, 0.18f);
            rt.anchorMax = new Vector2(0.82f, 0.82f);
        }
        view.count.text = stack.count.ToString();
    }

    // True when an empty water skin has its own icon. If that icon failed to load, the normal one is used.
    static bool IsEmptySkin(Def def, int fill)
    {
        return fill == 0 && def.emptySprite != null;
    }

    void ApplyIcon(Image icon, Text mark, Def def, int fill = -1)
    {
        Sprite sprite = IsEmptySkin(def, fill) ? def.emptySprite : def.sprite;
        if (sprite != null)
        {
            icon.sprite = sprite;
            icon.color = Color.white;
            icon.preserveAspect = true;
            mark.text = "";
            return;
        }
        icon.sprite = null;
        icon.color = def.color;
        icon.preserveAspect = false;
        mark.text = def.mark;
        mark.color = def.kind == "weapon" ? new Color(0.12f, 0.12f, 0.12f) : Ink;
    }

    Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        return image;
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
        text.color = Ink;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}

public class PackSlot : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler
{
    public YardPack pack;
    public string area;
    public int index;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pack == null) return;
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool pocket = area == "bag" || area == "hot";
            if (shift && pocket) pack.ShiftClick(area, index);
            else pack.Click(area, index);
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
            pack.AltClick(area, index);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (pack != null) pack.Hover(area, index, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (pack != null) pack.Hover(area, index, false);
    }
}
