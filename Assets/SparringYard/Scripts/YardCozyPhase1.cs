using UnityEngine;

// Phase 1 cozy art wiring: camp, workbench, chest, camp pieces, animals, wolf,
// rain, world drops, remaining item icons, and wound icons.
public static partial class YardCozyArt
{
    public static string FourDir(Vector2 dir, out bool flipX)
    {
        flipX = false;
        if (dir.sqrMagnitude < 0.0001f) return "south";
        if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x) * 1.15f)
            return dir.y > 0f ? "north" : "south";
        flipX = dir.x < 0f;
        return "east";
    }

    public static Sprite Phase1Icon(string id)
    {
        string name = null;
        if (id == "bandage") name = "bandage";
        else if (id == "splint") name = "splint";
        else if (id == "bow") name = "bow";
        else if (id == "arrow") name = "arrows";
        else if (id == "leather") name = "leather";
        else if (id == "wheatSeed") name = "wheat_seed";
        else if (id == "turnipSeed") name = "turnip_seed";
        else if (id == "wheat") name = "wheat";
        else if (id == "turnip") name = "turnip";
        else if (id == "bread") name = "bread";
        else if (id == "heartyMeal") name = "hearty_meal";
        else if (id == "tonic") name = "health_potion";
        else if (id == "axe") name = "axe";
        else if (id == "pick") name = "pickaxe";
        else if (id == "hoe") name = "hoe";
        else if (id == "dagger") name = "dagger";
        else if (id == "spear") name = "spear";
        else if (id == "sword") name = "sword";
        else if (id == "mace") name = "mace";
        else if (id == "shield") name = "shield";
        else if (id == "leatherCap") name = "leather_cap";
        else if (id == "leatherArmor") name = "leather_armor";
        else if (id == "leatherPants") name = "leather_pants";
        else if (id == "leatherBoots") name = "leather_boots";
        else if (id == "leatherGloves") name = "leather_gloves";
        else if (id == "mail") name = "mail";
        else if (id == "bookBow") name = "book_bow";
        else if (id == "bookHeartyMeal") name = "book_hearty_meal";
        else if (id == "bookLeatherArmor") name = "book_leather_armor";
        if (name != null) return Load("Items/" + name + "_icon");

        if (id == "camp") return Load("Camp/campfire_fresh");
        if (id == "workbench" || id == "campBench") return Load("Camp/workbench");
        if (id == "chest" || id == "campChest") return Load("Camp/chest_closed");
        if (id == "campWall") return Load("Camp/camp_wall_h");
        if (id == "campDoor") return Load("Camp/camp_door_closed");
        if (id == "campBed") return Load("Camp/camp_bed");
        return null;
    }

    public static Sprite WoundIcon(int index)
    {
        if (!Enabled) return null;
        if (index == 0) return Load("WoundUI/wound_cut");
        if (index == 1) return Load("WoundUI/wound_bruise");
        if (index == 2) return Load("WoundUI/wound_fracture");
        return null;
    }

    public static Sprite RainFrame(int frame)
    {
        if (!Enabled) return null;
        int f = ((frame % 4) + 4) % 4 + 1;
        return Load("Weather/rain_0" + f);
    }

    public static void AttachAnimal(GameObject visualGo, YardAnimal animal)
    {
        if (visualGo == null || animal == null) return;
        YardCozyAnimal c = visualGo.GetComponent<YardCozyAnimal>();
        if (c == null) c = visualGo.AddComponent<YardCozyAnimal>();
        c.animal = animal;
    }

    public static void AttachWolf(GameObject go, YardActor actor)
    {
        if (go == null || actor == null) return;
        YardCozyWolf c = go.GetComponent<YardCozyWolf>();
        if (c == null) c = go.AddComponent<YardCozyWolf>();
        c.actor = actor;
    }
}

public class YardCozyAnimal : MonoBehaviour
{
    public YardAnimal animal;
    SpriteRenderer source;
    SpriteRenderer visual;

    void Awake()
    {
        source = GetComponent<SpriteRenderer>();
    }

