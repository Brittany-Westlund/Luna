using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class EquipmentReveal : MonoBehaviour
{
    public enum RevealRequirement
    {
        SpecificEquipment,
        HiddenFlowerAbility,
        HiddenRestAreaAbility
    }

    [Header("Requirement")]
    public RevealRequirement requirement =
        RevealRequirement.SpecificEquipment;

    public string requiredEquipmentID;

    [Header("Reveal Targets")]
    public GameObject[] targetObjects;

    [Header("Behavior")]
    public bool remainRevealedAfterDiscovery = false;

    [Min(0.05f)]
    public float playerSearchInterval = 0.25f;

    [Header("Fade Transition")]
    public bool enableFade = true;

    [Min(0f)]
    public float fadeInDuration = 1.0f;

    [Min(0f)]
    public float fadeOutDuration = 0.75f;

    public AnimationCurve fadeCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Interaction")]
    public bool disableCollidersDuringFade = true;

    private LunaEquipmentController equipmentController;

    private bool permanentlyRevealed;
    private bool targetRevealed;
    private float nextSearchTime;
    private float currentAlpha;

    private Coroutine fadeCoroutine;

    private readonly Dictionary<SpriteRenderer, float> originalAlphas =
        new Dictionary<SpriteRenderer, float>();

    private readonly Dictionary<Collider2D, bool> originalColliderStates =
        new Dictionary<Collider2D, bool>();

    private void Awake()
    {
        CacheTargets();

        currentAlpha = 0f;
        targetRevealed = false;

        ApplyAlpha(0f);
        SetCollidersEnabled(false);
        SetTargetsActive(false);
    }

    private void OnEnable()
    {
        nextSearchTime = 0f;

        FindEquipmentController();
        RefreshVisibility();
    }

    private void Update()
    {
        if (equipmentController != null)
            return;

        if (Time.unscaledTime < nextSearchTime)
            return;

        nextSearchTime =
            Time.unscaledTime + playerSearchInterval;

        FindEquipmentController();
        RefreshVisibility();
    }

    private void CacheTargets()
    {
        originalAlphas.Clear();
        originalColliderStates.Clear();

        if (targetObjects == null)
            return;

        foreach (GameObject target in targetObjects)
        {
            if (!IsValidTarget(target))
                continue;

            SpriteRenderer[] renderers =
                target.GetComponentsInChildren<SpriteRenderer>(true);

            foreach (SpriteRenderer renderer in renderers)
            {
                if (renderer != null &&
                    !originalAlphas.ContainsKey(renderer))
                {
                    originalAlphas.Add(
                        renderer,
                        renderer.color.a
                    );
                }
            }

            Collider2D[] colliders =
                target.GetComponentsInChildren<Collider2D>(true);

            foreach (Collider2D collider in colliders)
            {
                if (collider != null &&
                    !originalColliderStates.ContainsKey(collider))
                {
                    originalColliderStates.Add(
                        collider,
                        collider.enabled
                    );
                }
            }
        }
    }

    private void FindEquipmentController()
    {
        if (equipmentController != null)
            return;

        equipmentController =
            FindObjectOfType<LunaEquipmentController>();

        if (equipmentController != null)
        {
            equipmentController.OnEquipmentChanged -=
                RefreshVisibility;

            equipmentController.OnEquipmentChanged +=
                RefreshVisibility;
        }
    }

    public void RefreshVisibility()
    {
        bool revealed = permanentlyRevealed;

        if (!revealed && equipmentController != null)
        {
            switch (requirement)
            {
                case RevealRequirement.SpecificEquipment:

                    revealed = equipmentController.IsEquipped(
                        requiredEquipmentID
                    );

                    break;

                case RevealRequirement.HiddenFlowerAbility:

                    revealed =
                        equipmentController.CanRevealHiddenFlowers;

                    break;

                case RevealRequirement.HiddenRestAreaAbility:

                    revealed =
                        equipmentController.CanRevealHiddenRestAreas;

                    break;
            }
        }

        if (revealed && remainRevealedAfterDiscovery)
            permanentlyRevealed = true;

        if (revealed == targetRevealed)
            return;

        targetRevealed = revealed;

        BeginTransition(revealed);
    }

    private void BeginTransition(bool reveal)
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        float duration = reveal
            ? fadeInDuration
            : fadeOutDuration;

        if (!enableFade || duration <= 0f)
        {
            ApplyImmediate(reveal);
            return;
        }

        if (disableCollidersDuringFade)
            SetCollidersEnabled(false);

        if (reveal)
        {
            ApplyAlpha(currentAlpha);
            SetTargetsActive(true);

            if (!disableCollidersDuringFade)
                SetCollidersEnabled(true);
        }

        float targetAlpha = reveal ? 1f : 0f;

        float remainingDistance =
            Mathf.Abs(targetAlpha - currentAlpha);

        float adjustedDuration =
            duration * remainingDistance;

        if (adjustedDuration <= 0.0001f)
        {
            ApplyImmediate(reveal);
            return;
        }

        fadeCoroutine = StartCoroutine(
            FadeRoutine(reveal, adjustedDuration)
        );
    }

    private IEnumerator FadeRoutine(bool reveal, float duration)
    {
        float startAlpha = currentAlpha;
        float endAlpha = reveal ? 1f : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            float curvedT = fadeCurve != null
                ? fadeCurve.Evaluate(t)
                : t;

            currentAlpha = Mathf.Lerp(
                startAlpha,
                endAlpha,
                curvedT
            );

            ApplyAlpha(currentAlpha);

            yield return null;
        }

        ApplyImmediate(reveal);

        fadeCoroutine = null;
    }

    private void ApplyImmediate(bool reveal)
    {
        currentAlpha = reveal ? 1f : 0f;

        ApplyAlpha(currentAlpha);

        if (reveal)
        {
            SetTargetsActive(true);
            SetCollidersEnabled(true);
        }
        else
        {
            SetCollidersEnabled(false);
            SetTargetsActive(false);
        }
    }

    private void ApplyAlpha(float alpha)
    {
        alpha = Mathf.Clamp01(alpha);

        foreach (var entry in originalAlphas)
        {
            SpriteRenderer renderer = entry.Key;

            if (renderer == null)
                continue;

            Color color = renderer.color;

            color.a = entry.Value * alpha;

            renderer.color = color;
        }
    }

    private void SetCollidersEnabled(bool enabled)
    {
        foreach (var entry in originalColliderStates)
        {
            if (entry.Key != null)
            {
                entry.Key.enabled =
                    enabled && entry.Value;
            }
        }
    }

    private void SetTargetsActive(bool active)
    {
        if (targetObjects == null)
            return;

        foreach (GameObject target in targetObjects)
        {
            if (!IsValidTarget(target))
                continue;

            if (target.activeSelf != active)
                target.SetActive(active);
        }
    }

    private bool IsValidTarget(GameObject target)
    {
        if (target == null)
            return false;

        if (target == gameObject)
            return false;

        if (transform.IsChildOf(target.transform))
            return false;

        return true;
    }

    private void OnDisable()
    {
        if (equipmentController != null)
        {
            equipmentController.OnEquipmentChanged -=
                RefreshVisibility;
        }

        equipmentController = null;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        targetRevealed = false;

        ApplyImmediate(false);
    }
}