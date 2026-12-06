using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
[DefaultExecutionOrder(-150)]
public class EquipmentPickup : MonoBehaviour
{
    [Header("Equipment")]
    public string equipmentID;

    [Header("Interaction")]
    public string requiredColliderName = "PlayerFeet";
    public Collider2D interactionTrigger;
    public bool allowUnequipHere = true;
    public bool hideDisplayWhileEquipped = true;

    [Header("Shared E Prompt")]
    public GameObject sharedEPrompt;
    public float promptFadeSpeed = 8f;
    public bool moveEPromptToSelectedEquipment = false;
    public Vector3 promptWorldOffset =
        new Vector3(0f, 0.75f, 0f);

    [Header("Equipment Information Prompt")]
    public GameObject equipmentInformationPrompt;
    public float equipmentPromptFadeSpeed = 5f;
    public bool showInformationWhileEquipped = false;

    [Header("Display")]
    public GameObject displayVisualRoot;

    [Header("Selection Enlargement")]
    public bool enableSelectionEnlargement = true;
    public Transform enlargementTarget;

    [Range(1f, 1.5f)]
    public float selectedScaleMultiplier = 1.10f;

    [Min(0.01f)]
    public float scaleSpeed = 10f;

    [Header("Debug")]
    public bool debugLogs = false;

    private LunaEquipmentController equipmentController;

    private Collider2D[] interactionColliders;

    private readonly List<Collider2D> overlapResults =
        new List<Collider2D>();

    private ContactFilter2D overlapFilter;

    private bool playerInRange;
    private bool wasSelected;

    private SpriteRenderer[] displayRenderers;
    private bool[] originalRendererStates;

    private Transform resolvedEnlargementTarget;
    private Vector3 originalVisualScale;

    private Vector3 originalInformationScale;
    private Vector3 originalInformationPosition;
    private bool compensateInformationScale;

    private Camera mainCamera;

    private PromptVisual informationVisual;
    private SharedPromptState sharedPromptState;

    private static readonly Dictionary<GameObject, SharedPromptState>
        sharedPrompts =
            new Dictionary<GameObject, SharedPromptState>();

    private class SharedPromptState
    {
        public PromptVisual visual;
        public EquipmentPickup owner;
        public int referenceCount;
    }

    private class PromptVisual
    {
        public GameObject root;

        private CanvasGroup canvasGroup;
        private float originalCanvasAlpha = 1f;

        private SpriteRenderer[] renderers;
        private float[] originalAlphas;

        private float currentAlpha;

        public PromptVisual(GameObject target)
        {
            root = target;

            if (root == null)
                return;

            canvasGroup = root.GetComponent<CanvasGroup>();

            if (canvasGroup == null &&
                root.GetComponentInChildren<Graphic>(true) != null)
            {
                canvasGroup = root.AddComponent<CanvasGroup>();
            }

            if (canvasGroup != null)
                originalCanvasAlpha = canvasGroup.alpha;

            renderers =
                root.GetComponentsInChildren<SpriteRenderer>(true);

            originalAlphas = new float[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
                originalAlphas[i] = renderers[i].color.a;

            HideImmediate();
        }

        public void UpdateVisibility(bool visible, float speed)
        {
            if (root == null)
                return;

            float targetAlpha = visible ? 1f : 0f;

            currentAlpha = speed <= 0f
                ? targetAlpha
                : Mathf.MoveTowards(
                    currentAlpha,
                    targetAlpha,
                    Time.deltaTime * speed
                );

            ApplyAlpha();

            if (visible && !root.activeSelf)
            {
                root.SetActive(true);
                ApplyAlpha();
            }

            if (!visible && currentAlpha <= 0f)
                root.SetActive(false);
        }

        private void ApplyAlpha()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha =
                    originalCanvasAlpha * currentAlpha;
            }

            if (renderers == null)
                return;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;

