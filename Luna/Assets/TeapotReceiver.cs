using UnityEngine;
using System.Collections.Generic;

public class TeapotReceiver : MonoBehaviour
{
    [Header("References")]
    public GameObject teacupPrefab;
    public Transform teacupSpawnPoint;
    public GameObject sparkleEffect;
    public Animator teapotAnimator;
    [Header("Water")]
    [SerializeField] private bool startWithWater = false;
    private bool waterAvailable;

    [Header("Automatic Heating")]
    [SerializeField] private GameObject litTeapot;
    [SerializeField] private GameObject steam;
    [Min(0f)] public float litTeapotFadeDuration = 2f;
    [Range(0f, 1f)] public float steamStartOpacity = 0.5f;
    [Min(0f)] public float steamFadeDuration = 1f;
    [SerializeField] private bool requireFlower = true;
    [SerializeField] private GameObject brewIcon;

    [Header("Destroy")]
    [SerializeField] private string teapotTag = "Teapot";

    private readonly List<GameObject> storedFlowers = new List<GameObject>();
    private readonly List<string> teaIngredients = new List<string>();
    private readonly Dictionary<string, GameObject> ingredientIcons = new Dictionary<string, GameObject>();
    private LilyStool owner;
    private SpriteRenderer[] litRenderers = new SpriteRenderer[0];
    private SpriteRenderer[] steamRenderers = new SpriteRenderer[0];
    private float[] litAlphas = new float[0];
    private float[] steamAlphas = new float[0];
    private float heatProgress;
    private float steamProgress;
    private bool brewed;
    private bool steamStarted;

    public bool IsHeated => heatProgress >= 1f;
    public bool SteamReady => !brewed && HasWater && steamProgress >= 1f;
    public bool HasWater => waterAvailable;

    public void ReceiveWater()
    {
        if (!brewed) waterAvailable = true;
    }

    public bool TryConsumeWaterForBrewing()
    {
        if (!waterAvailable) return false;
        waterAvailable = false;
        return true;
    }
    public bool CanBrew => !brewed && HasWater && IsHeated &&
        (!requireFlower || HasAnyIngredients());

    // Compatibility for old callers: neither can bypass the heating sequence.
    public bool hasLight { get => IsHeated; set { } }
    public void ReceiveLight() { }

