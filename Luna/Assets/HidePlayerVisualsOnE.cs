using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MoreMountains.CorgiEngine;

[DefaultExecutionOrder(10000)]
public class HidePlayerVisualsAndAudioOnE : MonoBehaviour
{
    [Header("Interact Prompt UI")]
    [SerializeField] private Sprite interactPromptSprite;
    [SerializeField] private Vector3 promptWorldOffset = new Vector3(0f, 1.25f, 0f);
    [SerializeField] private float promptFadeSpeed = 8f;

    [Header("Prompt Scale")]
    [Range(0.1f, 5f)]
    [SerializeField] private float promptScale = 1f;

    [Header("Interaction")]
    private const KeyCode hideKey = KeyCode.S;
    private const KeyCode secondaryHideKey = KeyCode.DownArrow;
    [SerializeField] private float interactCooldown = 0.15f;
    [SerializeField] private float exitGraceTime = 0.1f;

    [Header("Prompt Behavior")]
    [SerializeField] private bool showPromptOnlyOnce = false;

    [Header("Player Detection")]
    [SerializeField] private string requiredColliderName = "PlayerFeet";
    [SerializeField] private string lunaObjectName = "Luna";
    [SerializeField] private string teacupHoldPointName = "TeacupHoldPoint";

    [Header("Movement Detection")]
    [SerializeField] private float movementDeadzone = 0.1f;

    [Header("Sitting Camera")]
    [SerializeField] private bool adjustCameraWhileSitting = true;
    [SerializeField] private Camera cameraOverride;

    [Tooltip("Negative values move the camera downward.")]
    [SerializeField] private float sittingCameraYOffset = -1.5f;

    [Min(0f)]
    [SerializeField] private float cameraTransitionDuration = 0.5f;

    private Image interactPromptImage;
    private RectTransform interactPromptRect;
    private Canvas promptCanvas;
    private Camera mainCamera;

    private SpriteRenderer sittingSpriteRenderer;
    private SpriteRenderer lunaMainSpriteRenderer;

    private GameObject lunaObject;
    private Transform teacupHoldPoint;

    private AudioSource[] audioSources;
    private bool[] previousAudioMuteStates;
    private bool[] previousAudioPlayingStates;

    private SpriteRenderer[] cupRenderers;
    private bool[] previousCupRendererStates;

    private Color previousLunaColor;
    private bool previousLunaRendererState;

    private bool playerInRange = false;
    private bool isSitting = false;
    private bool showPrompt = false;
    private bool promptHasBeenUsed = false;

    private float promptAlpha = 0f;
    private float nextInteractTime = 0f;
    private float exitTimer = 0f;

    private float currentCameraOffset = 0f;
    private float cameraOffsetVelocity = 0f;
    private float appliedCameraOffset = 0f;

    private Camera offsetCamera;
    private Vector3 lastAppliedCameraPosition;
    private bool cameraOffsetApplied = false;

    private readonly HashSet<Collider2D> playerColliders =
        new HashSet<Collider2D>();

    private static HidePlayerVisualsAndAudioOnE activeSittingInteraction;
    private static HidePlayerVisualsAndAudioOnE activeCameraInteraction;

    private CharacterCrouch suppressedCrouch;

    private class CrouchInputState
    {
        public bool originalAbilityPermitted;
        public int owners;
    }

    private static readonly Dictionary<CharacterCrouch, CrouchInputState>
        crouchInputStates = new Dictionary<CharacterCrouch, CrouchInputState>();

