using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// White tile outline under the cursor while a placeable item is selected.
public class YardGhost : MonoBehaviour
{
    SpriteRenderer box;
    static Sprite border;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardGhost>() != null) return;
        if (YardSave.InMenu()) return;
        new GameObject("YardGhost").AddComponent<YardGhost>();
    }

    void Awake()
    {
        if (border == null) border = MakeBorder();
        box = gameObject.AddComponent<SpriteRenderer>();
        box.sprite = border;
        box.sortingOrder = 9000;
        box.enabled = false;
    }

    void LateUpdate()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool placingCamp = false;
        bool placingBuild = false;
        if (pack != null)
        {
            string id = pack.Holding ? pack.HeldId : pack.SelectedItemId();
            placingCamp = id == "camp";
            placingBuild = YardBuild.IsBuildItem(id) || id == "workbench" || id == "chest";
        }
        bool show = (placingCamp || placingBuild || YardCamp.IsMoving) && !overUi && !YardAct.IsOpen;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker != null && !walker.Alive) show = false;
        box.enabled = show;
        if (!show) return;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        transform.position = new Vector3(at.x, at.y, 0f);
        transform.localScale = new Vector3(tile, tile, 1f);
        bool valid;
        if (placingBuild)
        {
            valid = YardBuild.CanPlaceAt(walker, at);
        }
        else
        {
            valid = walker == null || Vector2.Distance(walker.Feet(), at) <= tile * YardTuning.Current.fire.placementRangeTiles;
            if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) valid = false;
        }
        box.color = valid ? Color.white : new Color(1f, 0.4f, 0.4f, 0.85f);
    }

    static Sprite MakeBorder()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[n * n];
        Color line = new Color(1f, 1f, 1f, 0.95f);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                bool edge = x < 2 || y < 2 || x >= n - 2 || y >= n - 2;
                pixels[y * n + x] = edge ? line : new Color(1f, 1f, 1f, 0f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 64f);
    }
}
