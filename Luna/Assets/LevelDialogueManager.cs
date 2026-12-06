using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using PixelCrushers.DialogueSystem;

public class LevelDialogueManager : MonoBehaviour
{
    [Header("Player Save/Load")]
    public string playerTag = "Player";
    public bool loadSavedPositionOnStart = true;

    [Header("Dialogue Persistence")]
    public bool persistDialogueState = true;
    public string saveKeyPrefix = "LDM_";

    [Header("Conversation Cancellation")]
    public bool cancelConversationOnSceneChange = true;
    public bool cancelConversationWhenWalkingAway = true;
    public float defaultCancelDistance = 2.5f;

    [Header("Prompt Refresh")]
    [SerializeField] private int dialogueStateVersion = 0;

    public enum ConditionType
    {
        ConversationPlayed,
        ConversationNotPlayed,
        ConversationTerminated,
        ConversationNotTerminated,
        GameObjectActive,
        GameObjectInactive,
        SpriteRendererEnabled,
        SpriteRendererDisabled,
        LuaVariableBoolTrue,
        LuaVariableBoolFalse,
        GameObjectDestroyed,
        GameObjectInactiveOrDestroyed,
        HasDescendantWithTag,
        HasNoDescendantWithTag,
        PlayerHasDescendantWithTag,
        PlayerHasNoDescendantWithTag
    }

    public enum EffectTargetType
    {
        GameObject,
        SpriteRenderer,
        CanvasGroup,
        Component
    }

    public enum EffectActionType
    {
        SetGameObjectActiveTrue,
        SetGameObjectActiveFalse,
        SetSpriteRendererEnabledTrue,
        SetSpriteRendererEnabledFalse,
        SetCanvasGroupAlpha,
        FadeCanvasGroupAlpha,
        SetCanvasGroupInteractable,
        SetCanvasGroupBlocksRaycasts,
        MoveGameObjectByX,
        SetComponentEnabledTrue,
        SetComponentEnabledFalse
    }

    public enum EffectTiming
    {
        OnConversationStart,
        OnConversationEnd
    }

    public enum SpriteFlipMode
    {
        None,
        TargetSpriteOnly,
        DescendantSpritesOnly,
        TargetAndDescendantSprites
    }

    public enum FacingDirection
    {
        Left,
        Right
    }

    [Serializable]
    public class DialogueCondition
    {
        public ConditionType conditionType;

        [Tooltip("Conversation entry ID, Lua variable name, or descendant tag.")]
        public string stringValue;

        public GameObject targetObject;
        public SpriteRenderer targetSpriteRenderer;

        public bool includeInactiveDescendants = false;
    }

    [Serializable]
    public class DialogueEffect
    {
        public EffectTargetType targetType =
            EffectTargetType.GameObject;

        public EffectTiming timing =
            EffectTiming.OnConversationStart;

        public EffectActionType actionType =
            EffectActionType.SetGameObjectActiveTrue;

        public bool allowRepeatTrigger = false;

        [Min(0f)]
        public float delay = 0f;

        [Min(0f)]
        [Tooltip("Fade time for GameObject and SpriteRenderer toggles. Zero is immediate.")]
        public float toggleFadeDuration = 0f;

        public Component targetComponent;

        public GameObject targetObject;
        public SpriteRenderer targetSpriteRenderer;

        public CanvasGroup targetCanvasGroup;

        [Range(0f, 1f)]
        public float targetAlpha = 1f;

        [Min(0f)]
        public float fadeDuration = 1f;

        public bool canvasGroupInteractable = true;
        public bool canvasGroupBlocksRaycasts = true;

        [Tooltip("Negative moves left. Positive moves right. Distance is in world units.")]
        public float xDistance = 0f;

        [Min(0.01f)]
        public float movementSpeed = 1.5f;

        [Min(0f)]
        public float movementEaseDuration = 0.15f;

        public SpriteFlipMode spriteFlipMode =
            SpriteFlipMode.None;

        public FacingDirection defaultFacingDirection =
            FacingDirection.Right;

        public bool includeInactiveSprites = false;

        public bool switchSpriteWhileMoving = false;

        [Tooltip("Optional. Automatically finds a SpriteRenderer if left empty.")]
        public SpriteRenderer walkingSpriteRenderer;

        public Sprite walkingSprite;
        public bool restoreOriginalSpriteOnArrival = true;
        public Sprite arrivalSprite;

        public bool enableWalkingBob = false;

        [Tooltip("Optional visual child to bob. Automatically uses the walking sprite's transform if suitable.")]
        public Transform walkingBobTarget;

        [Range(0f, 0.15f)]
        public float bobHeight = 0.035f;

        [Range(0.5f, 3f)]
        public float stepsPerSecond = 2f;

        public Animator walkingAnimator;
        public string walkingBoolParameter = "isWalking";

        public bool deactivateOnArrival = false;

        public bool useCustomInteractionFeedback = false;
        public GameObject customInteractionFeedbackTarget;

        public bool playSFX = false;
        public AudioClip sfxClip;

        [Range(0f, 1f)]
        public float sfxVolume = 1f;

        public bool spatializeSFX = false;
    }

    [Serializable]
    public class DialogueEntry
    {
        [Header("Identity")]
        public string entryID;
        public string actorID;
        public string conversationTitle;

        [Header("Flow")]
        public int order = 0;
        public bool repeatable = false;
        public bool isFallback = false;
        public bool markPlayedAfterStart = false;

        [Header("Availability Conditions")]
        public List<DialogueCondition> conditions =
            new List<DialogueCondition>();

        [Header("Immediate Play")]
        public bool playImmediatelyWhenAvailable = false;
        public Transform immediateConversantOverride;

        [Header("End Conditions")]
        public bool endWhenConditionsMet = false;

        public List<DialogueCondition> endConditions =
            new List<DialogueCondition>();

        public bool terminateOnConditionalEnd = false;

        [Header("Cancellation")]
        public bool cancelIfPlayerWalksAway = true;
        public float cancelDistanceOverride = 0f;

        [Header("Termination")]
        public bool terminateWhenConditionsMet = false;

        public List<DialogueCondition> terminationConditions =
            new List<DialogueCondition>();

        [Header("Triggered Effects")]
        public List<DialogueEffect> effects =
            new List<DialogueEffect>();
    }

    [Serializable]
    public class PromptState
    {
        public bool showPrompt;
        public float alpha;
        public DialogueEntry entry;

        public PromptState(
            bool showPrompt,
            float alpha,
            DialogueEntry entry)
        {
            this.showPrompt = showPrompt;
            this.alpha = alpha;
            this.entry = entry;
        }
    }

    [Header("Dialogue Entries For This Level")]
    public List<DialogueEntry> entries =
        new List<DialogueEntry>();

    [Header("Prompt Settings")]
    [Range(0f, 1f)]
    public float repeatedFallbackAlpha = 0.4f;

    [Header("Motion Accessibility")]
    [Tooltip("Disables all walking bob effects without disabling horizontal movement.")]
    public bool reduceMotion = false;

    [Header("Debug")]
    public bool debugLogging = false;

    public static event Action OnDialogueStateChanged;

    public int DialogueStateVersion => dialogueStateVersion;

    private DialogueEntry activeEntry;

    private bool activeEntryWasAlreadyPlayed = false;
    private bool activeConversationWasCancelled = false;
    private bool isStartingConversation = false;
    private bool isEndingConversation = false;
    private bool isFinalizingConversation = false;
    private bool initialized = false;
    private bool updatingTerminationStates = false;
    private bool pendingDialogueStateNotification = false;

    private Transform activePlayerTransform;
    private Transform activeConversantTransform;
    private string activeActorID;

    private Vector2 conversationStartPlayerPosition;
    private float conversationStartDistance;
    private bool playerReachedCancelRange;
    private const float WalkAwayTolerance = 0.15f;

    private Transform cachedPlayerTransform;

    private DialogueSystemController subscribedDialogueManager;

    private readonly Dictionary<string, bool> lastAvailabilityByEntryID =
        new Dictionary<string, bool>();

    private readonly HashSet<string> pendingImmediateEntries =
        new HashSet<string>();

    private readonly HashSet<string> warnedMissingConversants =
        new HashSet<string>();

    private readonly HashSet<string> warnedInvalidTags =
        new HashSet<string>();

