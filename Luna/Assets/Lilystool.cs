using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-300)]
public class LilyStool : MonoBehaviour
{
    public Transform teapotSpawnPoint;

    [Header("Lilypad Gate")]
    [SerializeField] private Collider2D lilypadTrigger;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private string feetTag = "PlayerFeet";
    [SerializeField] private bool playerOnLilypad;
    public bool PlayerOnLilypad => playerOnLilypad;

    [Header("Auto Teapot Settings")]
    [SerializeField] private GameObject teapotPrefab;
    [Min(0f)] [SerializeField] private float spawnDelay = 2f;
    [Header("Teacup Gate")]
    [SerializeField] private string teacupTag = "Teacup";
    [SerializeField] private bool retryWhileBlocked = true;
    [Min(0f)] [SerializeField] private float retryDelay = 1f;
    [Min(0f)] [SerializeField] private float postBrewSpawnBlockTime = 0.75f;

    [Header("Dewdrop")]
    [SerializeField] private Transform waterDrop;
    [SerializeField] private SpriteRenderer mainWaterSpriteRenderer;
    [Min(0f)] [SerializeField] private float autoInteractDelay = 1.5f;
    [Min(0f)] [SerializeField] private float cooldownDuration = 5f;
    [Min(0f)] [SerializeField] private float fadeOutDuration = 0.15f;
    [Min(0f)] [SerializeField] private float scaleOutDuration = 0.15f;
    [Min(0f)] [SerializeField] private float fadeInDuration = 0.5f;
    [Min(0f)] [SerializeField] private float scaleInDuration = 0.75f;

    [Header("Candle")]
    public GameObject candleRoot;
    [Min(0f)] public float lightDelay = 0.35f;
    [Min(0f)] public float candleFadeOutDuration = 0.5f;
    [Tooltip("Optional flame flicker behaviour. Paused only during fade-out so it cannot overwrite alpha.")]
    [SerializeField] private Behaviour flameFlicker;

    [Header("Book")]
    [SerializeField] private OpenBookTrigger openBookTrigger;

    [Header("Lilypad Visuals")]
    [SerializeField] private SpriteRenderer[] lilypadRenderers;
    [SerializeField] private Color inactiveColor = Color.gray;
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private bool preserveOriginalAlpha = true;
    [SerializeField] private List<Pulsate> assignedPulsates = new List<Pulsate>();
    [SerializeField] private string particleTag = "LotusParticle";
    [SerializeField] private bool useTagFallback = false;
    [SerializeField] private float activeScaleMultiplier = 1.35f;
    [SerializeField] private float activeSpeedMultiplier = 1.3f;

    [Header("Audio")]
    [SerializeField] private AudioClip teapotPlaceSFX;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip lilypadStepSFX;
    [SerializeField] private AudioSource lilypadAudioSource;
    [Header("Debug")]
    [SerializeField] private bool debugLogs;

    private GameObject currentTeapot;
    public GameObject CurrentTeapot => currentTeapot;
    private TeapotReceiver currentReceiver;
    private Coroutine spawnRoutine, dewRoutine, candleRoutine;
    private float lastTeapotDestroyedTime = -999f;
    private float dewTimer;
    private bool dewBusy, bookAvailable;
    private bool candleLit;
    private SpriteRenderer[] candleRenderers = new SpriteRenderer[0];
    private float[] candleOriginalAlphas = new float[0];
    private bool flickerWasEnabled;
    private bool flickerPaused;
    private bool hadTeapot;
    private bool initialized;
    private Vector3 dewScale;
    private float dewAlpha = 1f;
    private float[] originalPadAlphas;
    private readonly List<Pulsate> allPulsates = new List<Pulsate>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private ContactFilter2D filter;
    public bool IsCandleLit => candleLit;