    private void SuppressCrouchInput()
    {
        if (suppressedCrouch != null || lunaObject == null)
            return;

        CharacterCrouch crouch =
            lunaObject.GetComponentInParent<CharacterCrouch>(true);

        if (crouch == null)
            crouch = lunaObject.GetComponentInChildren<CharacterCrouch>(true);

        if (crouch == null)
            return;

        if (!crouchInputStates.TryGetValue(crouch, out CrouchInputState state))
        {
            state = new CrouchInputState
            {
                originalAbilityPermitted = crouch.AbilityPermitted,
                owners = 0
            };
            crouchInputStates.Add(crouch, state);
        }

        state.owners++;
        suppressedCrouch = crouch;

        // If Down or S already activated crouch, clear that ability's state.
        Character character = crouch.GetComponentInParent<Character>(true);
        if (crouch.isActiveAndEnabled && state.originalAbilityPermitted &&
            character != null && character.MovementState != null)
        {
            var movementState = character.MovementState.CurrentState;
            if (movementState == CharacterStates.MovementStates.Crouching ||
                movementState == CharacterStates.MovementStates.Crawling)
            {
                crouch.ResetAbility();
            }
        }

        crouch.PermitAbility(false);
    }

    private void RestoreCrouchInput()
    {
        CharacterCrouch crouch = suppressedCrouch;
        suppressedCrouch = null;

        if (ReferenceEquals(crouch, null))
            return;

        if (!crouchInputStates.TryGetValue(crouch, out CrouchInputState state))
            return;

        state.owners--;
        if (state.owners > 0)
            return;

        if (crouch != null)
            crouch.PermitAbility(state.originalAbilityPermitted);

        crouchInputStates.Remove(crouch);
    }

    public bool BlocksSporeInput =>
        isActiveAndEnabled &&
        (isSitting || (playerInRange && lunaObject != null &&
         lunaMainSpriteRenderer != null && sittingSpriteRenderer != null));

    private void Awake()
    {
        mainCamera = Camera.main;

        sittingSpriteRenderer = GetComponent<SpriteRenderer>();

        if (sittingSpriteRenderer != null)
            sittingSpriteRenderer.enabled = false;

        CreatePromptUI();
        SetPromptAlpha(0f);
    }

    private void Update()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        RemoveAppliedCameraOffset();

        HandleGracefulExit();

        UpdatePromptPosition();
        UpdatePromptScale();

        showPrompt =
            playerInRange &&
            lunaObject != null &&
            !isSitting &&
            activeSittingInteraction == null &&
            !(showPromptOnlyOnce && promptHasBeenUsed);

        HandlePromptFade();

        if (isSitting && PlayerIsMoving())
        {
            ExitSittingState();
            return;
        }

        if (!playerInRange || lunaObject == null)
            return;

        if (Time.time < nextInteractTime)
            return;

        if (!Input.GetKeyDown(hideKey) &&
            !Input.GetKeyDown(secondaryHideKey))
            return;