    private readonly Dictionary<CanvasGroup, Coroutine> activeFades =
        new Dictionary<CanvasGroup, Coroutine>();

    private class VisibilityFade
    {
        public Coroutine coroutine;
        public readonly Dictionary<SpriteRenderer, float> spriteAlphas =
            new Dictionary<SpriteRenderer, float>();
        public CanvasGroup canvasGroup;
        public float canvasAlpha;
    }

    private readonly Dictionary<UnityEngine.Object, VisibilityFade> visibilityFades =
        new Dictionary<UnityEngine.Object, VisibilityFade>();

    private class MovementState
    {
        public Coroutine coroutine;

        public Animator animator;
        public string walkingParameter;

        public SpriteRenderer spriteRenderer;
        public Sprite originalSprite;
        public bool spriteWasSwitched;

        public Transform bobTarget;
        public Vector3 originalBobLocalPosition;

        public bool restoreOriginalSprite;
        public Sprite arrivalSprite;
    }

    private readonly Dictionary<GameObject, MovementState> activeMovements =
        new Dictionary<GameObject, MovementState>();

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;

        SubscribeToDialogueManager();
    }

    private void Start()
    {
        RestoreDialogueStateToLua();
        CachePlayerTransform();
        InitializeAvailabilityTracking();

        initialized = true;

        if (loadSavedPositionOnStart)
            StartCoroutine(LoadSavedPositionRoutine());

        Log("Level Dialogue Manager initialized.");
    }

    private void OnDisable()
    {
        if (subscribedDialogueManager != null)
        {
            subscribedDialogueManager.conversationEnded -=
                OnConversationEnded;
        }

        subscribedDialogueManager = null;

        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        StopAllCoroutines();

        foreach (MovementState movement in activeMovements.Values)
        {
            CleanupMovement(movement, false);
        }

        activeMovements.Clear();
        activeFades.Clear();

        foreach (VisibilityFade fade in visibilityFades.Values)
            RestoreVisibilityAlpha(fade);

        visibilityFades.Clear();
    }

    private void Update()
    {
        SubscribeToDialogueManager();

        if (!initialized)
            return;

        CachePlayerTransform();

        RecoverFinishedConversation();
        UpdateTerminationStates();
        UpdateActiveConversationEndConditions();
        UpdateActiveConversationCancellation();

        RefreshAvailabilityTracking();
        UpdateImmediatePlayEntries();
    }

    private void SubscribeToDialogueManager()
    {
        DialogueSystemController currentManager =
            DialogueManager.instance;

        if (subscribedDialogueManager == currentManager)
            return;

        if (subscribedDialogueManager != null)
        {
            subscribedDialogueManager.conversationEnded -=
                OnConversationEnded;
        }

        subscribedDialogueManager = currentManager;

        if (subscribedDialogueManager != null)
        {
            subscribedDialogueManager.conversationEnded -=
                OnConversationEnded;

            subscribedDialogueManager.conversationEnded +=
                OnConversationEnded;
        }
    }

    private void CachePlayerTransform()
    {
        if (cachedPlayerTransform != null &&
            cachedPlayerTransform.gameObject.activeInHierarchy)
            return;

        GameObject player =
            GameObject.FindGameObjectWithTag(playerTag);

        cachedPlayerTransform =
            player != null ? player.transform : null;
    }

    private void InitializeAvailabilityTracking()
    {
        lastAvailabilityByEntryID.Clear();
        pendingImmediateEntries.Clear();
        warnedMissingConversants.Clear();

        if (entries == null)
            return;

        foreach (DialogueEntry entry in entries)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.entryID))
                continue;

            lastAvailabilityByEntryID[entry.entryID] = false;
        }
    }

    private void RefreshAvailabilityTracking()
    {
        if (entries == null)
            return;

        bool stateChanged = false;

        foreach (DialogueEntry entry in entries)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.entryID))
                continue;

            bool nowAvailable =
                IsEntryAvailableForSelection(entry);

            bool wasAvailable =
                lastAvailabilityByEntryID.TryGetValue(
                    entry.entryID,
                    out bool previous
                ) && previous;

            lastAvailabilityByEntryID[entry.entryID] =
                nowAvailable;

            if (nowAvailable != wasAvailable)
                stateChanged = true;

            if (!nowAvailable)
            {
                pendingImmediateEntries.Remove(entry.entryID);
                continue;
            }

            if (!entry.playImmediatelyWhenAvailable)
            {
                pendingImmediateEntries.Remove(entry.entryID);
                continue;
            }

            if (!wasAvailable && activeEntry != entry)
            {
                pendingImmediateEntries.Add(entry.entryID);

                Log($"Entry '{entry.entryID}' became available.");
            }
        }

        if (stateChanged)
            NotifyDialogueStateChanged();
    }

    private void UpdateImmediatePlayEntries()
    {
        if (entries == null ||
            pendingImmediateEntries.Count == 0)
            return;

        if (DialogueManager.instance == null ||
            DialogueManager.isConversationActive ||
            activeEntry != null ||
            isEndingConversation ||
            isFinalizingConversation)
            return;

        if (cachedPlayerTransform == null)
            return;

        foreach (DialogueEntry entry in entries.OrderBy(
            e => e != null ? e.order : int.MaxValue))
        {
            if (entry == null)
                continue;

            if (!pendingImmediateEntries.Contains(entry.entryID))
                continue;

            if (!IsEntryAvailableForSelection(entry))
            {
                pendingImmediateEntries.Remove(entry.entryID);
                continue;
            }

            if (entry.immediateConversantOverride == null)
            {
                if (warnedMissingConversants.Add(entry.entryID))
                {
                    LogWarning(
                        $"Immediate conversation '{entry.entryID}' " +
                        "requires a conversant transform."
                    );
                }

                continue;
            }

            bool started = TryStartConversationByEntryID(
                entry.entryID,
                cachedPlayerTransform,
                entry.immediateConversantOverride
            );

            if (started)
            {
                pendingImmediateEntries.Remove(entry.entryID);
                return;
            }
        }
    }

    private void UpdateActiveConversationEndConditions()
    {
        if (activeEntry == null ||
            !DialogueManager.isConversationActive ||
            isEndingConversation ||
            isFinalizingConversation)
            return;

        if (!activeEntry.endWhenConditionsMet)
            return;

        if (activeEntry.endConditions == null ||
            activeEntry.endConditions.Count == 0)
            return;

        if (!AreAllConditionsMet(activeEntry.endConditions))
            return;

        DialogueEntry endingEntry = activeEntry;

        Log($"End conditions met for '{endingEntry.entryID}'.");

        if (endingEntry.terminateOnConditionalEnd)
            MarkTerminated(endingEntry.entryID);

        EndActiveConversation();
    }

    public void EndActiveConversation()
    {
        if (activeEntry == null ||
            isStartingConversation ||
            isEndingConversation ||
            isFinalizingConversation)
            return;

        activeConversationWasCancelled = false;
        StopActiveConversationInternal();
    }

    public void CancelActiveConversation(string reason)
    {
        if (activeEntry == null ||
            isStartingConversation ||
            isEndingConversation ||
            isFinalizingConversation)
            return;

        Log($"Cancelling conversation. Reason: {reason}");

        activeConversationWasCancelled = true;
        StopActiveConversationInternal();
    }

    private void StopActiveConversationInternal()
    {
        if (isEndingConversation)
            return;

        isEndingConversation = true;

        try
        {
            if (DialogueManager.isConversationActive)
                DialogueManager.StopConversation();

            if (!DialogueManager.isConversationActive &&
                activeEntry != null)
            {
                FinalizeActiveConversation();
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning(
                "[LevelDialogueManager] StopConversation failed: " +
                ex.Message
            );
        }
        finally
        {
            isEndingConversation = false;
            if (pendingDialogueStateNotification)
                NotifyDialogueStateChanged();
        }
    }

    private bool ShouldTerminateEntry(DialogueEntry entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.entryID))
            return false;

        // Permanent termination applies even when the conversation is idle.
        if (entry.terminateWhenConditionsMet &&
            entry.terminationConditions != null &&
            entry.terminationConditions.Count > 0 &&
            AreAllConditionsMet(entry.terminationConditions))
            return true;

        // A conditional end that is explicitly permanent must also prevent
        // the obsolete conversation from being started again.
        return entry.endWhenConditionsMet &&
            entry.terminateOnConditionalEnd &&
            entry.endConditions != null &&
            entry.endConditions.Count > 0 &&
            AreAllConditionsMet(entry.endConditions);
    }

    private void RecoverFinishedConversation()
    {
        if (activeEntry != null &&
            !isStartingConversation &&
            !isEndingConversation &&
            !isFinalizingConversation &&
            DialogueManager.instance != null &&
            !DialogueManager.isConversationActive)
        {
            FinalizeActiveConversation();
        }
    }

    private void UpdateTerminationStates()
    {
        if (!initialized || entries == null ||
            updatingTerminationStates || isStartingConversation ||
            isEndingConversation || isFinalizingConversation)
            return;

        updatingTerminationStates = true;
        try
        {
            // Re-evaluate dependent terminations before publishing a prompt.
            // Each additional pass can only permanently retire more entries.
            bool changed;
            int passes = 0;
            do
            {
                changed = false;
                foreach (DialogueEntry entry in entries)
                {
                    if (entry == null ||
                        string.IsNullOrWhiteSpace(entry.entryID))
                        continue;

                    if (!HasBeenTerminated(entry.entryID) &&
                        ShouldTerminateEntry(entry))
                    {
                        MarkTerminated(entry.entryID);
                        changed = true;
                        Log($"Permanently terminated '{entry.entryID}'.");
                    }

                    // Also handle termination set externally through Lua or
                    // MarkTerminated, not just termination detected here.
                    if (activeEntry == entry &&
                        HasBeenTerminated(entry.entryID))
                    {
                        EndActiveConversation();
                    }
                }
                passes++;
            }
            while (changed && passes <= entries.Count);
        }
        finally
        {
            updatingTerminationStates = false;
            if (pendingDialogueStateNotification)
                NotifyDialogueStateChanged();
        }
    }

    private void UpdateActiveConversationCancellation()
    {
        if (!cancelConversationWhenWalkingAway)
            return;

        if (!DialogueManager.isConversationActive ||
            activeEntry == null ||
            isEndingConversation)
            return;

        if (!activeEntry.cancelIfPlayerWalksAway)
            return;

        if (activePlayerTransform == null ||
            activeConversantTransform == null)
            return;

        float allowedDistance =
            activeEntry.cancelDistanceOverride > 0f
                ? activeEntry.cancelDistanceOverride
                : defaultCancelDistance;

        float distance = Vector2.Distance(
            activePlayerTransform.position,
            activeConversantTransform.position
        );

        // A seat or interaction trigger can legitimately be farther away
        // than the configured cancellation radius when dialogue begins.
        // Do not interpret the starting distance as walking away.
        if (distance <= allowedDistance)
        {
            playerReachedCancelRange = true;
            return;
        }

        float cancellationDistance = playerReachedCancelRange
            ? allowedDistance
            : Mathf.Max(allowedDistance, conversationStartDistance);

        float playerDisplacement = Vector2.Distance(
            conversationStartPlayerPosition,
            activePlayerTransform.position
        );

        if (playerDisplacement >= WalkAwayTolerance &&
            distance > cancellationDistance + WalkAwayTolerance)
        {
            CancelActiveConversation(
                $"Player walked away from '{activeEntry.entryID}'. " +
                $"Distance={distance:F2}, starting distance={conversationStartDistance:F2}."
            );
        }
    }

    private void OnActiveSceneChanged(
        Scene oldScene,
        Scene newScene)
    {
        if (!cancelConversationOnSceneChange)
            return;

        if (activeEntry != null &&
            DialogueManager.isConversationActive)
        {
            CancelActiveConversation(
                $"Scene changed from '{oldScene.name}' " +
                $"to '{newScene.name}'."
            );
        }
    }

    private void OnSceneLoaded(
        Scene scene,
        LoadSceneMode mode)
    {
        if (!cancelConversationOnSceneChange)
            return;

        if (activeEntry != null &&
            DialogueManager.isConversationActive)
        {
            CancelActiveConversation(
                $"Scene '{scene.name}' loaded."
            );
        }
    }

    public PromptState GetPromptState(string actorID)
    {
        RecoverFinishedConversation();
        UpdateTerminationStates();

        if (string.IsNullOrWhiteSpace(actorID) ||
            entries == null)
        {
            return new PromptState(false, 0f, null);
        }

        List<DialogueEntry> actorEntries = entries
            .Where(e => e != null && e.actorID == actorID)
            .OrderBy(e => e.order)
            .ToList();

        DialogueEntry fallbackCandidate = null;

        foreach (DialogueEntry entry in actorEntries)
        {
            if (!IsEntryAvailableForSelection(entry))
                continue;

            if (entry.isFallback)
            {
                if (fallbackCandidate == null)
                    fallbackCandidate = entry;

                continue;
            }

            return new PromptState(true, 1f, entry);
        }

        if (fallbackCandidate != null)
        {
            bool fallbackPlayed =
                HasBeenPlayed(fallbackCandidate.entryID);

            float alpha = fallbackPlayed
                ? repeatedFallbackAlpha
                : 1f;

            return new PromptState(
                true,
                alpha,
                fallbackCandidate
            );
        }

        return new PromptState(false, 0f, null);
    }

    public bool TryStartConversation(
        string actorID,
        Transform playerTransform,
        Transform conversantTransform)
    {
        // Tea owns E while Luna is on a lilypad or holding a cup.
        if (Input.GetKeyDown(KeyCode.E) && TeaStateManager.BlocksInteractionInput)
            return false;

        RecoverFinishedConversation();
        UpdateTerminationStates();

        if (DialogueManager.instance == null ||
            DialogueManager.isConversationActive ||
            activeEntry != null ||
            isEndingConversation ||
            isFinalizingConversation)
            return false;

        PromptState state = GetPromptState(actorID);

        if (!state.showPrompt || state.entry == null)
            return false;

        return StartEntryInternal(
            state.entry,
            actorID,
            playerTransform,
            conversantTransform
        );
    }

    public bool TryStartConversationByEntryID(
        string entryID,
        Transform playerTransform = null,
        Transform conversantTransform = null)
    {
        RecoverFinishedConversation();
        UpdateTerminationStates();

        if (DialogueManager.instance == null ||
            DialogueManager.isConversationActive ||
            activeEntry != null ||
            isEndingConversation ||
            isFinalizingConversation)
            return false;

        if (string.IsNullOrWhiteSpace(entryID) ||
            entries == null)
            return false;

        DialogueEntry entry = entries.FirstOrDefault(
            e => e != null && e.entryID == entryID
        );

        if (entry == null)
        {
            LogWarning($"Could not find entry '{entryID}'.");
            return false;
        }

        if (!IsEntryAvailableForSelection(entry))
            return false;

        CachePlayerTransform();

        Transform resolvedPlayer =
            playerTransform != null
                ? playerTransform
                : cachedPlayerTransform;

        Transform resolvedConversant =
            conversantTransform != null
                ? conversantTransform
                : entry.immediateConversantOverride;

        if (resolvedPlayer == null ||
            resolvedConversant == null)
        {
            LogWarning(
                $"Cannot start '{entryID}'. " +
                "Player or conversant is missing."
            );

            return false;
        }

        return StartEntryInternal(
            entry,
            entry.actorID,
            resolvedPlayer,
            resolvedConversant
        );
    }

    private bool StartEntryInternal(
        DialogueEntry entry,
        string actorID,
        Transform playerTransform,
        Transform conversantTransform)
    {
        if (entry == null ||
            playerTransform == null ||
            conversantTransform == null)
            return false;

        if (!IsEntryAvailableForSelection(entry))
            return false;

        if (DialogueManager.isConversationActive ||
            activeEntry != null ||
            isEndingConversation ||
            isFinalizingConversation)
            return false;

        SubscribeToDialogueManager();

        activeEntry = entry;

        activeEntryWasAlreadyPlayed =
            HasBeenPlayed(entry.entryID);

        activeConversationWasCancelled = false;

        activePlayerTransform = playerTransform;
        activeConversantTransform = conversantTransform;
        activeActorID = actorID;

        conversationStartPlayerPosition = playerTransform.position;
        conversationStartDistance = Vector2.Distance(
            playerTransform.position,
            conversantTransform.position
        );
        float allowedDistance = entry.cancelDistanceOverride > 0f
            ? entry.cancelDistanceOverride
            : defaultCancelDistance;
        playerReachedCancelRange = conversationStartDistance <= allowedDistance;

        bool wasAlreadyPlayed =
            activeEntryWasAlreadyPlayed;

        Log(
            $"Starting '{entry.conversationTitle}'. " +
            $"Entry ID: '{entry.entryID}'."
        );

        isStartingConversation = true;

        try
        {
            ApplyEffects(
                entry,
                EffectTiming.OnConversationStart,
                wasAlreadyPlayed
            );

            DialogueManager.StartConversation(
                entry.conversationTitle,
                playerTransform,
                conversantTransform
            );
        }
        catch (Exception ex)
        {
            Debug.LogWarning(
                $"[LevelDialogueManager] Could not start " +
                $"'{entry.entryID}': {ex.Message}"
            );

            ClearActiveConversationState();
            isStartingConversation = false;
            NotifyDialogueStateChanged();

            return false;
        }
        finally
        {
            isStartingConversation = false;
        }

        if (!DialogueManager.isConversationActive)
        {
            ClearActiveConversationState();

            LogWarning(
                $"Conversation '{entry.entryID}' did not start."
            );

            NotifyDialogueStateChanged();
            return false;
        }

        pendingImmediateEntries.Remove(entry.entryID);

        if (entry.markPlayedAfterStart)
            MarkPlayed(entry.entryID);

        NotifyDialogueStateChanged();

        return true;
    }

    public bool AreConditionsMet(DialogueEntry entry)
    {
        if (entry == null)
            return false;

        return AreAllConditionsMet(entry.conditions);
    }

    public bool AreAllConditionsMet(
        List<DialogueCondition> conditions)
    {
        if (conditions == null || conditions.Count == 0)
            return true;

        foreach (DialogueCondition condition in conditions)
        {
            if (!EvaluateCondition(condition))
                return false;
        }

        return true;
    }

    private bool EvaluateCondition(DialogueCondition condition)
    {
        if (condition == null)
            return false;

        switch (condition.conditionType)
        {
            case ConditionType.ConversationPlayed:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    HasBeenPlayed(condition.stringValue);

            case ConditionType.ConversationNotPlayed:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    !HasBeenPlayed(condition.stringValue);

            case ConditionType.ConversationTerminated:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    HasBeenTerminated(condition.stringValue);

            case ConditionType.ConversationNotTerminated:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    !HasBeenTerminated(condition.stringValue);

            case ConditionType.GameObjectActive:

                return
                    condition.targetObject != null &&
                    condition.targetObject.activeInHierarchy;

            case ConditionType.GameObjectInactive:

                return
                    condition.targetObject != null &&
                    !condition.targetObject.activeInHierarchy;

            case ConditionType.GameObjectDestroyed:

                return
                    !ReferenceEquals(condition.targetObject, null) &&
                    condition.targetObject == null;

            case ConditionType.GameObjectInactiveOrDestroyed:

                if (ReferenceEquals(condition.targetObject, null))
                    return false;

                return
                    condition.targetObject == null ||
                    !condition.targetObject.activeInHierarchy;

            case ConditionType.SpriteRendererEnabled:

                return
                    condition.targetSpriteRenderer != null &&
                    condition.targetSpriteRenderer.enabled;

            case ConditionType.SpriteRendererDisabled:

                return
                    condition.targetSpriteRenderer != null &&
                    !condition.targetSpriteRenderer.enabled;

            case ConditionType.LuaVariableBoolTrue:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    DialogueLua.GetVariable(condition.stringValue).asBool;

            case ConditionType.LuaVariableBoolFalse:

                return
                    !string.IsNullOrWhiteSpace(condition.stringValue) &&
                    !DialogueLua.GetVariable(condition.stringValue).asBool;

            case ConditionType.HasDescendantWithTag:

                return EvaluateDescendantCondition(
                    condition.targetObject != null
                        ? condition.targetObject.transform
                        : null,
                    condition,
                    true
                );

            case ConditionType.HasNoDescendantWithTag:

                return EvaluateDescendantCondition(
                    condition.targetObject != null
                        ? condition.targetObject.transform
                        : null,
                    condition,
                    false
                );

            case ConditionType.PlayerHasDescendantWithTag:

                CachePlayerTransform();

                return EvaluateDescendantCondition(
                    cachedPlayerTransform,
                    condition,
                    true
                );

            case ConditionType.PlayerHasNoDescendantWithTag:

                CachePlayerTransform();

                return EvaluateDescendantCondition(
                    cachedPlayerTransform,
                    condition,
                    false
                );
        }

        return false;
    }

    private bool EvaluateDescendantCondition(
        Transform parent,
        DialogueCondition condition,
        bool requireDescendant)
    {
        if (parent == null ||
            string.IsNullOrWhiteSpace(condition.stringValue))
            return false;

        string requiredTag = condition.stringValue;

        if (warnedInvalidTags.Contains(requiredTag))
            return false;

        try
        {
            parent.CompareTag(requiredTag);

            bool hasDescendant = HasDescendantWithTag(
                parent,
                requiredTag,
                condition.includeInactiveDescendants
            );

            return hasDescendant == requireDescendant;
        }
        catch (UnityException)
        {
            if (warnedInvalidTags.Add(requiredTag))
            {
                Debug.LogWarning(
                    $"[LevelDialogueManager] Tag '{requiredTag}' " +
                    "is not defined in Unity's Tags and Layers."
                );
            }

            return false;
        }
    }

    private bool HasDescendantWithTag(
        Transform parent,
        string requiredTag,
        bool includeInactive)
    {
        if (parent == null)
            return false;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child == null)
                continue;

            if (!includeInactive &&
                !child.gameObject.activeInHierarchy)
                continue;

            if (child.CompareTag(requiredTag))
                return true;

            if (HasDescendantWithTag(
                child,
                requiredTag,
                includeInactive))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsEntryAvailableForSelection(DialogueEntry entry)
    {
        if (entry == null ||
            string.IsNullOrWhiteSpace(entry.entryID))
            return false;

        if (!EntryExistsInDatabase(entry))
            return false;

        if (HasBeenTerminated(entry.entryID) || ShouldTerminateEntry(entry))
            return false;

        if (!AreConditionsMet(entry))
            return false;

        bool played = HasBeenPlayed(entry.entryID);

        if (!entry.repeatable && played)
            return false;

        return true;
    }

    private void ApplyEffects(
        DialogueEntry entry,
        EffectTiming timing,
        bool wasAlreadyPlayed)
    {
        if (entry == null ||
            entry.effects == null ||
            entry.effects.Count == 0)
            return;

        foreach (DialogueEffect effect in entry.effects)
        {
            if (effect == null)
                continue;

            if (effect.timing != timing)
                continue;

            if (wasAlreadyPlayed &&
                !effect.allowRepeatTrigger)
                continue;

            if (effect.delay > 0f)
                StartCoroutine(ApplyDelayedEffect(effect, entry.entryID));
            else
                ApplySingleEffect(effect, entry.entryID);
        }
    }

    private IEnumerator ApplyDelayedEffect(DialogueEffect effect, string entryID)
    {
        yield return new WaitForSeconds(effect.delay);
        ApplySingleEffect(effect, entryID);
    }

    private void ApplySingleEffect(
        DialogueEffect effect,
        string entryID)
    {
        if (effect == null)
            return;

        if (effect.useCustomInteractionFeedback &&
            effect.customInteractionFeedbackTarget != null)
        {
            CustomInteractionFeedback feedback =
                effect.customInteractionFeedbackTarget
                    .GetComponent<CustomInteractionFeedback>();

            if (feedback != null)
            {
                effect.customInteractionFeedbackTarget
                    .SetActive(true);

                feedback.RefreshDisplay();

                Log(
                    $"Triggered interaction feedback " +
                    $"for '{entryID}'."
                );
            }
        }

        switch (effect.actionType)
        {
            case EffectActionType.SetGameObjectActiveTrue:
            case EffectActionType.SetGameObjectActiveFalse:
                StartVisibilityToggle(effect.targetObject, null,
                    effect.actionType == EffectActionType.SetGameObjectActiveTrue,
                    effect.toggleFadeDuration);
                break;

            case EffectActionType.SetSpriteRendererEnabledTrue:
            case EffectActionType.SetSpriteRendererEnabledFalse:
                StartVisibilityToggle(null, effect.targetSpriteRenderer,
                    effect.actionType == EffectActionType.SetSpriteRendererEnabledTrue,
                    effect.toggleFadeDuration);
                break;

            case EffectActionType.SetComponentEnabledTrue:
            case EffectActionType.SetComponentEnabledFalse:
                SetComponentEnabled(effect.targetComponent,
                    effect.actionType == EffectActionType.SetComponentEnabledTrue,
                    effect.toggleFadeDuration);
                break;

            case EffectActionType.SetCanvasGroupAlpha:

                SetCanvasGroupAlpha(effect);
                break;

            case EffectActionType.FadeCanvasGroupAlpha:

                StartCanvasGroupFade(effect);
                break;

            case EffectActionType.SetCanvasGroupInteractable:

                SetCanvasGroupInteractable(effect);
                break;

            case EffectActionType.SetCanvasGroupBlocksRaycasts:

                SetCanvasGroupBlocksRaycasts(effect);
                break;

            case EffectActionType.MoveGameObjectByX:

                StartRelativeMovement(effect);
                break;
        }

        if (effect.playSFX && effect.sfxClip != null)
        {
            Vector3 playPosition = transform.position;

            if (effect.spatializeSFX)
            {
                if ((effect.actionType == EffectActionType.SetComponentEnabledTrue ||
                     effect.actionType == EffectActionType.SetComponentEnabledFalse) &&
                    effect.targetComponent != null)
                {
                    playPosition = effect.targetComponent.transform.position;
                }
                else if (effect.targetObject != null)
                {
                    playPosition =
                        effect.targetObject.transform.position;
                }
                else if (effect.targetSpriteRenderer != null)
                {
                    playPosition =
                        effect.targetSpriteRenderer.transform.position;
                }
                else if (effect.targetCanvasGroup != null)
                {
                    playPosition =
                        effect.targetCanvasGroup.transform.position;
                }
            }

            AudioSource.PlayClipAtPoint(
                effect.sfxClip,
                playPosition,
                effect.sfxVolume
            );
        }

        Log(
            $"Applied {effect.actionType} " +
            $"for '{entryID}'."
        );
    }

    private void SetComponentEnabled(Component component, bool enabled, float duration)
    {
        if (component == null)
            return;

        if (component is SpriteRenderer sprite)
        {
            StartVisibilityToggle(null, sprite, enabled, duration);
            return;
        }

        if (component is Behaviour behaviour)
            behaviour.enabled = enabled;
        else if (component is Renderer renderer)
            renderer.enabled = enabled;
        else if (component is Collider2D collider2D)
            collider2D.enabled = enabled;
        else if (component is Collider collider)
            collider.enabled = enabled;
        else
        {
            // Some Unity components expose enabled without deriving from Behaviour.
            var property = component.GetType().GetProperty("enabled");
            if (property == null || property.PropertyType != typeof(bool) ||
                property.GetSetMethod() == null || property.GetIndexParameters().Length != 0)
            {
                Debug.LogWarning($"[LevelDialogueManager] {component.GetType().Name} cannot be enabled or disabled.", component);
                return;
            }

            try { property.SetValue(component, enabled, null); }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LevelDialogueManager] Could not toggle {component.name}: {ex.Message}", component);
                return;
            }
        }

        NotifyDialogueStateChanged();
    }

    private void StartVisibilityToggle(GameObject target, SpriteRenderer sprite,
        bool visible, float duration)
    {
        if (target == null && sprite == null)
            return;

        UnityEngine.Object key = target != null ? (UnityEngine.Object)target : sprite;
        VisibilityFade fade;

        // Preserve the original immediate-toggle behavior when no fade is running.
        if (duration <= 0f && !visibilityFades.ContainsKey(key))
        {
            if (target != null) target.SetActive(visible);
            else if (sprite != null) sprite.enabled = visible;
            return;
        }

        // Reverse a fade on the same target from its current opacity.
        if (visibilityFades.TryGetValue(key, out fade))
        {
            if (fade.coroutine != null)
                StopCoroutine(fade.coroutine);
            visibilityFades.Remove(key);
        }
        else
        {
            fade = new VisibilityFade();
            SpriteRenderer[] renderers = target != null
                ? target.GetComponentsInChildren<SpriteRenderer>(true)
                : new[] { sprite };

            // Stop overlapping fades before capturing original colors.
            var overlaps = new List<UnityEngine.Object>();
            foreach (var pair in visibilityFades)
            {
                bool overlap = renderers.Any(r => r != null && pair.Value.spriteAlphas.ContainsKey(r));
                if (!overlap && target != null && pair.Key is GameObject other)
                    overlap = other != null && (other.transform.IsChildOf(target.transform) ||
                        target.transform.IsChildOf(other.transform));
                if (overlap)
                    overlaps.Add(pair.Key);
            }
            foreach (var overlap in overlaps)
            {
                VisibilityFade previous = visibilityFades[overlap];
                if (previous.coroutine != null)
                    StopCoroutine(previous.coroutine);
                RestoreVisibilityAlpha(previous);
                visibilityFades.Remove(overlap);
            }

            foreach (SpriteRenderer renderer in renderers)
                if (renderer != null)
                    fade.spriteAlphas[renderer] = renderer.color.a;

            // Optional root CanvasGroup for UI. SpriteRenderer fades do not require it.
            if (target != null)
                fade.canvasGroup = target.GetComponent<CanvasGroup>();
            if (fade.canvasGroup != null)
            {
                StopCanvasGroupFade(fade.canvasGroup);
                fade.canvasAlpha = fade.canvasGroup.alpha;
            }
        }

        bool currentlyVisible = target != null ? target.activeSelf : sprite.enabled;
        bool canAnimate = target != null
            ? (target.transform.parent == null || target.transform.parent.gameObject.activeInHierarchy)
            : sprite.gameObject.activeInHierarchy;

        if (duration <= 0f || !canAnimate ||
            (fade.spriteAlphas.Count == 0 && fade.canvasGroup == null) ||
            (!visible && !currentlyVisible))
        {
            FinishVisibilityToggle(target, sprite, visible, fade);
            return;
        }

        if (visible && !currentlyVisible)
        {
            foreach (var pair in fade.spriteAlphas)
                SetSpriteAlpha(pair.Key, 0f);
            if (fade.canvasGroup != null)
                fade.canvasGroup.alpha = 0f;

            if (target != null)
                target.SetActive(true);
            else if (sprite != null)
                sprite.enabled = true;
        }

        if (!isActiveAndEnabled)
        {
            FinishVisibilityToggle(target, sprite, visible, fade);
            return;
        }

        visibilityFades[key] = fade;
        fade.coroutine = StartCoroutine(VisibilityFadeRoutine(key, target, sprite,
            visible, duration, fade));
    }

    private IEnumerator VisibilityFadeRoutine(UnityEngine.Object key,
        GameObject target, SpriteRenderer sprite, bool visible,
        float duration, VisibilityFade fade)
    {
        var startAlphas = new Dictionary<SpriteRenderer, float>();
        foreach (var pair in fade.spriteAlphas)
            if (pair.Key != null)
                startAlphas[pair.Key] = pair.Key.color.a;

        float groupStart = fade.canvasGroup != null ? fade.canvasGroup.alpha : 0f;
        float elapsed = 0f;

        while (elapsed < duration && key != null)
        {
            yield return null;
            if (key == null)
                break;

            elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);

            foreach (var pair in startAlphas)
            {
                if (pair.Key == null)
                    continue;
                float end = visible ? fade.spriteAlphas[pair.Key] : 0f;
                SetSpriteAlpha(pair.Key, Mathf.Lerp(pair.Value, end, t));
            }

            if (fade.canvasGroup != null)
                fade.canvasGroup.alpha = Mathf.Lerp(groupStart, visible ? fade.canvasAlpha : 0f, t);
        }

        visibilityFades.Remove(key);
        FinishVisibilityToggle(target, sprite, visible, fade);
    }

    private void FinishVisibilityToggle(GameObject target, SpriteRenderer sprite,
        bool visible, VisibilityFade fade)
    {
        // Hide first on fade-out, then restore the original opacity for the next reveal.
        if (!visible)
        {
            if (target != null) target.SetActive(false);
            else if (sprite != null) sprite.enabled = false;
        }

        RestoreVisibilityAlpha(fade);

        if (visible)
        {
            if (target != null) target.SetActive(true);
            else if (sprite != null) sprite.enabled = true;
        }

        NotifyDialogueStateChanged();
    }

    private void RestoreVisibilityAlpha(VisibilityFade fade)
    {
        foreach (var pair in fade.spriteAlphas)
            SetSpriteAlpha(pair.Key, pair.Value);
        if (fade.canvasGroup != null)
            fade.canvasGroup.alpha = fade.canvasAlpha;
    }

    private void SetSpriteAlpha(SpriteRenderer sprite, float alpha)
    {
        if (sprite == null) return;
        Color color = sprite.color;
        color.a = alpha;
        sprite.color = color;
    }

    private CanvasGroup ResolveCanvasGroup(DialogueEffect effect)
    {
        if (effect.targetCanvasGroup != null)
            return effect.targetCanvasGroup;

        if (effect.targetObject != null)
            return effect.targetObject.GetComponent<CanvasGroup>();

        return null;
    }

    private void ReleaseCanvasGroupFromVisibilityFade(CanvasGroup group)
    {
        foreach (VisibilityFade fade in visibilityFades.Values)
            if (fade.canvasGroup == group)
                fade.canvasGroup = null;
    }

    private void SetCanvasGroupAlpha(DialogueEffect effect)
    {
        CanvasGroup group = ResolveCanvasGroup(effect);

        if (group == null)
            return;

        ReleaseCanvasGroupFromVisibilityFade(group);
        StopCanvasGroupFade(group);

        group.alpha = Mathf.Clamp01(effect.targetAlpha);

        NotifyDialogueStateChanged();
    }

    private void StartCanvasGroupFade(DialogueEffect effect)
    {
        CanvasGroup group = ResolveCanvasGroup(effect);

        if (group == null)
            return;

        ReleaseCanvasGroupFromVisibilityFade(group);
        StopCanvasGroupFade(group);

        float targetAlpha = Mathf.Clamp01(effect.targetAlpha);
        float duration = Mathf.Max(0f, effect.fadeDuration);

        if (duration <= 0f ||
            Mathf.Approximately(group.alpha, targetAlpha))
        {
            group.alpha = targetAlpha;
            NotifyDialogueStateChanged();
            return;
        }

        Coroutine routine = StartCoroutine(
            FadeCanvasGroupRoutine(
                group,
                targetAlpha,
                duration
            )
        );

        activeFades[group] = routine;
    }

    private IEnumerator FadeCanvasGroupRoutine(
        CanvasGroup group,
        float targetAlpha,
        float duration)
    {
        float startingAlpha = group.alpha;
        float elapsed = 0f;

        while (elapsed < duration && group != null)
        {
            yield return null;

            if (group == null)
                break;

            elapsed += Time.deltaTime;

            group.alpha = Mathf.Lerp(
                startingAlpha,
                targetAlpha,
                Mathf.Clamp01(elapsed / duration)
            );
        }

        if (group != null)
            group.alpha = targetAlpha;

        if (!ReferenceEquals(group, null))
            activeFades.Remove(group);

        NotifyDialogueStateChanged();
    }

    private void StopCanvasGroupFade(CanvasGroup group)
    {
        if (group == null)
            return;

        if (activeFades.TryGetValue(
            group,
            out Coroutine routine))
        {
            if (routine != null)
                StopCoroutine(routine);

            activeFades.Remove(group);
        }
    }

    private void SetCanvasGroupInteractable(DialogueEffect effect)
    {
        CanvasGroup group = ResolveCanvasGroup(effect);

        if (group != null)
            group.interactable = effect.canvasGroupInteractable;
    }

    private void SetCanvasGroupBlocksRaycasts(DialogueEffect effect)
    {
        CanvasGroup group = ResolveCanvasGroup(effect);

        if (group != null)
            group.blocksRaycasts = effect.canvasGroupBlocksRaycasts;
    }

    private void StartRelativeMovement(DialogueEffect effect)
    {
        GameObject target = effect.targetObject;

        if (target == null)
            return;

        StopRelativeMovement(target);

        if (Mathf.Approximately(effect.xDistance, 0f))
        {
            if (effect.deactivateOnArrival)
                target.SetActive(false);

            NotifyDialogueStateChanged();
            return;
        }

        float startX = target.transform.position.x;
        float targetX = startX + effect.xDistance;

        float speed = Mathf.Max(
            0.01f,
            effect.movementSpeed
        );

        bool movingRight = effect.xDistance > 0f;

        ApplyMovementSpriteDirection(
            target,
            movingRight,
            effect
        );

        MovementState movement = new MovementState
        {
            animator = effect.walkingAnimator,
            walkingParameter = effect.walkingBoolParameter,
            restoreOriginalSprite =
                effect.restoreOriginalSpriteOnArrival,
            arrivalSprite = effect.arrivalSprite
        };

        SetupWalkingSprite(target, effect, movement);
        SetupWalkingBob(target, effect, movement);

        SetWalkingAnimation(
            movement.animator,
            movement.walkingParameter,
            true
        );

        activeMovements[target] = movement;

        movement.coroutine = StartCoroutine(
            MoveGameObjectRoutine(
                target,
                startX,
                targetX,
                speed,
                effect,
                movement
            )
        );
    }

    private void SetupWalkingSprite(
        GameObject target,
        DialogueEffect effect,
        MovementState movement)
    {
        SpriteRenderer renderer =
            effect.walkingSpriteRenderer;

        if (renderer == null)
            renderer = effect.targetSpriteRenderer;

        if (renderer == null)
            renderer = target.GetComponent<SpriteRenderer>();

        if (renderer == null)
        {
            renderer =
                target.GetComponentInChildren<SpriteRenderer>(
                    effect.includeInactiveSprites
                );
        }

        if (renderer != null &&
            renderer.transform != target.transform &&
            !renderer.transform.IsChildOf(target.transform))
        {
            renderer = null;
        }

        movement.spriteRenderer = renderer;

        if (renderer == null)
            return;

        movement.originalSprite = renderer.sprite;

        if (effect.switchSpriteWhileMoving &&
            effect.walkingSprite != null)
        {
            renderer.sprite = effect.walkingSprite;
            movement.spriteWasSwitched = true;
        }
    }

    private void SetupWalkingBob(
        GameObject target,
        DialogueEffect effect,
        MovementState movement)
    {
        if (!effect.enableWalkingBob)
            return;

        Transform bobTarget = effect.walkingBobTarget;

        if (bobTarget == null &&
            movement.spriteRenderer != null)
        {
            bobTarget = movement.spriteRenderer.transform;
        }

        if (bobTarget == null)
            return;

        if (bobTarget == target.transform)
        {
            LogWarning(
                "Walking bob requires a separate visual child. " +
                $"Skipping bob on '{target.name}'."
            );

            return;
        }

        if (!bobTarget.IsChildOf(target.transform))
            return;

        if (bobTarget.GetComponentInChildren<Collider2D>(true) != null ||
            bobTarget.GetComponentInChildren<Collider>(true) != null ||
            bobTarget.GetComponentInChildren<Camera>(true) != null ||
            bobTarget.GetComponentInChildren<Rigidbody2D>(true) != null ||
            bobTarget.GetComponentInChildren<Rigidbody>(true) != null)
        {
            LogWarning(
                $"Skipping walking bob on '{bobTarget.name}' " +
                "because it contains a collider, rigidbody, or camera."
            );

            return;
        }

        movement.bobTarget = bobTarget;

        movement.originalBobLocalPosition =
            bobTarget.localPosition;
    }

    private IEnumerator MoveGameObjectRoutine(
        GameObject target,
        float startX,
        float targetX,
        float speed,
        DialogueEffect effect,
        MovementState movement)
    {
        float distance = Mathf.Abs(targetX - startX);
        float direction = Mathf.Sign(targetX - startX);

        float easeDuration = Mathf.Clamp(
            effect.movementEaseDuration,
            0f,
            distance / speed
        );

        float cruiseDuration = Mathf.Max(
            0f,
            distance / speed - easeDuration
        );

        float totalDuration =
            easeDuration * 2f + cruiseDuration;

        float elapsed = 0f;
        float bobPhase = 0f;

        yield return null;

        while (target != null &&
               target.activeInHierarchy &&
               elapsed < totalDuration)
        {
            elapsed = Mathf.Min(
                totalDuration,
                elapsed + Time.deltaTime
            );

            float travelled = GetWalkingDistance(
                elapsed,
                speed,
                easeDuration,
                cruiseDuration,
                distance
            );

            Vector3 position = target.transform.position;

            position.x =
                startX + direction * travelled;

            target.transform.position = position;

            float speedFactor = GetWalkingSpeedFactor(
                elapsed,
                totalDuration,
                easeDuration
            );

            if (movement.spriteWasSwitched &&
                movement.spriteRenderer != null &&
                effect.walkingSprite != null)
            {
                movement.spriteRenderer.sprite =
                    effect.walkingSprite;
            }

            if (movement.bobTarget != null)
            {
                Vector3 localPosition =
                    movement.originalBobLocalPosition;

                if (!reduceMotion)
                {
                    bobPhase +=
                        Time.deltaTime *
                        effect.stepsPerSecond *
                        speedFactor *
                        Mathf.PI * 2f;

                    float bob =
                        (1f - Mathf.Cos(bobPhase)) * 0.5f;

                    float height = Mathf.Clamp(
                        effect.bobHeight,
                        0f,
                        0.15f
                    );

                    Vector3 worldOffset =
                        Vector3.up *
                        bob *
                        height *
                        speedFactor;

                    Transform parent =
                        movement.bobTarget.parent;

                    Vector3 localOffset =
                        parent != null
                            ? parent.InverseTransformVector(worldOffset)
                            : worldOffset;

                    localPosition += localOffset;
                }

                movement.bobTarget.localPosition =
                    localPosition;
            }

            if (elapsed >= totalDuration)
                break;

            yield return null;
        }

        bool arrived =
            target != null &&
            target.activeInHierarchy &&
            elapsed >= totalDuration;

        if (arrived)
        {
            Vector3 finalPosition =
                target.transform.position;

            finalPosition.x = targetX;

            target.transform.position = finalPosition;
        }

        CleanupMovement(movement, arrived);

        if (!ReferenceEquals(target, null))
            activeMovements.Remove(target);

        if (arrived &&
            target != null &&
            effect.deactivateOnArrival)
        {
            target.SetActive(false);
        }

        NotifyDialogueStateChanged();
    }

    private float GetWalkingDistance(
        float elapsed,
        float speed,
        float easeDuration,
        float cruiseDuration,
        float totalDistance)
    {
        if (easeDuration <= 0f)
        {
            return Mathf.Min(
                totalDistance,
                speed * elapsed
            );
        }

        if (elapsed < easeDuration)
        {
            float t = elapsed / easeDuration;

            return speed * easeDuration *
                (t * t * t - 0.5f * t * t * t * t);
        }

        float accelerationDistance =
            speed * easeDuration * 0.5f;

        if (elapsed < easeDuration + cruiseDuration)
        {
            return accelerationDistance +
                speed * (elapsed - easeDuration);
        }

        float decelerationElapsed =
            elapsed - easeDuration - cruiseDuration;

        float u = Mathf.Clamp01(
            decelerationElapsed / easeDuration
        );

        float decelerationDistance =
            speed * easeDuration *
            (u - u * u * u +
             0.5f * u * u * u * u);

        return Mathf.Min(
            totalDistance,
            accelerationDistance +
            speed * cruiseDuration +
            decelerationDistance
        );
    }

    private float GetWalkingSpeedFactor(
        float elapsed,
        float totalDuration,
        float easeDuration)
    {
        if (easeDuration <= 0f)
        {
            return elapsed < totalDuration ? 1f : 0f;
        }

        float fadeIn = Mathf.Clamp01(
            elapsed / easeDuration
        );

        float fadeOut = Mathf.Clamp01(
            (totalDuration - elapsed) / easeDuration
        );

        float factor = Mathf.Min(fadeIn, fadeOut);

        return Mathf.SmoothStep(0f, 1f, factor);
    }

    private void CleanupMovement(
        MovementState movement,
        bool arrived)
    {
        if (movement == null)
            return;

        SetWalkingAnimation(
            movement.animator,
            movement.walkingParameter,
            false
        );

        if (movement.bobTarget != null)
        {
            movement.bobTarget.localPosition =
                movement.originalBobLocalPosition;
        }

        if (movement.spriteRenderer == null)
            return;

        if (arrived && movement.arrivalSprite != null)
        {
            movement.spriteRenderer.sprite =
                movement.arrivalSprite;
        }
        else if (movement.spriteWasSwitched &&
                 (!arrived || movement.restoreOriginalSprite))
        {
            movement.spriteRenderer.sprite =
                movement.originalSprite;
        }
    }

    private void StopRelativeMovement(GameObject target)
    {
        if (target == null)
            return;

        if (!activeMovements.TryGetValue(
            target,
            out MovementState movement))
            return;

        if (movement.coroutine != null)
            StopCoroutine(movement.coroutine);

        CleanupMovement(movement, false);

        activeMovements.Remove(target);
    }

    private void ApplyMovementSpriteDirection(
        GameObject target,
        bool movingRight,
        DialogueEffect effect)
    {
        if (target == null ||
            effect.spriteFlipMode == SpriteFlipMode.None)
            return;

        bool originallyFacesRight =
            effect.defaultFacingDirection == FacingDirection.Right;

        if (effect.spriteFlipMode ==
            SpriteFlipMode.TargetSpriteOnly)
        {
            SpriteRenderer[] renderers =
                target.GetComponents<SpriteRenderer>();

            foreach (SpriteRenderer renderer in renderers)
            {
                SetSpriteFacingDirection(
                    renderer,
                    movingRight,
                    originallyFacesRight
                );
            }

            return;
        }

        SpriteRenderer[] allRenderers =
            target.GetComponentsInChildren<SpriteRenderer>(
                effect.includeInactiveSprites
            );

        foreach (SpriteRenderer renderer in allRenderers)
        {
            if (renderer == null)
                continue;

            if (effect.spriteFlipMode ==
                SpriteFlipMode.DescendantSpritesOnly &&
                renderer.gameObject == target)
                continue;

            SetSpriteFacingDirection(
                renderer,
                movingRight,
                originallyFacesRight
            );
        }
    }

    private void SetSpriteFacingDirection(
        SpriteRenderer renderer,
        bool movingRight,
        bool originallyFacesRight)
    {
        if (renderer == null)
            return;

        bool parentMirrorsSprite =
            renderer.transform.TransformVector(
                Vector3.right
            ).x < 0f;

        bool unflippedFacesRight =
            originallyFacesRight != parentMirrorsSprite;

        renderer.flipX =
            movingRight != unflippedFacesRight;
    }

    private void SetWalkingAnimation(
        Animator animator,
        string parameterName,
        bool walking)
    {
        if (animator == null ||
            string.IsNullOrWhiteSpace(parameterName))
            return;

        if (animator.runtimeAnimatorController == null)
            return;

        foreach (AnimatorControllerParameter parameter
            in animator.parameters)
        {
            if (parameter.name == parameterName &&
                parameter.type ==
                    AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(parameterName, walking);
                return;
            }
        }

        LogWarning(
            $"Animator '{animator.name}' does not have " +
            $"a Bool parameter named '{parameterName}'."
        );
    }

    public void MarkPlayed(string entryID)
    {
        if (string.IsNullOrWhiteSpace(entryID))
            return;

        if (HasBeenPlayed(entryID))
            return;

        DialogueLua.SetVariable(
            GetPlayedVariableName(entryID),
            true
        );

        if (persistDialogueState)
        {
            PlayerPrefs.SetInt(
                GetPlayedPrefKey(entryID),
                1
            );

            PlayerPrefs.Save();
        }

        Log($"Marked played: '{entryID}'.");

        NotifyDialogueStateChanged();
    }

    public bool HasBeenPlayed(string entryID)
    {
        if (string.IsNullOrWhiteSpace(entryID))
            return false;

        return DialogueLua.GetVariable(
            GetPlayedVariableName(entryID)
        ).asBool;
    }

    public string GetPlayedVariableName(string entryID)
    {
        return $"Played_{entryID}";
    }

    public void MarkTerminated(string entryID)
    {
        if (string.IsNullOrWhiteSpace(entryID))
            return;

        if (HasBeenTerminated(entryID))
            return;

        DialogueLua.SetVariable(
            GetTerminatedVariableName(entryID),
            true
        );

        if (persistDialogueState)
        {
            PlayerPrefs.SetInt(
                GetTerminatedPrefKey(entryID),
                1
            );

            PlayerPrefs.Save();
        }

        pendingImmediateEntries.Remove(entryID);

        Log($"Marked terminated: '{entryID}'.");

        NotifyDialogueStateChanged();
    }

    public bool HasBeenTerminated(string entryID)
    {
        if (string.IsNullOrWhiteSpace(entryID))
            return false;

        return DialogueLua.GetVariable(
            GetTerminatedVariableName(entryID)
        ).asBool;
    }

    public string GetTerminatedVariableName(string entryID)
    {
        return $"Terminated_{entryID}";
    }

    public bool EntryExistsInDatabase(DialogueEntry entry)
    {
        if (entry == null ||
            string.IsNullOrWhiteSpace(entry.conversationTitle))
            return false;

        if (DialogueManager.masterDatabase == null)
            return false;

        return DialogueManager.masterDatabase.GetConversation(
            entry.conversationTitle
        ) != null;
    }

    private void OnConversationEnded(Transform actor)
    {
        // StartConversation can synchronously emit an end callback, e.g.
        // when it cannot enter a valid dialogue node. Do not mark an entry
        // completed or run end effects until its startup has succeeded.
        if (isStartingConversation)
            return;

        FinalizeActiveConversation();
    }

    private void FinalizeActiveConversation()
    {
        if (activeEntry == null ||
            isFinalizingConversation)
            return;

        isFinalizingConversation = true;

        DialogueEntry completedEntry = activeEntry;

        bool wasAlreadyPlayed =
            activeEntryWasAlreadyPlayed;

        bool wasCancelled =
            activeConversationWasCancelled;

        ClearActiveConversationState();

        try
        {
            if (!wasCancelled)
            {
                ApplyEffects(
                    completedEntry,
                    EffectTiming.OnConversationEnd,
                    wasAlreadyPlayed
                );

                MarkPlayed(completedEntry.entryID);

                Log(
                    $"Successfully completed " +
                    $"'{completedEntry.entryID}'."
                );
            }
            else
            {
                Log(
                    $"Cancelled '{completedEntry.entryID}'. " +
                    "Skipping end effects."
                );
            }
        }
        finally
        {
            isFinalizingConversation = false;

            NotifyDialogueStateChanged();
        }
    }

    private void ClearActiveConversationState()
    {
        activeEntry = null;
        activeEntryWasAlreadyPlayed = false;
        activeConversationWasCancelled = false;

        activePlayerTransform = null;
        activeConversantTransform = null;
        activeActorID = null;
        conversationStartPlayerPosition = Vector2.zero;
        conversationStartDistance = 0f;
        playerReachedCancelRange = false;
    }

    private IEnumerator LoadSavedPositionRoutine()
    {
        yield return null;

        while (cachedPlayerTransform == null)
        {
            CachePlayerTransform();
            yield return null;
        }

        if (cachedPlayerTransform != null)
        {
            LotusSavePoint.TryLoadSavedPosition(
                cachedPlayerTransform,
                debugLogging
            );
        }
    }

    private void RestoreDialogueStateToLua()
    {
        if (entries == null)
            return;

        foreach (DialogueEntry entry in entries)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.entryID))
                continue;

            bool played =
                persistDialogueState &&
                PlayerPrefs.GetInt(
                    GetPlayedPrefKey(entry.entryID),
                    0
                ) == 1;

            bool terminated =
                persistDialogueState &&
                PlayerPrefs.GetInt(
                    GetTerminatedPrefKey(entry.entryID),
                    0
                ) == 1;

            DialogueLua.SetVariable(
                GetPlayedVariableName(entry.entryID),
                played
            );

            DialogueLua.SetVariable(
                GetTerminatedVariableName(entry.entryID),
                terminated
            );
        }

        NotifyDialogueStateChanged();
    }

    private string GetPlayedPrefKey(string entryID)
    {
        return
            $"{saveKeyPrefix}" +
            $"{SceneManager.GetActiveScene().name}" +
            $"_Played_{entryID}";
    }

    private string GetTerminatedPrefKey(string entryID)
    {
        return
            $"{saveKeyPrefix}" +
            $"{SceneManager.GetActiveScene().name}" +
            $"_Terminated_{entryID}";
    }

    private void NotifyDialogueStateChanged()
    {
        // Publish only after a complete state transition, not partway
        // through startup, termination, or conversation finalization.
        if (isStartingConversation || updatingTerminationStates ||
            isEndingConversation || isFinalizingConversation)
        {
            pendingDialogueStateNotification = true;
            return;
        }

        pendingDialogueStateNotification = false;
        dialogueStateVersion++;
        OnDialogueStateChanged?.Invoke();
    }

    private void Log(string message)
    {
        if (debugLogging)
        {
            Debug.Log(
                $"[LevelDialogueManager] {message}"
            );
        }
    }

    private void LogWarning(string message)
    {
        if (debugLogging)
        {
            Debug.LogWarning(
                $"[LevelDialogueManager] {message}"
            );
        }
    }

    [ContextMenu("DEBUG: Reset Dialogue State For This Scene")]
    public void DebugResetDialogueStateForScene()
    {
        if (entries == null)
            return;

        foreach (DialogueEntry entry in entries)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.entryID))
                continue;

            PlayerPrefs.DeleteKey(
                GetPlayedPrefKey(entry.entryID)
            );

            PlayerPrefs.DeleteKey(
                GetTerminatedPrefKey(entry.entryID)
            );

            DialogueLua.SetVariable(
                GetPlayedVariableName(entry.entryID),
                false
            );

            DialogueLua.SetVariable(
                GetTerminatedVariableName(entry.entryID),
                false
            );
        }

        PlayerPrefs.Save();

        InitializeAvailabilityTracking();
        NotifyDialogueStateChanged();

        Log("Reset dialogue state for this scene.");
    }
}

