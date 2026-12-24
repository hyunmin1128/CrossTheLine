using UnityEngine;

[DefaultExecutionOrder(-50)]
public sealed class StormBoatWeather : MonoBehaviour
{
    [Header("Water and Boat")]
    [SerializeField] SpriteRenderer water;
    [SerializeField] Transform boat;
    [SerializeField] Sprite[] waveFrames;
    [Tooltip("Surface offset at the middle of the boat, in artwork pixels, paired with the wave frames.")]
    [SerializeField] int[] waveHeights;
    [SerializeField, Min(1)] int framesPerCycle = 12;
    [SerializeField, Min(.01f)] float stormCyclesPerSecond = 1.15f;
    [SerializeField, Min(.01f)] float calmCyclesPerSecond = .28f;
    [SerializeField, Min(0)] int boatDriftPixels = 3;
    [SerializeField, Min(0)] int boatSurgePixels = 3;
    [SerializeField, Range(0, 1)] float initialSwell = 1;
    [SerializeField, Min(1)] float stormHeaveMultiplier = 1.65f;
    [SerializeField] Vector2 stormTempoRange = new(.6f, 1.5f);
    [SerializeField, Min(.01f)] float waterCalmSeconds = 3.2f;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;

    [Header("Camera Shake")]
    [SerializeField] Camera viewCamera;
    [SerializeField] Vector2Int cameraShakePixels = new(2, 3);
    [SerializeField, Min(0)] float stormCameraShakeMultiplier = 2f;

    [Header("Rain")]
    [SerializeField] Transform rainLayer;
    [SerializeField] Sprite[] rainSprites;
    [SerializeField, Min(0)] int rainCount = 72;
    [SerializeField] Vector2 rainArea = new(320, 180);
    [SerializeField] Vector2 rainVelocity = new(-96, -174);
    [SerializeField, Min(.01f)] float rainStopSeconds = 1.15f;
    [SerializeField, Range(0, 1)] float rainOpacity = .83f;

    struct RainDrop
    {
        public SpriteRenderer renderer;
        public Vector2 position;
        public float speed;
    }

    RainDrop[] drops;
    SpriteRenderer[] waveEdges;
    Vector3 restingBoatPosition;
    Vector3 restingCameraPosition;
    float phase;
    float weatherTime;
    float timeSinceCalm;
    bool calming;

