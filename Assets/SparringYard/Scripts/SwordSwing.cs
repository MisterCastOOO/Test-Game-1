using System.Collections.Generic;
using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public float range = 1.2f;
    public int damage = 20;

    // The punch lasts 0.48s. Damage lands when the fist is extended, not on the click.
    // Read from the tuning table (combat.hitContactSeconds).
    // Hit time now comes from the weapon snapshotted at the start of the swing (YardWeaponStats.hitContactSeconds).

    TopDownWalker walker;
    YardPack cachedPack;
    bool hitThis;
    float swingStart = -1f;
    float tile = 1f;
    readonly List<YardChunks.LoadedChunk> nearbyChunks = new List<YardChunks.LoadedChunk>(4);

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
        damage = YardTuning.Current.combat.swingDamage;
    }

    void Start()
    {
        tile = YardFit.TileWorld();
        range = tile * 1.5f;
    }

    public void Cancel()
    {
        swingStart = -1f;
        hitThis = false;
    }

    void Update()
    {
        if (walker == null) return;
        if (Application.isPlaying && walker.EnsureDefense() != null)
        {
            YardDefense defense = walker.Defense;
            defense.Refresh();
            if (defense.PreventsAttack) return;
        }

        if (!walker.Attacking)
        {
            swingStart = -1f;
            hitThis = false;
            return;
        }

        // The weapon was snapshotted when the swing started, so switching hotbar
        // slots mid-swing cannot mix stats.
        YardWeaponStats stats = walker.SwingStats;
        if (swingStart < 0f) swingStart = Time.time;
        if (hitThis || Time.time - swingStart < stats.hitContactSeconds / walker.AttackSpeed) return;

        hitThis = true;
        // A bow shot is fired by YardBow at the release time. No melee hit.
        if (stats.type == YardWeaponType.Bow) return;
        Vector2 aim = YardMind.ApplyAimDeviation(walker.AimDirection());
        if (walker.BareHandSwing)
        {
            // Bare hands can still break bushes, but do not punch or strike combat targets.
            HitBush(aim);
            return;
        }
        int hitDamage;
        if (stats.IsWeaponSkill)
        {
            hitDamage = YardWeaponSkills.DamageWithSkill(stats);
        }
        else
        {
            float combat = YardSkills.Multiplier(YardSkill.Combat);
            hitDamage = combat == 1f ? stats.damage : Mathf.RoundToInt(stats.damage * combat);
        }
        if (YardWounds.Current != null)
        {
            float dmgMul = YardWounds.Current.AttackDamageMultiplier();
            if (dmgMul < 0.999f) hitDamage = Mathf.Max(1, Mathf.RoundToInt(hitDamage * dmgMul));
        }
        bool anyCombatHit;
        bool livingHit = Strike(aim, stats, hitDamage, out anyCombatHit);
        if (stats.IsWeaponSkill)
        {
            // Weapon XP only for a hit on a living enemy or animal, once per swing.
            if (livingHit) YardWeaponSkills.AwardHit(stats.type);
        }
        else if (anyCombatHit)
        {
            // Punches (and non-weapon-skill hits) keep the general Combat skill.
            YardSkills.Gain(YardSkill.Combat);
        }
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        YardPack pack = cachedPack;
        string used = pack != null ? pack.ActiveWeaponId() : null;
        if (livingHit) YardClean.OnCombatHit();
        bool chopped = ChopTree(aim);
        if (chopped) YardClean.OnChopTree();
        HitBush(aim);
        bool mined = HitBoulder(aim);
        if (mined) YardClean.OnHitBoulder();
        if (pack != null && (chopped || mined)) pack.WearSelectedTool(used);
    }

    // Classify the swing before it starts so its stamina cost is charged only once.
    public bool IsGatheringSwing()
    {
        Vector2 aim = walker != null ? walker.AimDirection() : Vector2.down;
        YardTree tree = FindTree(aim);
        if (tree != null) return true;
        return FindBoulder(aim) != null;
    }

    bool ChopTree(Vector2 aim)
    {
        YardTree best = FindTree(aim);
        return best != null && best.Chop();
    }

    // Returns true if a living enemy or animal was hit.
    bool Strike(Vector2 aim, YardWeaponStats stats, int hitDamage, out bool anyCombatHit)
    {
        bool living = false;
        anyCombatHit = false;
        Vector2 from = (Vector2)transform.position;
        Collider2D[] hits;
        if (stats.thrust)
            hits = Physics2D.OverlapCircleAll(from, tile * (stats.spearReachTiles + 1f));
        else
            hits = Physics2D.OverlapCircleAll(from + aim * (tile * stats.hitAheadTiles), tile * stats.hitRadiusTiles);
        var seenDummy = new System.Collections.Generic.List<PracticeDummy>();
        var seenBone = new System.Collections.Generic.List<SkeletonEnemy>();
        var seenAnimals = new System.Collections.Generic.List<YardAnimal>();
        var seenActor = new System.Collections.Generic.List<YardActor>();
        foreach (var hit in hits)
        {
            if (hit == null) continue;
            if (stats.thrust && !InThrust(hit, from, aim, stats)) continue;
            var dummy = hit.GetComponent<PracticeDummy>();
            if (dummy != null && !seenDummy.Contains(dummy))
            {
                seenDummy.Add(dummy);
                dummy.Hit(hitDamage);
                anyCombatHit = true;
            }
            var bone = hit.GetComponent<SkeletonEnemy>();
            if (bone != null && !seenBone.Contains(bone))
            {
                seenBone.Add(bone);
                if (bone.Alive) { living = true; anyCombatHit = true; }
                bone.Hit(hitDamage);
            }
            var animal = hit.GetComponent<YardAnimal>();
            if (animal != null && animal.Alive && !seenAnimals.Contains(animal))
            {
                seenAnimals.Add(animal);
                living = true;
                anyCombatHit = true;
                int killXp = animal.KillXp;
                if (animal.Hit(hitDamage))
                {
                    // Credit the weapon that started this swing.
                    if (stats.IsWeaponSkill) YardWeaponSkills.AwardKill(stats.type, killXp);
                    else YardSkills.AddXp(YardSkill.Combat, killXp);
                }
            }
            // Debug enemies and anything else that uses the reusable behaviors.
            var actor = hit.GetComponent<YardActor>();
            if (actor != null && !seenActor.Contains(actor))
            {
                seenActor.Add(actor);
                if (actor.Alive) { living = true; anyCombatHit = true; }
                actor.Hit(hitDamage);
            }
        }
        return living;
    }

    // Narrow thrust: from the player out to spearReachTiles ahead, spearHalfWidthTiles to each side.
    // The target counts if its body circle comes within the thrust's half-width of that line.
    bool InThrust(Collider2D col, Vector2 from, Vector2 aim, YardWeaponStats stats)
    {
        float reach = tile * stats.spearReachTiles;
        float half = tile * stats.spearHalfWidthTiles;
        Vector2 side = new Vector2(-aim.y, aim.x);
        // Use the target's actual collider position, as the other weapons do.
        // A point derived from the sprite lies below the collider and makes side thrusts miss.
        Vector2 c = col.transform.position;
        float body = tile * 0.35f;
        CircleCollider2D circle = col as CircleCollider2D;
        if (circle != null) body = circle.radius * Mathf.Abs(col.transform.lossyScale.x);
        float along = Vector2.Dot(c - from, aim);
        float off = Mathf.Abs(Vector2.Dot(c - from, side));
        if (along < -body || along > reach + body) return false;
        // Past the tip or behind the player, measure to that end of the thrust.
        float over = along < 0f ? -along : along > reach ? along - reach : 0f;
        float gapSide = Mathf.Max(0f, off - half);
        return over * over + gapSide * gapSide <= body * body;
    }

    // True when the selected axe is aimed at a tree it can chop, using the same
    // search as ChopTree. Such a swing keeps the baseline gathering timing.
    public bool AxeTreeAhead()
    {
        if (walker == null) return false;
        if (tile <= 0f) tile = YardFit.TileWorld();
        return FindTree(walker.AimDirection()) != null;
    }


    YardTree FindTree(Vector2 aim)
    {
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        // Empty hands punch. Only the axe, selected on the hotbar, cuts a tree.
        if (cachedPack == null) return null;
        string held = cachedPack.ActiveWeaponId();
        if (held != "axe" && held != "crudeAxe") return null;
        YardTree best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 3f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardTree> list = nearbyChunks[c].trees;
                for (int i = 0; i < list.Count; i++)
                    ConsiderTree(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardTree tree in Object.FindObjectsOfType<YardTree>())
                ConsiderTree(tree, from, aim, ref best, ref bestD);
        }
        return best;
    }

    void ConsiderTree(YardTree tree, Vector2 from, Vector2 aim, ref YardTree best, ref float bestD)
    {
        if (tree == null) return;
        SpriteRenderer sr = tree.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        if (tree.Down)
        {
            Bounds box = tree.FallenBody();
            Vector2 point = new Vector2(
                Mathf.Clamp(from.x, box.min.x, box.max.x),
                Mathf.Clamp(from.y, box.min.y, box.max.y));
            float gap = Vector2.Distance(from, point);
            if (gap > tile * 1.2f) return;
            if (gap > 0.05f && Vector2.Dot((point - from).normalized, aim) < 0.05f) return;
            if (gap < bestD)
            {
                bestD = gap;
                best = tree;
            }
            return;
        }
        // The pivot sits on the ground. Aim from the feet so the south side connects.
        Vector2 trunk = new Vector2(sr.bounds.center.x, sr.bounds.min.y + tile * 0.2f);
        Vector2 to = trunk - from;
        float d = to.magnitude;
        if (d > bestD || d < 0.01f) return;
        if (Vector2.Dot(to.normalized, aim) < 0.05f) return;
        bestD = d;
        best = tree;
    }

    public bool HasBushAhead()
    {
        if (walker == null) return false;
        if (tile <= 0f) tile = YardFit.TileWorld();
        YardBush bush = FindBush(YardMind.ApplyAimDeviation(walker.AimDirection()));
        return bush != null && !bush.IsBroken;
    }

    void HitBush(Vector2 aim)
    {
        YardBush best = FindBush(aim);
        if (best != null) best.Hit();
    }

    YardBush FindBush(Vector2 aim)
    {
        YardBush best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 2.5f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardBush> list = nearbyChunks[c].bushes;
                for (int i = 0; i < list.Count; i++)
                    ConsiderBush(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardBush bush in Object.FindObjectsOfType<YardBush>())
                ConsiderBush(bush, from, aim, ref best, ref bestD);
        }
        return best;
    }

    void ConsiderBush(YardBush bush, Vector2 from, Vector2 aim, ref YardBush best, ref float bestD)
    {
        if (bush == null) return;
        SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Bounds bb = YardCozyArt.VisibleBounds(sr);
        Vector2 at = new Vector2(bb.center.x, bb.min.y + bb.size.y * 0.25f);
        Vector2 to = at - from;
        float d = to.magnitude;
        if (d > bestD || d < 0.01f) return;
        if (Vector2.Dot(to.normalized, aim) < 0.05f) return;
        bestD = d;
        best = bush;
    }

    bool HitBoulder(Vector2 aim)
    {
        YardBoulder best = FindBoulder(aim);
        return best != null && best.Hit();
    }

    YardBoulder FindBoulder(Vector2 aim)
    {
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        if (cachedPack == null) return null;
        string held = cachedPack.ActiveWeaponId();
        if (held != "pick" && held != "crudePick") return null;
        YardBoulder best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 2.5f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardBoulder> list = nearbyChunks[c].boulders;
                for (int i = 0; i < list.Count; i++)
                    ConsiderBoulder(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardBoulder rock in Object.FindObjectsOfType<YardBoulder>())
                ConsiderBoulder(rock, from, aim, ref best, ref bestD);
        }
        return best;
    }

    void ConsiderBoulder(YardBoulder rock, Vector2 from, Vector2 aim, ref YardBoulder best, ref float bestD)
    {
        if (rock == null) return;
        SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Bounds rb = YardCozyArt.VisibleBounds(sr);
        Vector2 at = new Vector2(rb.center.x, rb.min.y + rb.size.y * 0.25f);
        Vector2 to = at - from;
        float d = Mathf.Max(0f, to.magnitude - (YardCozyArt.Enabled ? rb.extents.x * 0.5f : 0f));
        if (d > bestD || (d < 0.01f && to.magnitude > bestD)) return;
        if (to.magnitude > 0.01f && Vector2.Dot(to.normalized, aim) < 0.05f && d > 0.05f) return;
        bestD = d;
        best = rock;
    }
}
