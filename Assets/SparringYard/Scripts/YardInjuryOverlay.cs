using UnityEngine;
using UnityEngine.UI;

// Screen overlays for body-part injuries.
// Canvas order 50 is above the weather overlay (25) and below the clock, HUD and inventory.
[DefaultExecutionOrder(600)]
public class YardInjuryOverlay : MonoBehaviour
{
    public const string Folder = "WorldCozy/Effects/";
    const float NativeWidth = 480f;
    const float NativeHeight = 270f;

    static readonly int[] PulseFrames = { 0, 1, 2, 1, 0, 1, 0 };
    static readonly int[] PulseMilliseconds = { 420, 80, 150, 110, 100, 150, 590 };

    class Layer
    {
        public Image image;
        public float visibility;
        public bool target;
    }

    Layer redMild, redSevere, headMild, headSevere;
    Sprite[] redMildFrames, redSevereFrames, starFrames, severeStarFrames;
    Sprite ghostMaskMild, ghostMaskSevere;
    GameObject canvasGo;
    SpriteRenderer stars;
    TopDownWalker player;
    Camera ghostCamera;
    RenderTexture sceneTexture;
    RawImage ghostImage;
    Material ghostMaterial;
    float pulseTime;
    float starTime;
    float ghostVisibility;
    float starVisibility;
    bool wasActive;
    bool wasHead;

    static readonly YardTuning.InjuryOverlayGroup fallback = new YardTuning.InjuryOverlayGroup();
    static YardTuning.InjuryOverlayGroup Tuning
    {
        get
        {
            return YardTuning.Current != null && YardTuning.Current.injuryOverlay != null
                ? YardTuning.Current.injuryOverlay : fallback;
        }
    }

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
        starFrames = LoadStars("mild");
        severeStarFrames = LoadStars("severe");
        ghostMaskMild = Load("head_ghost_mask_mild");
        ghostMaskSevere = Load("head_ghost_mask_severe");