    void Awake()
    {
        restingBoatPosition = boat.localPosition;
        if (!viewCamera) viewCamera = Camera.main;
        if (viewCamera) restingCameraPosition = viewCamera.transform.localPosition;
        BuildCameraEdges();
        var random = new System.Random(106);
        drops = new RainDrop[rainCount];
        for (int i = 0; i < drops.Length; i++)
        {
            var renderer = new GameObject("Rain Drop", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(rainLayer, false);
            renderer.sharedMaterial = water.sharedMaterial;
            renderer.sortingLayerID = water.sortingLayerID;
            renderer.sortingOrder = 70;
            renderer.sprite = rainSprites[i % rainSprites.Length];
            drops[i] = new RainDrop
            {
                renderer = renderer,
                position = new Vector2((float)random.NextDouble() * rainArea.x, (float)random.NextDouble() * rainArea.y),
                speed = Mathf.Lerp(.72f, 1.33f, (float)random.NextDouble())
            };
        }
        ApplyWeather(0);
    }

    public void Calm() => calming = true;
    public bool IsCalm => calming && timeSinceCalm >= Mathf.Max(waterCalmSeconds, rainStopSeconds);
    public int WaveFrame { get; private set; }

    void Update() => ApplyWeather(Time.deltaTime);

    void ApplyWeather(float deltaTime)
    {
        weatherTime += deltaTime;
        if (calming) timeSinceCalm += deltaTime;
        float swell = initialSwell * (1 - Mathf.SmoothStep(0, 1, timeSinceCalm / waterCalmSeconds));
        float rain = 1 - Mathf.SmoothStep(0, 1, timeSinceCalm / rainStopSeconds);
        float tempo = Mathf.Lerp(stormTempoRange.x, stormTempoRange.y, Mathf.PerlinNoise(6.75f, weatherTime * .85f));
        phase = Mathf.Repeat(phase + Mathf.Lerp(calmCyclesPerSecond, stormCyclesPerSecond * tempo, swell) * deltaTime, 1);

        int level = Mathf.RoundToInt(swell * (waveFrames.Length / framesPerCycle - 1));
        int frame = level * framesPerCycle + Mathf.FloorToInt(phase * framesPerCycle);
        WaveFrame = frame;
        Sprite wave = waveFrames[frame];
        if (water.sprite != wave)
        {
            water.sprite = wave;
            foreach (var edge in waveEdges) edge.sprite = wave;
        }
        float angle = phase * 2 * Mathf.PI;
        float drift = Mathf.Cos(angle) * boatDriftPixels + Gust(12.4f, 1.55f) * boatSurgePixels;
        float heave = (waveHeights[frame] + Gust(20.1f, 1.1f) * boatSurgePixels * swell) *
                      Mathf.Lerp(1, stormHeaveMultiplier, swell);
        boat.localPosition = restingBoatPosition + new Vector3(Mathf.Round(drift * swell), Mathf.Round(heave), 0) / pixelsPerUnit;

        if (viewCamera)
        {
            float impact = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle)), 2) * swell * stormCameraShakeMultiplier;
            float x = Mathf.Round(Gust(31.7f, 14) * cameraShakePixels.x * impact);
            float y = Mathf.Round(Gust(42.9f, 17) * cameraShakePixels.y * impact);
            viewCamera.transform.localPosition = restingCameraPosition + new Vector3(x, y, 0) / pixelsPerUnit;
        }

        for (int i = 0; i < drops.Length; i++)
        {
            ref RainDrop drop = ref drops[i];
            float brightness = Mathf.Clamp01(rain * drops.Length - i);
            drop.renderer.enabled = brightness > 0;
            if (brightness <= 0) continue;

            drop.position += rainVelocity * (drop.speed * deltaTime);
            const float padding = 15f;
            drop.position.x = Mathf.Repeat(drop.position.x + padding, rainArea.x + 2 * padding) - padding;
            drop.position.y = Mathf.Repeat(drop.position.y + padding, rainArea.y + 2 * padding) - padding;
            Vector2 offset = drop.position - rainArea * .5f;
            drop.renderer.transform.localPosition = new Vector3(Mathf.Round(offset.x), Mathf.Round(offset.y), 0) / pixelsPerUnit;
            drop.renderer.color = new Color(1, 1, 1, brightness * Mathf.Lerp(.5f, 1, rain) * rainOpacity);
        }
    }

    float Gust(float channel, float frequency) =>
        Mathf.Clamp((Mathf.PerlinNoise(channel, weatherTime * frequency) - .5f) * 3.4f, -1, 1);

    void BuildCameraEdges()
    {
        Transform backdrop = water.transform.parent;
        var edges = new GameObject("Camera Shake Edges").transform;
        edges.SetParent(backdrop, false);
        var skyObject = backdrop.Find("Sky");
        SpriteRenderer sky = skyObject ? skyObject.GetComponent<SpriteRenderer>() : null;
        float width = water.sprite.rect.width / pixelsPerUnit;
        waveEdges = new SpriteRenderer[5];
        int index = 0;

        for (int column = -1; column <= 1; column++)
        {
            bool side = column != 0;
            float x = column * width;
            if (sky)
            {
                if (side) CopyEdge(sky, edges, "Sky Side", x, 0, true, false);
                float top = 2 * sky.sprite.rect.height / pixelsPerUnit;
                CopyEdge(sky, edges, "Sky Top", x, top, side, true);
            }
            if (side) waveEdges[index++] = CopyEdge(water, edges, "Water Side", x, 0, true, false);
            waveEdges[index++] = CopyEdge(water, edges, "Water Bottom", x, 0, side, true);
        }
    }

    static SpriteRenderer CopyEdge(SpriteRenderer source, Transform parent, string name, float x, float y, bool flipX, bool flipY)
    {
        var edge = new GameObject(name).AddComponent<SpriteRenderer>();
        edge.transform.SetParent(parent, false);
        edge.transform.localPosition = source.transform.localPosition + new Vector3(x, y, 0);
        edge.transform.localScale = source.transform.localScale;
        edge.sprite = source.sprite;
        edge.sharedMaterial = source.sharedMaterial;
        edge.color = source.color;
        edge.sortingLayerID = source.sortingLayerID;
        edge.sortingOrder = source.sortingOrder;
        edge.flipX = source.flipX ^ flipX;
        edge.flipY = source.flipY ^ flipY;
        return edge;
    }

    void OnDisable()
    {
        if (viewCamera) viewCamera.transform.localPosition = restingCameraPosition;
    }
}
