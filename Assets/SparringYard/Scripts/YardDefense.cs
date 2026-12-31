using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

// Blocking, dodging, and the single decision made when the right mouse button is pressed.
// Every script reads the same decision, so the result does not depend on execution order.
public class YardDefense : MonoBehaviour
{
    public enum RightAction { None, World, ObjectMenu, Block, CtrlBlock, Ui, CancelMove, Menu }

    // Optional bushes from card/bush-picking offer a right-click menu through this method.
    static readonly MethodInfo bushUnderCursor = typeof(YardBush).GetMethod(
        "UnderCursor", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
    static readonly List<Func<bool>> extraObjects = new List<Func<bool>>();
    static YardDefense current;

    TopDownWalker walker;
    YardPack pack;
    YardChest chest;
    RightAction action;
    int decidedFrame = -1;
    bool unfocused;
    bool usingShield;
    Vector2 facing = Vector2.down;

    float dodgeTime;
    float cooldown;
    Vector2 dodgeDirection;
    bool rollStopped;

    public bool Blocking { get; private set; }
    public bool Dodging { get; private set; }
    public bool RollStopped { get { return rollStopped; } }
    public Vector2 DodgeDirection { get { return dodgeDirection; } }
    public Vector2 Facing { get { return facing; } }
    public bool PreventsAttack { get { return Blocking || Dodging; } }

    static YardTuning.DefenseGroup Tuning { get { return YardTuning.Current.defense; } }

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
        current = this;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    // Other objects with a right-click menu register a test for whether the cursor is over one.
    public static void RegisterObjectMenu(Func<bool> isUnderCursor)
    {
        if (isUnderCursor != null && !extraObjects.Contains(isUnderCursor))
            extraObjects.Add(isUnderCursor);
    }

    static bool ObjectUnderCursor()
    {
        if (YardCamp.UnderCursor() != null) return true;
        if (bushUnderCursor != null)
        {
            object bush = bushUnderCursor.Invoke(null, null);
            if (bush is UnityEngine.Object && (UnityEngine.Object)bush != null) return true;
        }
        foreach (Func<bool> test in extraObjects)
            if (test()) return true;
        return false;
    }

    static YardDefense Find()
    {
        if (current == null)
        {
            TopDownWalker player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
            if (player != null) current = player.EnsureDefense();
        }
        return current;
    }

    public static RightAction RightClick
    {
        get
        {
            YardDefense d = Find();
            if (d == null) return RightAction.None;
            d.Refresh();
            return d.action;
        }
    }

    // True when this right-click press must not open an object's options.
    public static bool SuppressesMenus
    {
        get
        {
            RightAction a = RightClick;
            return a == RightAction.Block || a == RightAction.CtrlBlock;
        }
    }

    public static bool CancelsMove
    {
        get
        {
            YardDefense d = Find();
            if (d == null) return Input.GetMouseButtonDown(1);
            d.Refresh();
            return d.action == RightAction.CancelMove;
        }
    }

    YardPack Pack
    {
        get
        {
            if (pack == null) pack = UnityEngine.Object.FindObjectOfType<YardPack>();
            return pack;
        }
    }

    bool SceneMenusOpen()
    {
        if (Pack != null && Pack.IsOpen) return true;
        if (chest == null) chest = UnityEngine.Object.FindObjectOfType<YardChest>();
        if (chest != null && chest.IsOpen) return true;
        return YardCamp.Opened() != null;
    }

    public bool AnyMenuOpen()
    {
        return YardAct.IsOpen || SceneMenusOpen();
    }

    // True for a selected melee weapon or a selected shield. A carried shield improves
    // the block of a selected melee weapon.
    bool AvailableDefense(out bool shield)
    {
        shield = false;
        YardPack p = Pack;
        if (p == null) return false;
        string selected = p.SelectedItemId();
        if (string.IsNullOrEmpty(selected)) return false;
        if (selected == "shield")
        {
            shield = true;
            return true;
        }
        if (p.Kind(selected) != "weapon") return false;
        shield = p.Count("shield") > 0;
        return true;
    }

    public void Refresh()
    {
        if (walker == null) walker = GetComponent<TopDownWalker>();
        if (walker == null) return;

        if (decidedFrame != Time.frameCount)
        {
            decidedFrame = Time.frameCount;
            if (Input.GetMouseButtonDown(1)) Decide();
            else if (!Input.GetMouseButton(1))
            {
                action = RightAction.None;
                ReleaseBlock();
            }
        }

        if (!walker.Alive)
        {
            ReleaseBlock();
            EndDodge();
            return;
        }

        if (Blocking)
        {
            bool shield;
            if (unfocused || AnyMenuOpen() || YardCamp.IsMoving || !AvailableDefense(out shield))
                ReleaseBlock();
            else
            {
                usingShield = shield;
                facing = MouseDirection();
            }
        }
    }

    void Decide()
    {
        ReleaseBlock();
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        // Cancelling a campfire move and using the interface keep their existing behavior.
        if (YardCamp.IsMoving)
        {
            action = RightAction.CancelMove;
            return;
        }
        if (overUi)
        {
            action = RightAction.Ui;
            return;
        }
        if (SceneMenusOpen())
        {
            action = RightAction.Menu;
            return;
        }

        if (ctrl)
        {
            action = RightAction.CtrlBlock;
            // Ctrl dismisses a small object menu without opening another one.
            if (YardAct.IsOpen) YardAct.Hide();
        }
        else
        {
            if (AnyMenuOpen())
            {
                action = RightAction.Menu;
                return;
            }
            if (ObjectUnderCursor())
            {
                action = RightAction.ObjectMenu;
                return;
            }
            bool available;
            if (!AvailableDefense(out available))
            {
                action = RightAction.World;
                return;
            }
            action = RightAction.Block;
        }

        bool shield;
        if (!walker.Alive || unfocused || !AvailableDefense(out shield)) return;
        Blocking = true;
        usingShield = shield;
        facing = MouseDirection();
        walker.CancelAttack();
    }

    public void ReleaseBlock()
    {
        Blocking = false;
        usingShield = false;
    }

    void OnApplicationFocus(bool focused)
    {
        unfocused = !focused;
        if (!focused) ReleaseBlock();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) ReleaseBlock();
    }