        // Sibling order: world stars are below this canvas; ghost, then head vignette.
        var ghostGo = new GameObject("HeadGhost", typeof(RectTransform));
        ghostGo.transform.SetParent(canvasGo.transform, false);
        ghostImage = ghostGo.AddComponent<RawImage>();
        ghostImage.raycastTarget = false;
        RectTransform rt = ghostImage.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);

        Shader shader = CanRenderGhost() ? Resources.Load<Shader>("HeadInjuryGhost") : null;
        if (shader != null && shader.isSupported)
        {
            ghostMaterial = new Material(shader);
            ghostImage.material = ghostMaterial;
        }
        ghostGo.SetActive(false);

        redMild = MakeLayer("RedMild", First(redMildFrames));
        redSevere = MakeLayer("RedSevere", First(redSevereFrames));
        headMild = MakeLayer("HeadVignetteMild", Load("head_vignette_mild"));
        headSevere = MakeLayer("HeadVignetteSevere", Load("head_vignette_severe"));
    }

    static Sprite Load(string name)
    {
        Sprite s = Resources.Load<Sprite>(Folder + name);
        if (s != null && s.texture != null) s.texture.filterMode = FilterMode.Point;
        return s;
    }

    static Sprite[] LoadRed(string state)
    {
        string prefix = "injury_pulse_C_" + state + "_";
        return new[] { Load(prefix + "01_rest"), Load(prefix + "02_medium"), Load(prefix + "03_peak") };
    }

    static Sprite[] LoadStars(string state)
    {
        var frames = new Sprite[8];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Load("head_daze_stars_" + state + "_0" + (i + 1));
        return frames;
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
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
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

    public static int PulseFrame(float seconds)
    {
        float ms = Mathf.Repeat(seconds, 1.6f) * 1000f;
        int end = 0;
        for (int i = 0; i < PulseFrames.Length; i++)
        {
            end += PulseMilliseconds[i];
            if (ms < end) return PulseFrames[i];
        }
        return 0;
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

        Sprite selectedMask = critical ? ghostMaskSevere : ghostMaskMild;
        bool headArt = critical
            ? Has(headSevere) || ghostMaskSevere != null || First(severeStarFrames) != null
            : Has(headMild) || ghostMaskMild != null || First(starFrames) != null;
        bool head = active && wounds.HasInjury(YardWounds.BodyPart.Head) && headArt;

        float dt = Time.unscaledDeltaTime;
        if (active && !wasActive) pulseTime = 0f;
        else pulseTime = Mathf.Repeat(pulseTime + dt, 1.6f);
        if (head && !wasHead) starTime = 0f;
        else starTime = Mathf.Repeat(starTime + dt, 0.8f);
        wasActive = active;
        wasHead = head;

        redMild.target = active && !head && !critical;
        redSevere.target = active && !head && critical;
        headMild.target = head && !critical;
        headSevere.target = head && critical;
        SetRedFrame(redMild, redMildFrames);
        SetRedFrame(redSevere, redSevereFrames);

        float scale = ScreenScale(Screen.width, Screen.height);
        float w = NativeWidth * scale;
        float h = NativeHeight * scale;
        float left = Mathf.Round((Screen.width - w) * 0.5f);
        float bottom = Mathf.Round((Screen.height - h) * 0.5f);
        var pos = new Vector2(left + w * 0.5f - Screen.width * 0.5f,
                              bottom + h * 0.5f - Screen.height * 0.5f);
        float fade = Mathf.Max(0.01f, t.fadeSeconds);

        Draw(redMild, Mathf.Clamp01(t.mildIntensity), dt, fade, scale, pos);
        Draw(redSevere, Mathf.Clamp01(t.severeIntensity), dt, fade, scale, pos);
        Draw(headMild, Mathf.Clamp01(t.headMildIntensity), dt, fade, scale, pos);
        Draw(headSevere, Mathf.Clamp01(t.headSevereIntensity), dt, fade, scale, pos);
        DrawGhost(head, critical, selectedMask, dt, fade, scale, left, bottom);
        DrawStars(head, critical);
    }

    void SetRedFrame(Layer layer, Sprite[] frames)
    {
        Sprite frame = frames[PulseFrame(pulseTime)];
        if (frame == null) frame = First(frames);
        if (frame != null) layer.image.sprite = frame;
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

    bool lastGhostSevere;

    // Offscreen rendering is unavailable without a graphics device and can crash headless runs.
    static bool CanRenderGhost()
    {
        return !Application.isBatchMode &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
    }

    void DrawGhost(bool head, bool critical, Sprite mask, float dt, float fade, float scale, float left, float bottom)
    {
        if (!CanRenderGhost())
        {
            ghostVisibility = 0f;
            if (ghostCamera != null || sceneTexture != null) ReleaseGhost();
            return;
        }
        Camera source = Camera.main;
        int width = Screen.width;
        int height = Screen.height;
        bool available = ghostMaterial != null && source != null && source.enabled && width > 0 && height > 0;
        bool target = head && available && mask != null;
        ghostVisibility = available
            ? Mathf.MoveTowards(ghostVisibility, target ? 1f : 0f, dt / fade)
            : 0f;
        if (ghostVisibility <= 0f)
        {
            ReleaseGhost();
            return;
        }

        if (head) lastGhostSevere = critical;
        Sprite activeMask = lastGhostSevere ? ghostMaskSevere : ghostMaskMild;
        if (activeMask == null)
        {
            ReleaseGhost();
            return;
        }

        if (sceneTexture != null && (sceneTexture.width != width || sceneTexture.height != height))
            ReleaseGhost();
        if (ghostCamera == null)
        {
            var go = new GameObject("HeadInjuryGhostCamera");
            go.transform.SetParent(transform, false);
            go.tag = "Untagged";
            ghostCamera = go.AddComponent<Camera>();
            ghostCamera.enabled = false;
        }
        if (sceneTexture == null)
        {
            sceneTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            sceneTexture.name = "HeadInjuryScene";
            sceneTexture.filterMode = FilterMode.Point;
            sceneTexture.wrapMode = TextureWrapMode.Clamp;
            sceneTexture.useMipMap = false;
            sceneTexture.autoGenerateMips = false;
            sceneTexture.Create();
        }

        ghostCamera.CopyFrom(source);
        ghostCamera.transform.position = source.transform.position;
        ghostCamera.transform.rotation = source.transform.rotation;
        ghostCamera.targetTexture = sceneTexture;
        ghostCamera.depth = source.depth - 1f;
        ghostCamera.enabled = true;

        ghostImage.texture = sceneTexture;
        ghostImage.color = new Color(1f, 1f, 1f,
            Mathf.Clamp01(Tuning.ghostIntensity) * ghostVisibility);
        ghostMaterial.SetTexture("_MaskTex", activeMask.texture);
        // Shifts are in the 480x270 overlay's pixels. Unity's UV origin is bottom-left.
        float dx = lastGhostSevere ? 2f : 1f;
        float dy = lastGhostSevere ? 1f : 0f;
        ghostMaterial.SetVector("_Shift", new Vector4(dx * scale / width, -dy * scale / height, 0f, 0f));
        float overlayW = NativeWidth * scale;
        float overlayH = NativeHeight * scale;
        ghostMaterial.SetVector("_MaskMapping", new Vector4(
            width / overlayW, height / overlayH, -left / overlayW, -bottom / overlayH));
        ghostMaterial.SetVector("_SceneTexel", new Vector4(1f / width, 1f / height, 0f, 0f));
        if (!ghostImage.gameObject.activeSelf) ghostImage.gameObject.SetActive(true);
    }

    void ReleaseGhost()
    {
        if (ghostImage != null)
        {
            ghostImage.gameObject.SetActive(false);
            ghostImage.texture = null;
        }
        if (ghostCamera != null)
        {
            ghostCamera.enabled = false;
            ghostCamera.targetTexture = null;
        }
        if (sceneTexture != null)
        {
            sceneTexture.Release();
            Destroy(sceneTexture);
            sceneTexture = null;
        }
    }

    void DrawStars(bool head, bool critical)
    {
        Sprite[] frames = critical ? severeStarFrames : starFrames;
        int index = Mathf.FloorToInt(starTime / 0.1f) % frames.Length;
        Sprite star = frames[index] != null ? frames[index] : First(frames);

        starVisibility = Mathf.MoveTowards(starVisibility, head && star != null ? 1f : 0f,
            Time.unscaledDeltaTime / Mathf.Max(0.01f, Tuning.fadeSeconds));
        if (player == null || !player.Alive || YardSave.InMenu()) starVisibility = 0f;
        if (starVisibility <= 0f || star == null)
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

        SpriteRenderer source = player.VisibleBodyRenderer;
        Vector3 feet = Vector3.zero;
        // The art assumes a bottom-center player pivot. This player's root is at the
        // body's center; the drawn sprite is offset down to the feet.
        if (source != null) feet = player.transform.InverseTransformPoint(source.transform.position);
        // Measured idle tops: bare head 27-28 px, helmet 28-29 px above the feet.
        // West uses the flipped east sprites. Four pixels raise the stars in every direction,
        // and the helmet adds one more because its top is generally one pixel higher.
        YardTuning.InjuryOverlayGroup t = Tuning;
        float starY = t.starsHeight;
        if (player.WearingHelmet) starY += t.starsHelmetExtraHeight;
        string spriteName = source != null && source.sprite != null ? source.sprite.name : "";
        if (spriteName.Contains("north")) starY += t.starsNorthOffset;
        else if (spriteName.Contains("south")) starY += t.starsSouthOffset;
        else if (spriteName.Contains("west") || (spriteName.Contains("east") && source.flipX)) starY += t.starsWestOffset;
        else if (spriteName.Contains("east")) starY += t.starsEastOffset;
        stars.transform.localPosition = feet + new Vector3(0f, starY, 0f);
        stars.transform.localRotation = Quaternion.identity;
        stars.transform.localScale = Vector3.one;

        if (source != null)
        {
            int highest = source.sortingOrder + 1;
            SpriteRenderer[] renderers = player.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer r in renderers)
            {
                if (r == stars || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.sortingLayerID == source.sortingLayerID && r.sortingOrder > highest)
                    highest = r.sortingOrder;
            }
            stars.sortingLayerID = source.sortingLayerID;
            stars.sortingOrder = highest + 1;
            stars.sharedMaterial = source.sharedMaterial;
        }
        stars.sprite = star;
        stars.color = new Color(1f, 1f, 1f, starVisibility);
        stars.enabled = true;
    }

    void OnDisable()
    {
        if (stars != null) stars.enabled = false;
        starVisibility = 0f;
        ghostVisibility = 0f;
        wasActive = false;
        wasHead = false;
        if (canvasGo != null)
        {
            Hide(redMild); Hide(redSevere); Hide(headMild); Hide(headSevere);
            ReleaseGhost();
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
        ReleaseGhost();
        if (stars != null) Destroy(stars.gameObject);
        if (ghostCamera != null) Destroy(ghostCamera.gameObject);
        if (ghostMaterial != null) Destroy(ghostMaterial);
    }
}
