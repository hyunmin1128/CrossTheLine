using UnityEngine;

[DefaultExecutionOrder(10010)]
public sealed class WildernessSkyCycle : MonoBehaviour
{
    [SerializeField] Camera viewCamera;
    [SerializeField] SpriteRenderer nightSky;
    [SerializeField] SpriteRenderer cloudsAndMountains;
    [SerializeField] SpriteRenderer sun;
    [SerializeField] SpriteRenderer moon;
    [SerializeField] SpriteRenderer[] terrain = System.Array.Empty<SpriteRenderer>();
    [SerializeField] Color nightTerrainTint = new Color32(196, 190, 212, 255);
    [SerializeField, Min(1)] int skyChanges = 3;
    [SerializeField, Min(0)] int intermediateColors = 10;
    [SerializeField, Range(.05f, .5f)] float transitionHalfWidth = .34f;
    [SerializeField, Range(0, 1)] float arcHorizon = .55f;
    [SerializeField, Range(0, .5f)] float arcHeight = .36f;
    [SerializeField, Min(1)] int pixelsPerUnit = 16;

    float progress;
    float phaseProgress;
    bool active;
    Color[] daylightTerrainColors;

    void Awake()
    {
        daylightTerrainColors = new Color[terrain.Length];
        for (int i = 0; i < terrain.Length; i++)
            if (terrain[i]) daylightTerrainColors[i] = terrain[i].color;
        ResetView();
    }

    public void SetProgress(float distanceProgress)
    {
        if (active && distanceProgress <= progress) return;
        active = true;
        progress = Mathf.Clamp01(distanceProgress);

        phaseProgress = progress * (skyChanges + 1);
        int phase = Mathf.Min(Mathf.FloorToInt(phaseProgress), skyChanges);
        int change = Mathf.RoundToInt(phaseProgress);
        bool isNight = phase % 2 == 1;
        float darkness = isNight ? 1 : 0;

        if (change > 0 && change <= skyChanges)
        {
            float blend = Mathf.InverseLerp(change - transitionHalfWidth, change + transitionHalfWidth, phaseProgress);
            int colorSteps = intermediateColors + 1;
            blend = Mathf.Round(Mathf.SmoothStep(0, 1, blend) * colorSteps) / colorSteps;
            darkness = change % 2 == 1 ? blend : 1 - blend;
        }

        nightSky.color = new Color(1, 1, 1, darkness);
        nightSky.enabled = darkness > 0;
        TintTerrain(darkness);
        cloudsAndMountains.enabled = true;
        sun.enabled = !isNight;
        moon.enabled = isNight;
    }

    void LateUpdate()
    {
        if (!active) return;

        int phase = Mathf.Min(Mathf.FloorToInt(phaseProgress), skyChanges);
        float angle = (phaseProgress - phase) * Mathf.PI;
        float x = .5f + .58f * Mathf.Cos(angle);
        float y = arcHorizon + arcHeight * Mathf.Sin(angle);
        SpriteRenderer body = phase % 2 == 0 ? sun : moon;
        var viewport = new Vector3(x, y, body.transform.position.z - viewCamera.transform.position.z);
        Vector3 center = viewCamera.ViewportToWorldPoint(viewport);
        center.x = Mathf.Round(center.x * pixelsPerUnit) / pixelsPerUnit;
        center.y = Mathf.Round(center.y * pixelsPerUnit) / pixelsPerUnit;
        body.transform.position = center - body.transform.TransformVector(body.sprite.bounds.center);
    }

    public void ResetView()
    {
        active = false;
        progress = 0;
        nightSky.enabled = cloudsAndMountains.enabled = sun.enabled = moon.enabled = false;
        if (daylightTerrainColors != null) TintTerrain(0);
    }

    void TintTerrain(float darkness)
    {
        Color tint = Color.Lerp(Color.white, nightTerrainTint, darkness);
        tint.a = 1;
        for (int i = 0; i < terrain.Length; i++)
            if (terrain[i]) terrain[i].color = daylightTerrainColors[i] * tint;
    }
}
