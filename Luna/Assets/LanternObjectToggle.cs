using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MoreMountains.Tools;

public class LanternSmartToggle : MonoBehaviour
{
    [System.Serializable]
    public class SpriteToggleEntry
    {
        public SpriteRenderer sprite;

        [Min(0f)]
        public float delay = 0f;

        [Min(0f)]
        public float fadeDuration = 0f;
    }

    [System.Serializable]
    public class ObjectToggleEntry
    {
        public GameObject targetObject;

        [Min(0f)]
        public float delay = 0f;

        [Min(0f)]
        public float fadeDuration = 0f;
    }

    [System.Serializable]
    public class ComponentToggleEntry
    {
        public Component component;

        [Min(0f)]
        public float delay = 0f;
    }

    [Header("Lantern Light Source")]
    public SpriteRenderer litLanternSprite;

    [Header("Optional: Control by Key")]
    public bool allowPlayerToggle = false;
    public KeyCode toggleKey = KeyCode.E;
    public MMProgressBar lightBar;
    public float lightCost = 0.1f;

    [Header("What to Enable When Lit")]
    public SpriteToggleEntry[] spritesToEnable;
    public ObjectToggleEntry[] objectsToEnable;
    public ComponentToggleEntry[] componentsToEnable;

    [Header("What to Disable When Lit")]
    public SpriteToggleEntry[] spritesToDisable;
    public ObjectToggleEntry[] objectsToDisable;
    public ComponentToggleEntry[] componentsToDisable;

    public bool IsLit =>
        litLanternSprite != null &&
        litLanternSprite.enabled;

    private bool lastLitState = false;
    private bool playerInRange = false;

    private readonly Dictionary<SpriteRenderer, float> originalAlphas =
        new Dictionary<SpriteRenderer, float>();

    private void Start()
    {
        CacheOriginalAlphas();

        if (litLanternSprite != null)
        {
            lastLitState = litLanternSprite.enabled;
            ApplyToggleState(lastLitState, true);
        }
    }

    private void Update()
    {
        if (allowPlayerToggle &&
            playerInRange &&
            Input.GetKeyDown(toggleKey))
        {
            ToggleLanternManually();
        }

        if (litLanternSprite != null &&
            litLanternSprite.enabled != lastLitState)
        {
            lastLitState = litLanternSprite.enabled;
            ApplyToggleState(lastLitState);
        }
    }

    private void ToggleLanternManually()
    {
        if (litLanternSprite == null || lightBar == null)
            return;

        float current = lightBar.BarProgress;

        if (!litLanternSprite.enabled && current >= lightCost)
        {
            litLanternSprite.enabled = true;
            lightBar.SetBar01(current - lightCost);
        }
        else if (litLanternSprite.enabled)
        {
            litLanternSprite.enabled = false;
            lightBar.SetBar01(current + lightCost);
        }
    }

    private void CacheOriginalAlphas()
    {
        CacheSpriteEntries(spritesToEnable);
        CacheSpriteEntries(spritesToDisable);

        CacheObjectEntries(objectsToEnable);
        CacheObjectEntries(objectsToDisable);
    }

    private void CacheSpriteEntries(SpriteToggleEntry[] entries)
    {
        if (entries == null)
            return;

        foreach (var entry in entries)
        {
            if (entry != null)
                CacheSpriteAlpha(entry.sprite);
        }
    }

    private void CacheObjectEntries(ObjectToggleEntry[] entries)
    {
        if (entries == null)
            return;

        foreach (var entry in entries)
        {
            if (entry == null || entry.targetObject == null)
                continue;

            SpriteRenderer[] renderers =
                entry.targetObject
                    .GetComponentsInChildren<SpriteRenderer>(true);

            foreach (var renderer in renderers)
                CacheSpriteAlpha(renderer);
        }
    }

    private void CacheSpriteAlpha(SpriteRenderer renderer)
    {
        if (renderer == null ||
            originalAlphas.ContainsKey(renderer))
            return;

        originalAlphas.Add(renderer, renderer.color.a);
    }

    private float GetOriginalAlpha(SpriteRenderer renderer)
    {
        if (!originalAlphas.ContainsKey(renderer))
            CacheSpriteAlpha(renderer);

        return originalAlphas[renderer];
    }

    private void ApplyToggleState(
        bool isLit,
        bool immediate = false)
    {
        StopAllCoroutines();

        ApplySpriteEntries(spritesToEnable, isLit, immediate);
        ApplyObjectEntries(objectsToEnable, isLit, immediate);
        ApplyComponentEntries(componentsToEnable, isLit, immediate);

        ApplySpriteEntries(spritesToDisable, !isLit, immediate);
        ApplyObjectEntries(objectsToDisable, !isLit, immediate);
        ApplyComponentEntries(componentsToDisable, !isLit, immediate);
    }

    private void ApplySpriteEntries(
        SpriteToggleEntry[] entries,
        bool visible,
        bool immediate)
    {
        if (entries == null)
            return;

        foreach (var entry in entries)
        {
            if (entry == null || entry.sprite == null)
                continue;

            if (immediate)
            {
                SetSpriteImmediate(entry.sprite, visible);
            }
            else
            {
                StartCoroutine(
                    TransitionSprite(entry, visible)
                );
            }
        }
    }