    private void Awake()
    {
        waterAvailable = startWithWater;
        if (teacupPrefab == null)
        {
            teacupPrefab = Resources.Load<GameObject>("Teacup");
            if (teacupPrefab == null)
                Debug.LogError("[TeapotReceiver] Teacup prefab not found in Resources/Teacup!");
        }

        if (teacupSpawnPoint == null)
            teacupSpawnPoint = FindChild("TeacupSpawnPoint")?.transform ?? transform;
        if (sparkleEffect == null)
            sparkleEffect = FindChild("SparkleEffect");

        if (litTeapot == null) litTeapot = FindChild("LitTeapot");
        if (steam == null) steam = FindChild("Steam");
        if (brewIcon == null) brewIcon = FindChild("TeacupBrewIcon");

        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name.EndsWith("IconTeapot"))
            {
                string type = t.name.Replace("IconTeapot", "");
                ingredientIcons[type] = t.gameObject;
                t.gameObject.SetActive(false);
            }
        }

        CacheVisuals(litTeapot, out litRenderers, out litAlphas);
        CacheVisuals(steam, out steamRenderers, out steamAlphas);
        ApplyFade(litRenderers, litAlphas, 0f);
        ApplyFade(steamRenderers, steamAlphas, 0f);
        if (brewIcon != null) brewIcon.SetActive(false);
    }

    public void SetOwningLilystool(LilyStool stool)
    {
        owner = stool;
    }

    private void LateUpdate()
    {
        if (brewed) return;


        if (!HasWater)
        {
            heatProgress = 0f;
            steamProgress = 0f;
            steamStarted = false;
        }
        else if (owner == null || owner.IsCandleLit)
        {
            heatProgress = litTeapotFadeDuration <= 0f ? 1f :
                Mathf.MoveTowards(heatProgress, 1f, Time.deltaTime / litTeapotFadeDuration);
            if (heatProgress >= steamStartOpacity) steamStarted = true;
            if (steamStarted)
                steamProgress = steamFadeDuration <= 0f ? 1f :
                    Mathf.MoveTowards(steamProgress, 1f, Time.deltaTime / steamFadeDuration);
        }
        ApplyFade(litRenderers, litAlphas, heatProgress);
        ApplyFade(steamRenderers, steamAlphas, steamProgress);
        RefreshBrewPrompt();
    }

    private void RefreshBrewPrompt()
    {
        if (brewIcon == null) return;
        bool show = CanBrew && (owner == null || owner.PlayerOnLilypad) &&
            !TeaStateManager.PlayerHasTeacup;
        if (brewIcon.activeSelf != show) brewIcon.SetActive(show);
    }

    private GameObject FindChild(string childName)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            if (child != transform && child.name == childName) return child.gameObject;
        return null;
    }

    private void CacheVisuals(GameObject root, out SpriteRenderer[] renderers, out float[] alphas)
    {
        renderers = root != null ? root.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0];
        alphas = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            alphas[i] = renderers[i].color.a > 0f ? renderers[i].color.a : 1f;
            Color c = renderers[i].color;
            c.a = 0f;
            renderers[i].color = c;
            // Activate intermediate visual parents as well as the renderer child.
            Transform t = renderers[i].transform;
            while (t != null && t != root.transform)
            {
                t.gameObject.SetActive(true);
                t = t.parent;
            }
            renderers[i].enabled = true;
        }
        if (root != null) root.SetActive(true);
    }

    private void ApplyFade(SpriteRenderer[] renderers, float[] alphas, float progress)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = renderers[i].color;
            c.a = alphas[i] * Mathf.Clamp01(progress);
            renderers[i].color = c;
        }
    }

    public void AddFlowerToTeapot(FlowerHolder holder)
    {
        if (brewed || holder == null || !holder.HasFlower) return;
        GameObject flower = holder.GetHeldFlower();
        if (flower == null) return;
        FlowerPickup pickup = flower.GetComponent<FlowerPickup>();
        string type = pickup != null && !string.IsNullOrEmpty(pickup.flowerType)
            ? pickup.flowerType : "Unknown";
        if (type == "Unknown") return;

        HideHintIcons(flower);
        flower.SetActive(false);
        storedFlowers.Add(flower);
        teaIngredients.Add(type);
        if (ingredientIcons.TryGetValue(type, out GameObject icon) && icon != null)
            icon.SetActive(true);
        holder.DropFlower();
        RefreshBrewPrompt();
    }

    public void RetrieveLastFlower(FlowerHolder holder)
    {
        if (brewed || holder == null || holder.HasFlower) return;
        int idx = storedFlowers.Count - 1;
        if (idx < 0) return;
        GameObject flower = storedFlowers[idx];
        string type = teaIngredients[idx];
        storedFlowers.RemoveAt(idx);
        teaIngredients.RemoveAt(idx);
        if (ingredientIcons.TryGetValue(type, out GameObject icon) && icon != null)
            icon.SetActive(teaIngredients.Contains(type));
        if (flower != null)
        {
            ShowHintIcons(flower);
            flower.SetActive(true);
            holder.PickUpFlower(flower);
        }
        RefreshBrewPrompt();
    }

    public bool HasAnyIngredients() => teaIngredients.Count > 0;
    public int GetIngredientCount() => teaIngredients.Count;

    public GameObject BrewTea()
    {
        if (!CanBrew || (owner != null && !owner.PlayerOnLilypad)) return null;
        if (teacupPrefab == null || teacupSpawnPoint == null)
        {
            Debug.LogError("[TeapotReceiver] Missing teacup prefab or spawn point.");
            return null;
        }

        // Only consume ingredients after the water gate has actually succeeded.
        if (!TryConsumeWaterForBrewing()) return null;
        brewed = true;
        GameObject cup = Instantiate(teacupPrefab, teacupSpawnPoint.position, Quaternion.identity);
        var sfx = cup.GetComponent<TeacupBrewSFX>();
        if (sfx != null) sfx.PlayBrewSound();
        var eff = cup.GetComponent<TeaEffectManager>();
        if (eff != null) eff.SetIngredients(new List<string>(teaIngredients), true);

        foreach (GameObject flower in storedFlowers)
        {
            if (flower == null) continue;
            var sprout = flower.GetComponent<SproutAndLightManager>();
            if (sprout != null) sprout.BrewFlower();
            Destroy(flower);
        }
        teaIngredients.Clear();
        storedFlowers.Clear();
        if (sparkleEffect != null) sparkleEffect.SetActive(false);
        if (brewIcon != null) brewIcon.SetActive(false);
        foreach (var kv in ingredientIcons)
            if (kv.Value != null) kv.Value.SetActive(false);

        GameObject teapotToDestroy = FindNearestTaggedParent(teapotTag);
        Destroy(teapotToDestroy != null ? teapotToDestroy : gameObject);
        return cup;
    }

    private GameObject FindNearestTaggedParent(string tagToFind)
    {
        Transform current = transform;
        while (current != null)
        {
            if (current.CompareTag(tagToFind)) return current.gameObject;
            current = current.parent;
        }
        return null;
    }

    private void HideHintIcons(GameObject flower)
    {
        foreach (SpriteRenderer sr in flower.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.gameObject.name.Contains("SporeHintIcon") || sr.gameObject.name.Contains("LightMoteIcon"))
                sr.enabled = false;
    }

    private void ShowHintIcons(GameObject flower)
    {
        foreach (SpriteRenderer sr in flower.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.gameObject.name.Contains("SporeHintIcon") || sr.gameObject.name.Contains("LightMoteIcon"))
                sr.enabled = true;
    }
}
