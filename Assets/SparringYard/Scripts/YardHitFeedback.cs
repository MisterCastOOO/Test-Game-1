using UnityEngine;

// Hit pause and placeholder hit particles.
// When an enemy, animal, tree or rock is hit, time briefly freezes and a few placeholder
// squares burst from the hit. Tuning is in YardTuning > Hit Feedback.
public class YardHitFeedback : MonoBehaviour
{
    static YardHitFeedback current;
    float pauseLeft;
    bool pausing;
    float previousScale = 1f;

    public static YardTuning.HitFeedbackGroup T
    {
        get
        {
            if (YardTuning.Current.hitFeedback == null) YardTuning.Current.hitFeedback = new YardTuning.HitFeedbackGroup();
            return YardTuning.Current.hitFeedback;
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
        if (FindObjectOfType<YardHitFeedback>() != null) return;
        current = new GameObject("YardHitFeedback").AddComponent<YardHitFeedback>();
    }

    // kind: enemy, tree, rock
    public static void OnHit(Vector3 position, string kind)
    {
        if (!T.enabled) return;
        if (current == null) current = FindObjectOfType<YardHitFeedback>();
        if (current == null) return;
        current.Burst(position, kind);
        current.Pause();
    }

    void Pause()
    {
        if (YardPauseMenu.IsOpen || Time.timeScale <= 0f) return;
        if (!pausing)
        {
            previousScale = Time.timeScale;
            pausing = true;
        }
        pauseLeft = Mathf.Max(0f, T.pauseSeconds);
        Time.timeScale = Mathf.Clamp(T.pauseTimeScale, 0f, 1f);
    }

    void Update()
    {
        if (!pausing) return;
        if (YardPauseMenu.IsOpen)
        {
            // The pause menu owns time while it is open.
            pausing = false;
            return;
        }
        pauseLeft -= Time.unscaledDeltaTime;
        if (pauseLeft <= 0f)
        {
            Time.timeScale = previousScale;
            pausing = false;
        }
    }

    void OnDestroy()
    {
        if (pausing && !YardPauseMenu.IsOpen) Time.timeScale = previousScale;
        if (current == this) current = null;
    }

    static Sprite square;
    void Burst(Vector3 position, string kind)
    {
        Color color = kind == "tree" ? T.treeColor : kind == "rock" ? T.rockColor : T.enemyColor;
        if (square == null)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            square = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        }
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        int count = Mathf.Clamp(T.particleCount, 0, 24);
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("HitParticle");
            go.transform.position = position;
            float size = tile * Mathf.Max(0.02f, T.particleSizeTiles) * Random.Range(0.7f, 1.3f);
            go.transform.localScale = new Vector3(size, size, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = color;
            sr.sortingOrder = 7800;
            var p = go.AddComponent<YardHitParticle>();
            float angle = Random.Range(0f, Mathf.PI * 2f);
            p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * tile * Mathf.Max(0f, T.particleSpeedTiles);
            p.life = Mathf.Max(0.05f, T.particleSeconds);
        }
    }
}

public class YardHitParticle : MonoBehaviour
{
    public Vector2 velocity;
    public float life = 0.3f;
    float age;
    SpriteRenderer sr;
    Color start;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) start = sr.color;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        transform.position += (Vector3)(velocity * dt);
        velocity *= Mathf.Clamp01(1f - dt * 4f);
        if (sr != null) sr.color = new Color(start.r, start.g, start.b, start.a * Mathf.Clamp01(1f - age / life));
        if (age >= life) Destroy(gameObject);
    }
}