    private void Awake()
    {
        if (teapotSpawnPoint == null) teapotSpawnPoint = transform.Find("TeapotSpawnPoint");
        if (lilypadTrigger == null)
        {
            Transform gate = transform.Find("Lotus/TriggerLilypad");
            if (gate != null) lilypadTrigger = gate.GetComponent<Collider2D>();
        }
        if (lilypadTrigger != null) lilypadTrigger.isTrigger = true;
        else Debug.LogWarning("[LilyStool] Assign TriggerLilypad collider.", this);
        filter = new ContactFilter2D();
        filter.useTriggers = true;
        filter.useLayerMask = false;
        filter.useDepth = false;
        if (waterDrop == null) waterDrop = transform.Find("WaterDrop");
        if (waterDrop != null)
        {
            dewScale = waterDrop.localScale;
            if (mainWaterSpriteRenderer == null) mainWaterSpriteRenderer = waterDrop.GetComponent<SpriteRenderer>();
            if (mainWaterSpriteRenderer == null) mainWaterSpriteRenderer = waterDrop.GetComponentInChildren<SpriteRenderer>(true);
        }
        if (mainWaterSpriteRenderer != null)
        {
            dewAlpha = mainWaterSpriteRenderer.color.a > 0f ? mainWaterSpriteRenderer.color.a : 1f;
            SetDewVisual(1f, 1f);
        }
        if (candleRoot == null)
        {
            Transform candle = transform.Find("MoonlightCandle");
            if (candle != null) candleRoot = candle.gameObject;
        }
        if (candleRoot != null)
        {
            candleRenderers = candleRoot.GetComponentsInChildren<SpriteRenderer>(true);
            candleOriginalAlphas = new float[candleRenderers.Length];
            for (int i = 0; i < candleRenderers.Length; i++)
                candleOriginalAlphas[i] = candleRenderers[i].color.a;
        }
        if (openBookTrigger == null) openBookTrigger = GetComponentInChildren<OpenBookTrigger>(true);
        if (lilypadRenderers == null || lilypadRenderers.Length == 0)
        {
            var found = new List<SpriteRenderer>();
            Transform lotus = transform.Find("Lotus");
            if (lotus != null)
                foreach (Transform child in lotus)
                    if (child.name == "lilypadvisuals") found.AddRange(child.GetComponentsInChildren<SpriteRenderer>(true));
            lilypadRenderers = found.ToArray();
        }
        originalPadAlphas = new float[lilypadRenderers.Length];
        for (int i = 0; i < lilypadRenderers.Length; i++)
            originalPadAlphas[i] = lilypadRenderers[i] != null ? lilypadRenderers[i].color.a : 1f;
        RefreshPulsates();
        ApplyPulsates(false);
        playerOnLilypad = false;
        ApplyPadVisuals();
        HideCandle();
        initialized = true;
    }

    private void Start() { CloseBook(); }

    private void Update()
    {
        RefreshPlayerPresence();
        if (hadTeapot && currentTeapot == null) NotifyTeapotDestroyed();
        UpdateDew();
        RefreshBook();
    }

    private void LateUpdate() { ApplyPadVisuals(); }

    private void RefreshPlayerPresence()
    {
        if (lilypadTrigger == null || !lilypadTrigger.enabled || !lilypadTrigger.gameObject.activeInHierarchy)
        {
            SetPlayerOnLilypad(false);
            return;
        }
        overlaps.Clear();
        lilypadTrigger.OverlapCollider(filter, overlaps);
        bool inside = false;
        foreach (Collider2D hit in overlaps)
        {
            if (hit == null || !hit.enabled || !hit.gameObject.activeInHierarchy) continue;
            if (hit.tag == playerTag || hit.tag == feetTag) { inside = true; break; }
        }
        SetPlayerOnLilypad(inside);
    }

    public void SetPlayerOnLilypad(bool value)
    {
        if (playerOnLilypad == value) return;
        playerOnLilypad = value;
        if (debugLogs) Debug.Log($"[LilyStool] {name} occupied = {value}");
        if (value)
        {
            PlaySound(lilypadStepSFX, lilypadAudioSource != null ? lilypadAudioSource : audioSource, transform.position);
            RefreshPulsates();
            StartTeapotTimer();
        }
        else
        {
            StopTeapotTimer();
            dewTimer = 0f;
            CloseBook();
        }
        ApplyPadVisuals();
        ApplyPulsates(value);
    }

    private void StartTeapotTimer()
    {
        StopTeapotTimer();
        if (isActiveAndEnabled && currentTeapot == null) spawnRoutine = StartCoroutine(SpawnAfterDelay());
    }