    void LateUpdate()
    {
        if (source == null || animal == null) return;
        if (!YardCozyArt.Enabled)
        {
            if (!source.enabled) source.enabled = true;
            if (visual != null && visual.enabled) visual.enabled = false;
            return;
        }
        bool flip;
        string dir = YardCozyArt.FourDir(animal.FacingDir, out flip);
        string species = animal.IsDeerKind ? "deer" : "rabbit";
        string path;
        if (animal.IsDead)
            path = "Animals/" + species + "_" + dir + "_dead_01";
        else if (animal.IsMoving)
        {
            int frame = Mathf.FloorToInt(Time.time * (animal.IsFleeing ? 10f : 6f)) % 4 + 1;
            path = "Animals/" + species + "_" + dir + "_run_0" + frame;
        }
        else
        {
            int frame = Mathf.FloorToInt(Time.time * 2.5f) % 2 + 1;
            path = "Animals/" + species + "_" + dir + "_idle_0" + frame;
        }
        Sprite sprite = YardCozyArt.Load(path);
        if (sprite == null)
        {
            if (!source.enabled) source.enabled = true;
            if (visual != null && visual.enabled) visual.enabled = false;
            return;
        }
        if (visual == null)
        {
            var go = new GameObject("CozyVisual");
            go.transform.SetParent(transform, false);
            visual = go.AddComponent<SpriteRenderer>();
        }
        source.enabled = false;
        visual.enabled = true;
        if (visual.sprite != sprite) visual.sprite = sprite;
        visual.flipX = flip;
        visual.color = source.color;
        visual.sortingLayerID = source.sortingLayerID;
        visual.sortingOrder = source.sortingOrder;
        float sx = Mathf.Abs(transform.lossyScale.x) > 0.0001f ? 1f / transform.lossyScale.x : 1f;
        float sy = Mathf.Abs(transform.lossyScale.y) > 0.0001f ? 1f / transform.lossyScale.y : 1f;
        visual.transform.localScale = new Vector3(sx, sy, 1f);
        visual.transform.localPosition = Vector3.zero;
    }
}

public class YardCozyWolf : MonoBehaviour
{
    public YardActor actor;
    SpriteRenderer source;
    SpriteRenderer visual;

    void Awake()
    {
        source = GetComponent<SpriteRenderer>();
    }

    void LateUpdate()
    {
        if (source == null || actor == null) return;
        if (!YardCozyArt.Enabled)
        {
            if (!source.enabled) source.enabled = true;
            if (visual != null && visual.enabled) visual.enabled = false;
            return;
        }
        bool flip;
        string dir = YardCozyArt.FourDir(actor.FacingDir, out flip);
        string path;
        if (!actor.Alive)
            path = "Animals/wolf_" + dir + "_dead_01";
        else if (actor.AttackVisualTime > 0f)
        {
            int frame = Mathf.Clamp(Mathf.FloorToInt((1f - actor.AttackVisualTime / 0.35f) * 4f), 0, 3) + 1;
            path = "Animals/wolf_" + dir + "_attack_0" + frame;
        }
        else if (actor.IsMoving)
        {
            int frame = Mathf.FloorToInt(Time.time * 8f) % 4 + 1;
            path = "Animals/wolf_" + dir + "_run_0" + frame;
        }
        else
        {
            int frame = Mathf.FloorToInt(Time.time * 2.5f) % 2 + 1;
            path = "Animals/wolf_" + dir + "_idle_0" + frame;
        }
        Sprite sprite = YardCozyArt.Load(path);
        if (sprite == null)
        {
            if (!source.enabled) source.enabled = true;
            if (visual != null && visual.enabled) visual.enabled = false;
            return;
        }
        if (visual == null)
        {
            var go = new GameObject("CozyVisual");
            go.transform.SetParent(transform, false);
            visual = go.AddComponent<SpriteRenderer>();
        }
        source.enabled = false;
        visual.enabled = true;
        if (visual.sprite != sprite) visual.sprite = sprite;
        visual.flipX = flip;
        visual.color = actor.IsHitFlashing ? new Color(1f, 0.72f, 0.65f, 1f) : Color.white;
        visual.sortingLayerID = source.sortingLayerID;
        visual.sortingOrder = source.sortingOrder;
        float sx = Mathf.Abs(transform.lossyScale.x) > 0.0001f ? 1f / transform.lossyScale.x : 1f;
        float sy = Mathf.Abs(transform.lossyScale.y) > 0.0001f ? 1f / transform.lossyScale.y : 1f;
        visual.transform.localScale = new Vector3(sx, sy, 1f);
        visual.transform.localPosition = new Vector3(0f, -0.5f * sy, 0f);
    }
}