/* MERGED TEA SYSTEM

Before replacing scripts: note the old candle unlit sprite, delay values,
dewdrop references and timing, lilypad colors, Pulsate assignments and step SFX.
Those fields have moved to LilyStool; Unity will not transfer values between components.

1. Replace LilyStool.cs, TeapotReceiver.cs, TeaStateManager.cs and
   LilystoolCandleController.cs in their existing locations. Keep .meta files.
   LevelDialogueManager.cs is the same E-priority-enabled version from the
   previous tea update. Only replace it if that version isn't installed and
   you haven't made newer changes to the manager.
2. Remove the old LilypadGate, WaterDropPromptInteractor, LilypadVisualState,
   TeapotWaterReceiver, TeapotLightReceiver, TeaHydrationInputBlocker,
   TeapotHeatingController and TeaSteamBookUI components, wherever installed.
   Do not delete the actual script files until you verify that other scripts
   don't reference their classes. No old component should continue processing tea.
3. On the Lilystool root, assign Lilypad Trigger = Lotus/TriggerLilypad,
   Water Drop = WaterDrop, Main Water Sprite Renderer = the dew sprite,
   Custom Interaction Feedback = WaterPrompt's feedback component,
   Open Book Trigger = OpenBook's existing component,
   Candle Root = MoonlightCandle, Candle Sprite Renderer / Animator,
   Unlit Sprite = the original candle's unlit sprite, and the lilypad renderers
   and original Pulsate assignments. Transfer customized timers and SFX.
   Most named objects auto-resolve, but explicitly assigning them is safest.
   The candle compatibility component is created automatically if absent.
4. On the teapot prefab, keep TeapotReceiver, assign teacup prefab and spawn
   point, LitTeapot, Steam parent and TeacupBrewIcon (or leave named visuals to
   auto-resolve). Start With Water off; Require Flower on.
5. Keep TeaStateManager on Luna and the existing TeacupInventory.
   E is enforced. Existing F ingredient interactions and book controller stay.
   Other independent E listeners must check TeaStateManager.BlocksInteractionInput
   before acting on E. The included dialogue manager does this at TryStartConversation.

The water receiver's original source and TeacupInventory source were not
available, so the merged water state implements the observed boolean water
contract (receive, check, consume); the candle adapter preserves the observed
inventory callbacks. No Unity runtime compile/playtest was available.
*/