    private void StopTeapotTimer()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = null;
    }

    private IEnumerator SpawnAfterDelay()
    {
        yield return new WaitForSeconds(spawnDelay);
        while (playerOnLilypad && currentTeapot == null)
        {
            if (Time.time - lastTeapotDestroyedTime < postBrewSpawnBlockTime)
            { yield return null; continue; }
            if (TeaStateManager.PlayerHasTeacup || GameObject.FindGameObjectWithTag(teacupTag) != null)
            {
                if (!retryWhileBlocked) break;
                yield return new WaitForSeconds(retryDelay);
                continue;
            }
            SpawnTeapot();
            break;
        }
        spawnRoutine = null;
    }

    private void SpawnTeapot()
    {
        if (currentTeapot != null) return;
        if (teapotPrefab == null || teapotSpawnPoint == null)
        { Debug.LogWarning("[LilyStool] Missing teapot prefab or spawn point.", this); return; }
        currentTeapot = Instantiate(teapotPrefab, teapotSpawnPoint.position, Quaternion.identity);
        currentReceiver = currentTeapot.GetComponentInChildren<TeapotReceiver>(true);
        if (currentReceiver != null) currentReceiver.SetOwningLilystool(this);
        else Debug.LogWarning("[LilyStool] TeapotReceiver not found.", this);
        hadTeapot = true;
        NotifyTeapotSpawned();
        PlaySound(teapotPlaceSFX, audioSource, teapotSpawnPoint.position);
    }

    public void NotifyTeapotDestroyed()
    {
        if (!hadTeapot && currentTeapot == null) return;
        lastTeapotDestroyedTime = Time.time;
        hadTeapot = false;
        currentTeapot = null;
        currentReceiver = null;
        dewTimer = 0f;
        CloseBook();
        NotifyTeapotGoneAfterBrewing();
        // Preserve one teapot per visit; re-entering starts the next spawn timer.
    }

    public void DestroyCurrentTeapot()
    {
        if (currentTeapot != null) Destroy(currentTeapot);
        NotifyTeapotDestroyed();
    }

    private void UpdateDew()
    {
        bool eligible = playerOnLilypad && !dewBusy && currentReceiver != null &&
            !currentReceiver.HasWater && mainWaterSpriteRenderer != null &&
            mainWaterSpriteRenderer.enabled && mainWaterSpriteRenderer.color.a > 0.01f;
        if (!eligible)
        {
            dewTimer = 0f;
            return;
        }
        dewTimer += Time.deltaTime;
        if (dewTimer < autoInteractDelay) return;
        dewTimer = 0f;
        currentReceiver.ReceiveWater();
        dewBusy = true;
        dewRoutine = StartCoroutine(RechargeDew());
    }

    private IEnumerator RechargeDew()
    {
        float elapsed = 0f;
        float total = Mathf.Max(fadeOutDuration, scaleOutDuration);
        while (elapsed < total)
        {
            elapsed += Time.deltaTime;
            SetDewVisual(1f - Progress(elapsed, fadeOutDuration), 1f - Progress(elapsed, scaleOutDuration));
            yield return null;
        }
        SetDewVisual(0f, 0f);
        yield return new WaitForSeconds(cooldownDuration);
        elapsed = 0f;
        total = Mathf.Max(fadeInDuration, scaleInDuration);
        while (elapsed < total)
        {
            elapsed += Time.deltaTime;
            SetDewVisual(Progress(elapsed, fadeInDuration), Progress(elapsed, scaleInDuration));
            yield return null;
        }
        SetDewVisual(1f, 1f);
        dewBusy = false;
        dewRoutine = null;
    }

    private static float Progress(float elapsed, float duration) => duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
    private void SetDewVisual(float alpha, float scale)
    {
        if (waterDrop != null) waterDrop.localScale = dewScale * scale;
        if (mainWaterSpriteRenderer != null)
        {
            mainWaterSpriteRenderer.enabled = true;
            Color c = mainWaterSpriteRenderer.color;
            c.a = dewAlpha * alpha;
            mainWaterSpriteRenderer.color = c;
        }
    }

    public void NotifyTeapotSpawned()
    {
        StopCandleRoutine();
        HideCandle();
        if (lightDelay <= 0f) ShowLitCandle();
        else candleRoutine = StartCoroutine(LightAfterDelay());
    }

    private IEnumerator LightAfterDelay()
    {
        yield return new WaitForSeconds(lightDelay);
        if (currentTeapot != null) ShowLitCandle();
        candleRoutine = null;
    }

    private void ShowLitCandle()
    {
        RestoreCandleAlpha();
        RestoreFlicker();
        if (candleRoot != null) candleRoot.SetActive(true);
        candleLit = true;
    }

    public void NotifyTeapotGoneAfterBrewing()
    {
        StopCandleRoutine();
        candleLit = false;
        if (candleRoot == null || !candleRoot.activeSelf || candleFadeOutDuration <= 0f)
        {
            HideCandle();
            return;
        }
        candleRoutine = StartCoroutine(FadeCandleOut());
    }

    private IEnumerator FadeCandleOut()
    {
        if (flameFlicker != null && !flickerPaused)
        {
            flickerWasEnabled = flameFlicker.enabled;
            flickerPaused = true;
            flameFlicker.enabled = false;
        }

        float[] startAlphas = new float[candleRenderers.Length];
        for (int i = 0; i < candleRenderers.Length; i++)
            if (candleRenderers[i] != null) startAlphas[i] = candleRenderers[i].color.a;

        float elapsed = 0f;
        while (elapsed < candleFadeOutDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Progress(elapsed, candleFadeOutDuration);
            for (int i = 0; i < candleRenderers.Length; i++)
            {
                SpriteRenderer renderer = candleRenderers[i];
                if (renderer == null) continue;
                Color color = renderer.color;
                color.a = Mathf.Lerp(startAlphas[i], 0f, progress);
                renderer.color = color;
            }
            yield return null;
        }
        HideCandle();
        candleRoutine = null;
    }

    private void StopCandleRoutine()
    {
        if (candleRoutine != null) StopCoroutine(candleRoutine);
        candleRoutine = null;
    }

    private void RestoreFlicker()
    {
        if (flickerPaused && flameFlicker != null)
            flameFlicker.enabled = flickerWasEnabled;
        flickerPaused = false;
    }

    private void RestoreCandleAlpha()
    {
        for (int i = 0; i < candleRenderers.Length; i++)
        {
            SpriteRenderer renderer = candleRenderers[i];
            if (renderer == null) continue;
            Color color = renderer.color;
            color.a = candleOriginalAlphas[i];
            renderer.color = color;
        }
    }

    private void HideCandle()
    {
        candleLit = false;
        if (candleRoot != null) candleRoot.SetActive(false);
        RestoreCandleAlpha();
        RestoreFlicker();
    }

    private void RefreshBook()
    {
        bool available = playerOnLilypad && currentReceiver != null && currentReceiver.SteamReady;
        if (available == bookAvailable) return;
        if (!available) { CloseBook(); return; }
        bookAvailable = true;
        if (openBookTrigger != null)
        {
            openBookTrigger.enabled = true;
            openBookTrigger.EnableBookInteraction();
            openBookTrigger.ForceOpen();
        }
    }
    private void CloseBook()
    {
        bookAvailable = false;
        if (openBookTrigger == null) return;
        openBookTrigger.DisableBookInteraction();
        openBookTrigger.enabled = false;
    }

    private void ApplyPadVisuals()
    {
        if (lilypadRenderers == null || originalPadAlphas == null) return;
        for (int i = 0; i < lilypadRenderers.Length; i++)
        {
            if (lilypadRenderers[i] == null) continue;
            Color c = playerOnLilypad ? activeColor : inactiveColor;
            if (preserveOriginalAlpha) c.a = originalPadAlphas[i];
            lilypadRenderers[i].color = c;
        }
    }
    private void RefreshPulsates()
    {
        allPulsates.Clear();
        foreach (Pulsate p in assignedPulsates)
            if (p != null && !allPulsates.Contains(p)) allPulsates.Add(p);
        if (allPulsates.Count > 0 || !useTagFallback) return;
        try
        {
            foreach (GameObject obj in GameObject.FindGameObjectsWithTag(particleTag))
            {
                Pulsate p = obj.GetComponent<Pulsate>();
                if (p != null && !allPulsates.Contains(p)) allPulsates.Add(p);
            }
        }
        catch (UnityException) { if (debugLogs) Debug.LogWarning("[LilyStool] Particle tag missing.", this); }
    }
    private void ApplyPulsates(bool active)
    {
        foreach (Pulsate p in allPulsates)
        {
            if (p == null) continue;
            p.externalScaleMultiplier = active ? activeScaleMultiplier : 1f;
            p.externalSpeedMultiplier = active ? activeSpeedMultiplier : 1f;
        }
    }
    private void PlaySound(AudioClip clip, AudioSource source, Vector3 pos)
    {
        if (clip == null) return;
        if (source != null) source.PlayOneShot(clip);
        else AudioSource.PlayClipAtPoint(clip, pos);
    }
    private void OnDisable()
    {
        if (!initialized) return;
        StopTeapotTimer();
        if (dewRoutine != null) StopCoroutine(dewRoutine);
        dewRoutine = null;
        dewBusy = false;
        dewTimer = 0f;
        playerOnLilypad = false;
        SetDewVisual(1f, 1f);
        CloseBook();
        StopCandleRoutine();
        HideCandle();
        ApplyPadVisuals();
        ApplyPulsates(false);
    }
    private void OnEnable()
    {
        if (initialized && currentTeapot != null) NotifyTeapotSpawned();
    }
}