                Color color = renderers[i].color;
                color.a = originalAlphas[i] * currentAlpha;
                renderers[i].color = color;
            }
        }

        public void HideImmediate()
        {
            if (root == null)
                return;

            currentAlpha = 0f;

            ApplyAlpha();
            root.SetActive(false);
        }
    }

    private void Awake()
    {
        mainCamera = Camera.main;

        interactionColliders = interactionTrigger != null
            ? new Collider2D[] { interactionTrigger }
            : GetComponents<Collider2D>();

        overlapFilter = new ContactFilter2D
        {
            useTriggers = true,
            useLayerMask = false,
            useDepth = false,
            useNormalAngle = false
        };

        CacheDisplayVisuals();
        CacheEnlargementTarget();
        InitializePrompts();
    }

    private void Update()
    {
        CheckPlayerOverlap();

        if (equipmentController == null)
        {
            equipmentController =
                FindObjectOfType<LunaEquipmentController>();
        }
    }

    private void LateUpdate()
    {
        UpdateDisplay();

        bool isSelected = IsSelected();

        UpdateSelectionScale(isSelected);
        UpdateInformationPrompt(isSelected);
        UpdateSharedEPrompt(isSelected);

        if (isSelected != wasSelected)
        {
            if (debugLogs)
            {
                Debug.Log(
                    "[EquipmentPickup] " + equipmentID +
                    " selected: " + isSelected
                );
            }

            wasSelected = isSelected;
        }
    }

    private void CheckPlayerOverlap()
    {
        LunaEquipmentController detectedController = null;

        foreach (Collider2D trigger in interactionColliders)
        {
            if (trigger == null ||
                !trigger.enabled ||
                !trigger.gameObject.activeInHierarchy)
                continue;

            overlapResults.Clear();

            trigger.OverlapCollider(
                overlapFilter,
                overlapResults
            );

            foreach (Collider2D other in overlapResults)
            {
                if (other == null ||
                    !other.enabled ||
                    !other.gameObject.activeInHierarchy)
                    continue;

                if (!string.IsNullOrEmpty(requiredColliderName) &&
                    other.name != requiredColliderName)
                    continue;

                detectedController =
                    FindPlayerEquipmentController(other.transform);

                if (detectedController != null &&
                    detectedController.isActiveAndEnabled)
                    break;

                detectedController = null;
            }

            if (detectedController != null)
                break;
        }

        bool wasInRange = playerInRange;

        playerInRange = detectedController != null;

        if (playerInRange)
        {
            if (equipmentController != null &&
                equipmentController != detectedController)
            {
                equipmentController.UnregisterPickup(this);
            }

            equipmentController = detectedController;

            // Register continuously while overlapping.
            equipmentController.RegisterPickup(this);
        }
        else if (equipmentController != null)
        {
            equipmentController.UnregisterPickup(this);
        }

        if (debugLogs && playerInRange != wasInRange)
        {
            Debug.Log(
                "[EquipmentPickup] " + equipmentID +
                " player in range: " + playerInRange
            );
        }
    }

    private LunaEquipmentController FindPlayerEquipmentController(
        Transform startingTransform)
    {
        Transform current = startingTransform;

        while (current != null)
        {
            LunaEquipmentController controller =
                current.GetComponentInChildren
                    <LunaEquipmentController>(true);

            if (controller != null)
                return controller;

            current = current.parent;
        }

        return null;
    }

    private bool IsSelected()
    {
        return equipmentController != null &&
               CanInteract(equipmentController) &&
               equipmentController.GetClosestPickup() == this;
    }

    public bool CanInteract(LunaEquipmentController controller)
    {
        if (!isActiveAndEnabled ||
            controller == null ||
            controller != equipmentController ||
            !playerInRange ||
            !controller.HasEquipment(equipmentID))
            return false;

        if (controller.IsEquipped(equipmentID))
            return allowUnequipHere;

        return true;
    }

    public void Interact(LunaEquipmentController controller)
    {
        if (!CanInteract(controller))
            return;

        if (controller.IsEquipped(equipmentID))
        {
            if (allowUnequipHere)
                controller.UnequipItem(equipmentID);
        }
        else
        {
            controller.EquipItem(equipmentID);
        }

        ResetSelectionScale();
        UpdateDisplay();
    }

    private bool IsEquipped()
    {
        return equipmentController != null &&
               equipmentController.IsEquipped(equipmentID);
    }

    private bool IsEquipmentSlotOccupied()
    {
        if (equipmentController == null)
            return false;

        var currentItem =
            equipmentController.GetEquipmentItem(equipmentID);

        if (currentItem == null)
            return false;

        foreach (var item in equipmentController.equipment)
        {
            if (item != null &&
                item.isEquipped &&
                item.equipmentSlot == currentItem.equipmentSlot)
            {
                return true;
            }
        }

        return false;
    }

    private void CacheDisplayVisuals()
    {
        GameObject visualRoot = displayVisualRoot != null
            ? displayVisualRoot
            : gameObject;

        SpriteRenderer[] allRenderers =
            visualRoot.GetComponentsInChildren<SpriteRenderer>(true);

        List<SpriteRenderer> validRenderers =
            new List<SpriteRenderer>();

        foreach (SpriteRenderer renderer in allRenderers)
        {
            if (renderer == null)
                continue;

            if (IsInsidePrompt(
                renderer.transform,
                equipmentInformationPrompt))
                continue;

            if (IsInsidePrompt(
                renderer.transform,
                sharedEPrompt))
                continue;

            validRenderers.Add(renderer);
        }

        displayRenderers = validRenderers.ToArray();

        originalRendererStates =
            new bool[displayRenderers.Length];

        for (int i = 0; i < displayRenderers.Length; i++)
        {
            originalRendererStates[i] =
                displayRenderers[i].enabled;
        }
    }

    private bool IsInsidePrompt(
        Transform target,
        GameObject prompt)
    {
        if (target == null || prompt == null)
            return false;

        return target == prompt.transform ||
               target.IsChildOf(prompt.transform);
    }

    private void UpdateDisplay()
    {
        if (displayRenderers == null)
            return;

        bool visible =
            !hideDisplayWhileEquipped || !IsEquipped();

        for (int i = 0; i < displayRenderers.Length; i++)
        {
            if (displayRenderers[i] != null)
            {
                displayRenderers[i].enabled =
                    visible && originalRendererStates[i];
            }
        }
    }

    private void CacheEnlargementTarget()
    {
        if (enlargementTarget != null)
        {
            resolvedEnlargementTarget = enlargementTarget;
        }
        else if (displayVisualRoot != null)
        {
            resolvedEnlargementTarget =
                displayVisualRoot.transform;
        }
        else
        {
            resolvedEnlargementTarget = transform;
        }

        originalVisualScale =
            resolvedEnlargementTarget.localScale;

        if (equipmentInformationPrompt != null)
        {
            Transform informationTransform =
                equipmentInformationPrompt.transform;

            originalInformationScale =
                informationTransform.localScale;

            originalInformationPosition =
                informationTransform.localPosition;

            compensateInformationScale =
                informationTransform.parent ==
                resolvedEnlargementTarget;
        }
    }

    private void UpdateSelectionScale(bool isSelected)
    {
        if (resolvedEnlargementTarget == null)
            return;

        bool displayIsHidden =
            hideDisplayWhileEquipped && IsEquipped();

        bool shouldEnlarge =
            enableSelectionEnlargement &&
            isSelected &&
            !displayIsHidden;

        Vector3 targetScale = shouldEnlarge
            ? originalVisualScale * selectedScaleMultiplier
            : originalVisualScale;

        resolvedEnlargementTarget.localScale = Vector3.Lerp(
            resolvedEnlargementTarget.localScale,
            targetScale,
            1f - Mathf.Exp(-scaleSpeed * Time.deltaTime)
        );

        if (Vector3.Distance(
            resolvedEnlargementTarget.localScale,
            targetScale) < 0.0001f)
        {
            resolvedEnlargementTarget.localScale =
                targetScale;
        }

        CompensateInformationPromptScale();
    }

    private void CompensateInformationPromptScale()
    {
        if (!compensateInformationScale ||
            equipmentInformationPrompt == null ||
            resolvedEnlargementTarget == null)
            return;

        Vector3 currentScale =
            resolvedEnlargementTarget.localScale;

        Vector3 compensation = new Vector3(
            SafeDivide(originalVisualScale.x, currentScale.x),
            SafeDivide(originalVisualScale.y, currentScale.y),
            SafeDivide(originalVisualScale.z, currentScale.z)
        );

        Transform informationTransform =
            equipmentInformationPrompt.transform;

        informationTransform.localScale = Vector3.Scale(
            originalInformationScale,
            compensation
        );

        informationTransform.localPosition = Vector3.Scale(
            originalInformationPosition,
            compensation
        );
    }

    private float SafeDivide(float a, float b)
    {
        return Mathf.Abs(b) > 0.00001f ? a / b : 1f;
    }

    private void ResetSelectionScale()
    {
        if (resolvedEnlargementTarget != null)
        {
            resolvedEnlargementTarget.localScale =
                originalVisualScale;
        }

        CompensateInformationPromptScale();
    }

    private void InitializePrompts()
    {
        if (IsValidPrompt(equipmentInformationPrompt))
        {
            informationVisual =
                new PromptVisual(equipmentInformationPrompt);
        }

        if (!IsValidPrompt(sharedEPrompt))
            return;

        if (!sharedPrompts.TryGetValue(
            sharedEPrompt,
            out sharedPromptState))
        {
            sharedPromptState = new SharedPromptState
            {
                visual = new PromptVisual(sharedEPrompt),
                owner = null,
                referenceCount = 0
            };

            sharedPrompts.Add(
                sharedEPrompt,
                sharedPromptState
            );
        }

        sharedPromptState.referenceCount++;
    }

    private bool IsValidPrompt(GameObject prompt)
    {
        if (prompt == null)
            return false;

        if (prompt == gameObject ||
            transform.IsChildOf(prompt.transform))
        {
            Debug.LogWarning(
                "[EquipmentPickup] Invalid prompt assignment on " +
                gameObject.name
            );

            return false;
        }

        return true;
    }

    private void UpdateInformationPrompt(bool isSelected)
    {
        if (informationVisual == null)
            return;

        bool shouldShow =
            isSelected &&
            (!IsEquipmentSlotOccupied() ||
             showInformationWhileEquipped);

        informationVisual.UpdateVisibility(
            shouldShow,
            equipmentPromptFadeSpeed
        );
    }

    private void UpdateSharedEPrompt(bool isSelected)
    {
        if (sharedPromptState == null ||
            sharedEPrompt == null)
            return;

        if (isSelected)
        {
            sharedPromptState.owner = this;

            if (moveEPromptToSelectedEquipment)
                UpdateEPromptPosition();

            sharedPromptState.visual.UpdateVisibility(
                true,
                promptFadeSpeed
            );

            return;
        }

        if (sharedPromptState.owner != this)
            return;

        EquipmentPickup nextSelection =
            equipmentController != null
                ? equipmentController.GetClosestPickup()
                : null;

        if (nextSelection != null &&
            nextSelection != this &&
            nextSelection.sharedEPrompt == sharedEPrompt)
        {
            return;
        }

        sharedPromptState.visual.UpdateVisibility(
            false,
            promptFadeSpeed
        );

        if (!sharedEPrompt.activeSelf)
            sharedPromptState.owner = null;
    }

    private void UpdateEPromptPosition()
    {
        if (sharedEPrompt == null)
            return;

        Vector3 worldPosition =
            transform.position + promptWorldOffset;

        RectTransform rect =
            sharedEPrompt.GetComponent<RectTransform>();

        Canvas canvas =
            sharedEPrompt.GetComponentInParent<Canvas>(true);

        if (rect != null &&
            canvas != null &&
            canvas.renderMode != RenderMode.WorldSpace)
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            if (mainCamera == null)
                return;

            RectTransform parentRect =
                rect.parent as RectTransform;

            if (parentRect == null)
                return;

            Vector2 screenPosition =
                mainCamera.WorldToScreenPoint(worldPosition);

            Camera uiCamera =
                canvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null
                    : canvas.worldCamera;

            if (RectTransformUtility
                .ScreenPointToWorldPointInRectangle(
                    parentRect,
                    screenPosition,
                    uiCamera,
                    out Vector3 uiPosition))
            {
                rect.position = uiPosition;
            }
        }
        else
        {
            sharedEPrompt.transform.position = worldPosition;
        }
    }

    private void OnDisable()
    {
        if (equipmentController != null)
            equipmentController.UnregisterPickup(this);

        playerInRange = false;
        wasSelected = false;

        ResetSelectionScale();

        if (informationVisual != null)
            informationVisual.HideImmediate();

        if (sharedPromptState != null &&
            sharedPromptState.owner == this)
        {
            sharedPromptState.visual.HideImmediate();
            sharedPromptState.owner = null;
        }
    }

    private void OnDestroy()
    {
        if (sharedPromptState == null)
            return;

        sharedPromptState.referenceCount--;

        if (sharedPromptState.referenceCount <= 0 &&
            !ReferenceEquals(sharedEPrompt, null))
        {
            sharedPrompts.Remove(sharedEPrompt);
        }
    }
}