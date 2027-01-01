using UnityEngine;
using UnityEngine.UI;

// Screen overlays for body-part injuries, plus optional head-injury art.
// Canvas order 50 is above the weather overlay (25) and below the clock, HUD and inventory.
[DefaultExecutionOrder(600)]
public class YardInjuryOverlay : MonoBehaviour
{
    public const string Folder = "WorldCozy/HealthUI/Overlays/";
    const float NativeWidth = 480f;
    const float NativeHeight = 270f;

    class Layer
    {
        public Image image;
        public float visibility;
        public bool target;
    }

    Layer redMild, redSevere, headMild, headSevere, ghostMild, ghostSevere;
    Sprite[] redMildFrames, redSevereFrames;
    readonly Sprite[] starFrames = new Sprite[3];
    readonly Sprite[] severeStarFrames = new Sprite[3];
    GameObject canvasGo;
    SpriteRenderer stars;
    TopDownWalker player;
    float time;
    bool headMildArt, headSevereArt, anyStars;

    static YardTuning.InjuryOverlayGroup Tuning
    {
        get
        {
            return YardTuning.Current != null && YardTuning.Current.injuryOverlay != null
                ? YardTuning.Current.injuryOverlay : fallback;
        }
    }
    static readonly YardTuning.InjuryOverlayGroup fallback = new YardTuning.InjuryOverlayGroup();

    void Start()
    {
        canvasGo = new GameObject("InjuryOverlayCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        // No GraphicRaycaster: the overlay must never intercept input.

        redMildFrames = LoadRed("mild");
        redSevereFrames = LoadRed("severe");
        redMild = MakeLayer("RedMild", Peak(redMildFrames));
        redSevere = MakeLayer("RedSevere", Peak(redSevereFrames));
        ghostMild = MakeLayer("HeadGhostMild", Load("head_d_mild_ghost_overlay"));
        ghostSevere = MakeLayer("HeadGhostSevere", Load("head_d_severe_ghost_overlay"));
        headMild = MakeLayer("HeadVignetteMild", Load("head_a_mild_vignette"));
        headSevere = MakeLayer("HeadVignetteSevere", Load("head_a_severe_vignette"));

        for (int i = 0; i < 3; i++)
        {
            starFrames[i] = Load("head_star_mild_0" + (i + 1));
            severeStarFrames[i] = Load("head_star_severe_0" + (i + 1));
        }
        headMildArt = Has(headMild) || Has(ghostMild) || First(starFrames) != null;
        headSevereArt = Has(headSevere) || Has(ghostSevere) || First(severeStarFrames) != null;
        anyStars = First(starFrames) != null || First(severeStarFrames) != null;
    }

    static Sprite Load(string name)
    {
        Sprite s = Resources.Load<Sprite>(Folder + name);
        if (s != null && s.texture != null) s.texture.filterMode = FilterMode.Point;
        return s;
    }

    static Sprite[] LoadRed(string state)
    {
        string prefix = "C_" + state + "_pulse_";
        return new[] { Load(prefix + "01_rest"), Load(prefix + "02_medium"), Load(prefix + "03_peak") };
    }

    static Sprite First(Sprite[] frames)
    {
        for (int i = 0; i < frames.Length; i++)
            if (frames[i] != null) return frames[i];
        return null;
    }

    static bool Has(Layer layer) { return layer != null && layer.image.sprite != null; }

    Layer MakeLayer(string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasGo.transform, false);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.type = Image.Type.Simple;
        RectTransform rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        go.SetActive(false);
        return new Layer { image = image };
    }

    // Exact integer scaling when every screen pixel is covered by that scale.
    // Otherwise cover the screen with the smallest uniform scale and keep point filtering.
    public static float ScreenScale(int width, int height)
    {
        float cover = Mathf.Max(width / NativeWidth, height / NativeHeight);
        float whole = Mathf.Round(cover);
        if (whole >= 1f && Mathf.Abs(cover - whole) < 0.0001f) return whole;
        return Mathf.Max(0.0001f, cover);
    }

    void LateUpdate()
    {
        if (canvasGo == null) return;
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        YardTuning.InjuryOverlayGroup t = Tuning;
        YardWounds wounds = YardWounds.Current;
        bool active = player != null && player.Alive && wounds != null && wounds.Any && !YardSave.InMenu();
        bool critical = false;
        if (active)
        {
            for (int i = 0; i < YardWounds.PartCount; i++)
                if (wounds.ConditionOf((YardWounds.BodyPart)i) == YardWounds.PartCondition.Critical)
                    critical = true;
        }

        bool head = active && wounds.HasInjury(YardWounds.BodyPart.Head) && (critical ? headSevereArt : headMildArt);
        bool mildHead = head && !critical;
        bool severeHead = head && critical;
        redMild.target = active && !head && !critical;
        redSevere.target = active && !head && critical;
        headMild.target = ghostMild.target = mildHead;
        headSevere.target = ghostSevere.target = severeHead;

        float dt = Time.unscaledDeltaTime;
        time += dt;
        float cycle = Mathf.Max(0.1f, t.pulseSeconds);
        float wave = 0.5f - 0.5f * Mathf.Cos(time * 2f * Mathf.PI / cycle);
        float high = Mathf.Clamp01(t.pulseMaxAlpha);
        float low = Mathf.Min(high, Mathf.Clamp01(t.pulseMinAlpha));
        float pulse = Mathf.Lerp(low, high, wave);

        float scale = ScreenScale(Screen.width, Screen.height);
        float w = NativeWidth * scale;
        float h = NativeHeight * scale;
        Vector2 pos = new Vector2(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f));
        float fade = Mathf.Max(0.01f, t.fadeSeconds);