    void OnDisable()
    {
        ReleaseBlock();
        EndDodge();
    }

    Vector2 MouseDirection()
    {
        Camera cam = Camera.main;
        if (cam == null) return walker.AimDirection();
        Vector2 to = (Vector2)cam.ScreenToWorldPoint(Input.mousePosition) - (Vector2)transform.position;
        if (to.sqrMagnitude < Tuning.directionDeadZone) return walker.AimDirection();
        return to.normalized;
    }

    // Returns the combat damage that remains. Wounds should use this remaining damage.
    public int ResolveCombat(int amount, Vector2 attackerPosition)
    {
        Refresh();
        if (Dodging && dodgeTime < Tuning.dodgeSafeSeconds) return 0;
        if (!Blocking || Dodging) return amount;

        Vector2 to = attackerPosition - (Vector2)transform.position;
        if (to.sqrMagnitude >= Tuning.directionDeadZone)
        {
            float angle = Mathf.Atan2(to.y, to.x) - Mathf.Atan2(facing.y, facing.x);
            float difference = Mathf.Abs(Mathf.Atan2(Mathf.Sin(angle), Mathf.Cos(angle))) / Mathf.Deg2Rad;
            if (difference > Tuning.blockArcDegrees * 0.5f) return amount;
        }

        float cost = usingShield ? Tuning.shieldBlockCost : Tuning.weaponBlockCost;
        float reduction = usingShield ? Tuning.shieldDamageReduction : Tuning.weaponDamageReduction;
        if (walker.Stamina == null || !walker.Stamina.TryBlock(cost))
        {
            if (walker.Stamina != null) walker.Stamina.BreakBlock();
            ReleaseBlock();
            return amount;
        }
        return Mathf.Clamp(Mathf.RoundToInt(amount * (1f - Mathf.Clamp01(reduction))), 0, Mathf.Max(0, amount));
    }

    public bool TryDodge(Vector2 movement)
    {
        Refresh();
        if (!walker.Alive || unfocused || Dodging || cooldown > 0f || AnyMenuOpen()) return false;
        if (walker.Stamina == null || !walker.Stamina.TryDodge(Tuning.dodgeCost)) return false;

        if (movement.sqrMagnitude > Tuning.movementInputThreshold) dodgeDirection = movement.normalized;
        else dodgeDirection = MouseDirection();
        Dodging = true;
        dodgeTime = 0f;
        rollStopped = false;
        walker.CancelAttack();
        return true;
    }

    public void StopRoll()
    {
        rollStopped = true;
    }

    void EndDodge()
    {
        if (!Dodging) return;
        Dodging = false;
        cooldown = Mathf.Max(0f, Tuning.dodgeCooldownSeconds);
    }

    // Advances the roll and its cooldown. Returns the distance to travel this frame, in tiles.
    public float Advance(float dt)
    {
        if (dt <= 0f) return 0f;
        if (!Dodging)
        {
            cooldown = Mathf.Max(0f, cooldown - dt);
            return 0f;
        }
        if (!walker.Alive || SceneMenusOpen() || YardAct.IsOpen)
        {
            EndDodge();
            return 0f;
        }

        float duration = Mathf.Max(0.001f, Tuning.dodgeSeconds);
        float used = Mathf.Min(dt, Mathf.Max(0f, duration - dodgeTime));
        dodgeTime += used;
        if (dodgeTime >= duration)
        {
            EndDodge();
            cooldown = Mathf.Max(0f, cooldown - (dt - used));
        }
        if (rollStopped) return 0f;
        return Mathf.Max(0f, Tuning.dodgeTiles) * used / duration;
    }

}