        if (isSitting)
        {
            ExitSittingState();
        }
        else if (activeSittingInteraction == null)
        {
            EnterSittingState();
        }
    }

    private void LateUpdate()
    {
        if (isSitting)
            ForceSittingVisualState();

        UpdateSittingCamera();
        UpdatePromptPosition();
    }

    private void EnterSittingState()
    {
        if (lunaObject == null ||
            lunaMainSpriteRenderer == null ||
            sittingSpriteRenderer == null)
            return;

        if (activeSittingInteraction != null)
            return;

        CacheAudioAndTeacupStates();

        previousLunaColor = lunaMainSpriteRenderer.color;
        previousLunaRendererState = lunaMainSpriteRenderer.enabled;

        activeSittingInteraction = this;

        isSitting = true;
        promptHasBeenUsed = true;
        showPrompt = false;

        nextInteractTime = Time.time + interactCooldown;

        ForceSittingVisualState();
        ApplyAudioState(true);

        BeginSittingCamera();
    }

    private void ExitSittingState()
    {
        if (!isSitting)
            return;

        isSitting = false;

        if (sittingSpriteRenderer != null)
            sittingSpriteRenderer.enabled = false;

        if (lunaMainSpriteRenderer != null)
        {
            lunaMainSpriteRenderer.color = previousLunaColor;
            lunaMainSpriteRenderer.enabled = previousLunaRendererState;
        }

        RestoreTeacupVisuals();
        ApplyAudioState(false);

        if (activeSittingInteraction == this)
            activeSittingInteraction = null;

        showPrompt =
            playerInRange &&
            !(showPromptOnlyOnce && promptHasBeenUsed);

        nextInteractTime = Time.time + interactCooldown;
    }

    private void BeginSittingCamera()
    {
        if (!adjustCameraWhileSitting)
            return;

        if (activeCameraInteraction != null &&
            activeCameraInteraction != this)
        {
            activeCameraInteraction.ResetSittingCamera();
        }

        activeCameraInteraction = this;
    }

    private void UpdateSittingCamera()
    {
        if (isSitting &&
            adjustCameraWhileSitting &&
            activeCameraInteraction == null)
        {
            BeginSittingCamera();
        }

        if (activeCameraInteraction != this)
            return;

        Camera targetCamera =
            cameraOverride != null ? cameraOverride : mainCamera;

        if (targetCamera == null)
            return;

        float targetOffset =
            isSitting && adjustCameraWhileSitting
                ? sittingCameraYOffset
                : 0f;

        if (cameraTransitionDuration <= 0f)
        {
            currentCameraOffset = targetOffset;
            cameraOffsetVelocity = 0f;
        }
        else
        {
            currentCameraOffset = Mathf.SmoothDamp(
                currentCameraOffset,
                targetOffset,
                ref cameraOffsetVelocity,
                cameraTransitionDuration * 0.35f,
                Mathf.Infinity,
                Time.unscaledDeltaTime
            );
        }

        if (Mathf.Abs(currentCameraOffset - targetOffset) < 0.001f &&
            Mathf.Abs(cameraOffsetVelocity) < 0.01f)
        {
            currentCameraOffset = targetOffset;
            cameraOffsetVelocity = 0f;
        }

        RemoveAppliedCameraOffset();

        if (Mathf.Abs(currentCameraOffset) < 0.001f &&
            Mathf.Approximately(targetOffset, 0f))
        {
            currentCameraOffset = 0f;
            cameraOffsetVelocity = 0f;

            activeCameraInteraction = null;
            return;
        }

        Vector3 position = targetCamera.transform.position;

        position.y += currentCameraOffset;

        targetCamera.transform.position = position;

        offsetCamera = targetCamera;
        appliedCameraOffset = currentCameraOffset;
        lastAppliedCameraPosition = position;
        cameraOffsetApplied = true;
    }

    private void RemoveAppliedCameraOffset()
    {
        if (!cameraOffsetApplied)
            return;

        if (offsetCamera != null)
        {
            Vector3 position = offsetCamera.transform.position;

            // Remove our offset only if the camera controller
            // has not already replaced its vertical position.
            if (Mathf.Abs(
                position.y - lastAppliedCameraPosition.y
            ) < 0.001f)
            {
                position.y -= appliedCameraOffset;
                offsetCamera.transform.position = position;
            }
        }

        appliedCameraOffset = 0f;
        cameraOffsetApplied = false;
        offsetCamera = null;
    }

    private void ResetSittingCamera()
    {
        RemoveAppliedCameraOffset();

        currentCameraOffset = 0f;
        cameraOffsetVelocity = 0f;

        if (activeCameraInteraction == this)
            activeCameraInteraction = null;
    }

    private void ForceSittingVisualState()
    {
        if (sittingSpriteRenderer != null)
            sittingSpriteRenderer.enabled = true;

        if (lunaMainSpriteRenderer != null)
        {
            Color color = lunaMainSpriteRenderer.color;
            color.a = 0f;
            lunaMainSpriteRenderer.color = color;
        }

        if (cupRenderers != null)
        {
            for (int i = 0; i < cupRenderers.Length; i++)
            {
                if (cupRenderers[i] != null)
                    cupRenderers[i].enabled = false;
            }
        }

        if (audioSources != null)
        {
            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                    audioSources[i].mute = true;
            }
        }
    }

    private void CacheAudioAndTeacupStates()
    {
        audioSources =
            lunaObject.GetComponentsInChildren<AudioSource>(true);

        previousAudioMuteStates = new bool[audioSources.Length];
        previousAudioPlayingStates = new bool[audioSources.Length];

        for (int i = 0; i < audioSources.Length; i++)
        {
            if (audioSources[i] != null)
            {
                previousAudioMuteStates[i] = audioSources[i].mute;
                previousAudioPlayingStates[i] = audioSources[i].isPlaying;
            }
        }

        teacupHoldPoint = FindChildRecursive(
            lunaObject.transform,
            teacupHoldPointName
        );

        if (teacupHoldPoint != null)
        {
            cupRenderers =
                teacupHoldPoint.GetComponentsInChildren<SpriteRenderer>(true);

            previousCupRendererStates = new bool[cupRenderers.Length];

            for (int i = 0; i < cupRenderers.Length; i++)
            {
                if (cupRenderers[i] != null)
                    previousCupRendererStates[i] = cupRenderers[i].enabled;
            }
        }
        else
        {
            cupRenderers = null;
            previousCupRendererStates = null;
        }
    }

    private void ApplyAudioState(bool hideAudio)
    {
        if (audioSources == null)
            return;

        for (int i = 0; i < audioSources.Length; i++)
        {
            AudioSource source = audioSources[i];

            if (source == null)
                continue;

            if (hideAudio)
            {
                source.Pause();
                source.mute = true;
            }
            else
            {
                source.mute = previousAudioMuteStates[i];

                if (previousAudioPlayingStates[i])
                    source.UnPause();
            }
        }
    }

    private void RestoreTeacupVisuals()
    {
        if (cupRenderers == null ||
            previousCupRendererStates == null)
            return;

        for (int i = 0; i < cupRenderers.Length; i++)
        {
            if (cupRenderers[i] != null)
                cupRenderers[i].enabled = previousCupRendererStates[i];
        }
    }

    private bool PlayerIsMoving()
    {
        if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > movementDeadzone)
            return true;

        if (Input.GetAxisRaw("Vertical") > movementDeadzone)
            return true;

        if (Input.GetKey(KeyCode.LeftArrow)) return true;
        if (Input.GetKey(KeyCode.RightArrow)) return true;
        if (Input.GetKey(KeyCode.UpArrow)) return true;

        if (Input.GetKey(KeyCode.A)) return true;
        if (Input.GetKey(KeyCode.D)) return true;
        if (Input.GetKey(KeyCode.W)) return true;

        return false;
    }

    private bool CachePlayerReferences(Transform startingTransform)
    {
        Transform current = startingTransform;

        while (current != null)
        {
            if (current.name == lunaObjectName ||
                current.name == lunaObjectName + "(Clone)")
            {
                lunaObject = current.gameObject;

                lunaMainSpriteRenderer =
                    lunaObject.GetComponent<SpriteRenderer>();

                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private Transform FindChildRecursive(Transform parent, string childName)
    {
        if (parent == null)
            return null;

        if (parent.name == childName)
            return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform result = FindChildRecursive(
                parent.GetChild(i),
                childName
            );

            if (result != null)
                return result;
        }

        return null;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    private void RegisterPlayerCollider(Collider2D other)
    {
        if (!isActiveAndEnabled)
            return;

        if (other == null || other.name != requiredColliderName)
            return;

        if (lunaObject == null)
        {
            if (!CachePlayerReferences(other.transform))
                return;
        }

        if (!other.transform.IsChildOf(lunaObject.transform))
            return;

        playerColliders.Add(other);
        SuppressCrouchInput();

        playerInRange = true;
        exitTimer = 0f;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!playerColliders.Remove(other))
            return;

        if (playerColliders.Count == 0)
        {
            playerInRange = false;
            showPrompt = false;
            exitTimer = exitGraceTime;

            if (exitGraceTime <= 0f)
                CompleteExit();
        }
    }

    private void HandleGracefulExit()
    {
        playerColliders.RemoveWhere(collider =>
            collider == null ||
            !collider.enabled ||
            !collider.gameObject.activeInHierarchy
        );

        if (playerColliders.Count > 0)
        {
            playerInRange = true;
            exitTimer = 0f;
            return;
        }

        if (playerInRange)
        {
            playerInRange = false;
            exitTimer = exitGraceTime;

            if (exitGraceTime <= 0f)
            {
                CompleteExit();
                return;
            }
        }

        if (exitTimer <= 0f)
            return;

        exitTimer -= Time.deltaTime;

        if (exitTimer <= 0f)
            CompleteExit();
    }

    private void CompleteExit()
    {
        playerInRange = false;
        showPrompt = false;
        exitTimer = 0f;

        if (isSitting)
            ExitSittingState();

        RestoreCrouchInput();

        lunaObject = null;
        lunaMainSpriteRenderer = null;
        teacupHoldPoint = null;
    }

    private void CreatePromptUI()
    {
        GameObject canvasObject = new GameObject("InteractPromptCanvas");

        promptCanvas = canvasObject.AddComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        promptCanvas.sortingOrder = 500;

        canvasObject.AddComponent<CanvasScaler>();
        canvasObject.AddComponent<GraphicRaycaster>();

        GameObject imageObject = new GameObject("InteractPromptImage");
        imageObject.transform.SetParent(canvasObject.transform, false);

        interactPromptImage = imageObject.AddComponent<Image>();
        interactPromptImage.sprite = interactPromptSprite;
        interactPromptImage.preserveAspect = true;
        interactPromptImage.raycastTarget = false;

        interactPromptRect =
            interactPromptImage.GetComponent<RectTransform>();

        interactPromptRect.anchorMin = new Vector2(0.5f, 0.5f);
        interactPromptRect.anchorMax = new Vector2(0.5f, 0.5f);
        interactPromptRect.pivot = new Vector2(0.5f, 0.5f);
        interactPromptRect.sizeDelta = new Vector2(64f, 64f);
    }

    private void UpdatePromptPosition()
    {
        if (interactPromptRect == null || mainCamera == null)
            return;

        Vector3 worldPos = transform.position + promptWorldOffset;
        Vector3 screenPos = mainCamera.WorldToScreenPoint(worldPos);

        interactPromptRect.position = screenPos;
    }

    private void UpdatePromptScale()
    {
        if (interactPromptRect != null)
            interactPromptRect.localScale = Vector3.one * promptScale;
    }

    private void HandlePromptFade()
    {
        float targetAlpha = showPrompt ? 1f : 0f;

        promptAlpha = Mathf.MoveTowards(
            promptAlpha,
            targetAlpha,
            Time.deltaTime * promptFadeSpeed
        );

        SetPromptAlpha(promptAlpha);
    }

    private void SetPromptAlpha(float alpha)
    {
        if (interactPromptImage == null)
            return;

        Color color = interactPromptImage.color;
        color.a = alpha;
        interactPromptImage.color = color;
    }

    private void OnDisable()
    {
        if (isSitting)
            ExitSittingState();

        ResetSittingCamera();
        RestoreCrouchInput();

        playerColliders.Clear();

        playerInRange = false;
        showPrompt = false;
        exitTimer = 0f;
        promptAlpha = 0f;

        lunaObject = null;
        lunaMainSpriteRenderer = null;

        SetPromptAlpha(0f);
    }

    private void OnDestroy()
    {
        ResetSittingCamera();
        RestoreCrouchInput();

        if (activeSittingInteraction == this)
            activeSittingInteraction = null;

        if (promptCanvas != null)
            Destroy(promptCanvas.gameObject);
    }
}