        Draw(redMild, Mathf.Clamp01(t.mildIntensity), dt, fade, scale, pos);
        Draw(redSevere, Mathf.Clamp01(t.severeIntensity), dt, fade, scale, pos);
        Draw(headMild, Mathf.Clamp01(t.headMildIntensity) * pulse, dt, fade, scale, pos);
        Draw(headSevere, Mathf.Clamp01(t.headSevereIntensity) * pulse, dt, fade, scale, pos);
        Draw(ghostMild, Mathf.Clamp01(t.ghostIntensity) * pulse, dt, fade, scale, pos);
        Draw(ghostSevere, Mathf.Clamp01(t.ghostIntensity) * pulse, dt, fade, scale, pos);

        // Pulse the opacity of the peak overlay.
        ApplyRedPulse(redMild, pulse);
        ApplyRedPulse(redSevere, pulse);
        DrawStars(head, critical);
    }

    static Sprite Peak(Sprite[] frames)
    {
        for (int i = frames.Length - 1; i >= 0; i--)
            if (frames[i] != null) return frames[i];
        return null;
    }

    static void Draw(Layer layer, float alpha, float dt, float fade, float scale, Vector2 pos)
    {
        Sprite sprite = layer.image.sprite;
        float target = layer.target && sprite != null ? 1f : 0f;
        layer.visibility = Mathf.MoveTowards(layer.visibility, target, dt / fade);
        bool show = layer.visibility > 0f && sprite != null;
        if (layer.image.gameObject.activeSelf != show) layer.image.gameObject.SetActive(show);
        if (!show) return;
        layer.image.rectTransform.sizeDelta = new Vector2(NativeWidth * scale, NativeHeight * scale);
        layer.image.rectTransform.anchoredPosition = pos;
        layer.image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha) * layer.visibility);
    }

    static void ApplyRedPulse(Layer layer, float pulse)
    {
        Color c = layer.image.color;
        c.a *= pulse;
        layer.image.color = c;
    }

    void DrawStars(bool head, bool critical)
    {
        if (!anyStars) return;
        Sprite[] frames = critical ? severeStarFrames : starFrames;
        Sprite star = null;
        float fps = Mathf.Max(0.1f, Tuning.starFramesPerSecond);
        int index = Mathf.FloorToInt(time * fps) % frames.Length;
        star = frames[index] != null ? frames[index] : First(frames);

        float visibility = starVisibility;
        visibility = Mathf.MoveTowards(visibility, head && star != null ? 1f : 0f,
            Time.unscaledDeltaTime / Mathf.Max(0.01f, Tuning.fadeSeconds));
        starVisibility = visibility;

        if (player == null || !player.Alive || YardSave.InMenu())
        {
            starVisibility = 0f;
            visibility = 0f;
        }
        if (visibility <= 0f)
        {
            if (stars != null) stars.enabled = false;
            return;
        }
        if (stars == null || stars.transform.parent != player.transform)
        {
            if (stars != null) Destroy(stars.gameObject);
            var go = new GameObject("HeadInjuryStars");
            go.transform.SetParent(player.transform, false);
            stars = go.AddComponent<SpriteRenderer>();
        }
        if (star != null) lastStar = star;
        if (lastStar == null)
        {
            stars.enabled = false;
            return;
        }

        SpriteRenderer source = player.VisibleBodyRenderer;
        Vector3 center = player.transform.position;
        float height = 1f;
        if (source != null)
        {
            Bounds b = source.bounds;
            center = new Vector3(b.center.x, b.max.y - b.size.y * 0.18f, player.transform.position.z);
            height = Mathf.Max(0.01f, b.size.y);
            stars.sortingLayerID = source.sortingLayerID;
            stars.sortingOrder = source.sortingOrder + 3;
            stars.sharedMaterial = source.sharedMaterial;
        }
        float angle = time * Tuning.starOrbitRadiansPerSecond;
        float rx = Mathf.Min(0.45f, height * 0.22f);
        float ry = rx * 0.35f;
        stars.transform.position = center + new Vector3(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry, 0f);
        stars.transform.rotation = Quaternion.identity;
        Vector3 lossy = player.transform.lossyScale;
        stars.transform.localScale = new Vector3(
            1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.y)), 1f);
        stars.sprite = lastStar;
        stars.color = new Color(1f, 1f, 1f, visibility);
        stars.enabled = true;
    }

    float starVisibility;
    Sprite lastStar;

    void OnDisable()
    {
        if (stars != null) stars.enabled = false;
        starVisibility = 0f;
        if (canvasGo != null)
        {
            Hide(redMild); Hide(redSevere); Hide(headMild); Hide(headSevere); Hide(ghostMild); Hide(ghostSevere);
        }
    }

    static void Hide(Layer layer)
    {
        if (layer == null) return;
        layer.visibility = 0f;
        layer.image.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (stars != null) Destroy(stars.gameObject);
    }
}