    private void ApplyObjectEntries(
        ObjectToggleEntry[] entries,
        bool visible,
        bool immediate)
    {
        if (entries == null)
            return;

        foreach (var entry in entries)
        {
            if (entry == null || entry.targetObject == null)
                continue;

            if (immediate)
            {
                SetObjectImmediate(entry.targetObject, visible);
            }
            else
            {
                StartCoroutine(
                    TransitionObject(entry, visible)
                );
            }
        }
    }

    private void ApplyComponentEntries(
        ComponentToggleEntry[] entries,
        bool enabled,
        bool immediate)
    {
        if (entries == null)
            return;

        foreach (var entry in entries)
        {
            if (entry == null || entry.component == null)
                continue;

            if (immediate || entry.delay <= 0f)
            {
                SetComponentEnabled(entry.component, enabled);
            }
            else
            {
                StartCoroutine(
                    TransitionComponent(entry, enabled)
                );
            }
        }
    }

    private IEnumerator TransitionComponent(
        ComponentToggleEntry entry,
        bool enabled)
    {
        if (entry.delay > 0f)
            yield return new WaitForSeconds(entry.delay);

        if (entry.component != null)
            SetComponentEnabled(entry.component, enabled);
    }

    private void SetComponentEnabled(
        Component component,
        bool enabled)
    {
        if (component == null)
            return;

        if (component == this || component == litLanternSprite)
        {
            Debug.LogWarning(
                "[LanternSmartToggle] Cannot toggle its own " +
                "controller or lantern light source."
            );

            return;
        }

        if (component is Behaviour behaviour)
        {
            behaviour.enabled = enabled;
        }
        else if (component is Renderer renderer)
        {
            renderer.enabled = enabled;
        }
        else if (component is Collider2D collider2D)
        {
            collider2D.enabled = enabled;
        }
        else if (component is Collider collider)
        {
            collider.enabled = enabled;
        }
        else
        {
            Debug.LogWarning(
                "[LanternSmartToggle] Unsupported component: " +
                component.GetType().Name
            );
        }
    }

    private void SetSpriteImmediate(
        SpriteRenderer renderer,
        bool visible)
    {
        SetAlpha(renderer, GetOriginalAlpha(renderer));
        renderer.enabled = visible;
    }

    private void SetObjectImmediate(
        GameObject target,
        bool visible)
    {
        SpriteRenderer[] renderers =
            target.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (var renderer in renderers)
        {
            if (renderer != null)
                SetAlpha(renderer, GetOriginalAlpha(renderer));
        }

        target.SetActive(visible);
    }

    private IEnumerator TransitionSprite(
        SpriteToggleEntry entry,
        bool visible)
    {
        if (entry.delay > 0f)
            yield return new WaitForSeconds(entry.delay);

        SpriteRenderer renderer = entry.sprite;

        if (renderer == null)
            yield break;

        if (entry.fadeDuration <= 0f)
        {
            SetSpriteImmediate(renderer, visible);
            yield break;
        }

        float originalAlpha = GetOriginalAlpha(renderer);

        if (visible && !renderer.enabled)
        {
            SetAlpha(renderer, 0f);
            renderer.enabled = true;
        }

        if (!visible && !renderer.enabled)
            yield break;

        float startAlpha = renderer.color.a;
        float targetAlpha = visible ? originalAlpha : 0f;

        float elapsed = 0f;

        while (elapsed < entry.fadeDuration)
        {
            if (renderer == null)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / entry.fadeDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            SetAlpha(
                renderer,
                Mathf.Lerp(startAlpha, targetAlpha, t)
            );

            yield return null;
        }

        if (renderer != null)
            SetSpriteImmediate(renderer, visible);
    }

    private IEnumerator TransitionObject(
        ObjectToggleEntry entry,
        bool visible)
    {
        if (entry.delay > 0f)
            yield return new WaitForSeconds(entry.delay);

        GameObject target = entry.targetObject;

        if (target == null)
            yield break;

        if (entry.fadeDuration <= 0f)
        {
            SetObjectImmediate(target, visible);
            yield break;
        }

        if (!visible && !target.activeSelf)
            yield break;

        SpriteRenderer[] renderers =
            target.GetComponentsInChildren<SpriteRenderer>(true);

        float[] startAlphas = new float[renderers.Length];
        float[] targetAlphas = new float[renderers.Length];

        bool wasInactive = !target.activeSelf;

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
                continue;

            float originalAlpha = GetOriginalAlpha(renderer);

            if (visible && wasInactive)
                SetAlpha(renderer, 0f);

            startAlphas[i] = renderer.color.a;
            targetAlphas[i] = visible ? originalAlpha : 0f;
        }

        if (visible)
            target.SetActive(true);

        float elapsed = 0f;

        while (elapsed < entry.fadeDuration)
        {
            if (target == null)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / entry.fadeDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;

                SetAlpha(
                    renderers[i],
                    Mathf.Lerp(
                        startAlphas[i],
                        targetAlphas[i],
                        t
                    )
                );
            }

            yield return null;
        }

        if (target != null)
            SetObjectImmediate(target, visible);
    }

    private void SetAlpha(
        SpriteRenderer renderer,
        float alpha)
    {
        if (renderer == null)
            return;

        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (allowPlayerToggle && other.CompareTag("Player"))
        {
            playerInRange = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (allowPlayerToggle && other.CompareTag("Player"))
        {
            playerInRange = false;
        }
    }

    public void ExtinguishLantern()
    {
        if (litLanternSprite == null ||
            !litLanternSprite.enabled)
            return;

        litLanternSprite.enabled = false;

        lastLitState = false;
        ApplyToggleState(false);
    }
}