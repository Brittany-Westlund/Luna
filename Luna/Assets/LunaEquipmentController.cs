using System;
using System.Collections.Generic;
using UnityEngine;
using MoreMountains.CorgiEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public class LunaEquipmentController : MonoBehaviour
{
    [Serializable]
    public class EquipmentItem
    {
        [Header("Identity")]
        public string equipmentID;
        public string equipmentSlot = "Head";
        public GameObject wearableObject;
        public bool startEquipped = false;

        [Header("Protection")]
        [Range(0f, 1f)]
        public float slumberdustReductionPercent = 0f;

        [Range(0f, 1f)]
        public float nettleReductionPercent = 0f;

        [Header("Equipment Benefits")]
        [Min(0)]
        public int flowerMoteReduction = 0;

        [Min(0)]
        public int flowerSporeReduction = 0;

        [Min(0.01f)]
        public float restSpeedMultiplier = 1f;

        [Min(0.01f)]
        public float movementSpeedMultiplier = 1f;

        [Min(0.01f)]
        public float energyRegenerationMultiplier = 1f;

        [Header("Perception")]
        public bool revealHiddenFlowers = false;
        public bool revealHiddenRestAreas = false;

        [Header("Visibility")]
        public bool hideWhileResting = true;
        public bool hideWhileClimbing = true;
        public bool hideWhileLedgeClimbing = true;
        public bool hideWhenLunaIsInvisible = true;

        [Header("Facing")]
        public bool mirrorXPosition = true;
        public bool mirrorXScale = false;
        public bool mirrorZRotation = true;

        [Header("Ledge Hanging")]
        public bool useLedgeHangOverrides = false;
        public Vector3 ledgeHangRightPosition;
        public Vector3 ledgeHangLeftPosition;
        public float ledgeHangRightRotation;
        public float ledgeHangLeftRotation;

        [Header("Walking Bob")]
        public bool enableWalkingBob = true;

        [Range(0f, 0.1f)]
        public float bobAmplitude = 0.03f;

        public float bobSpeed = 8f;
        public float bobReturnSpeed = 8f;

        [Header("Equip Feedback")]
        public AudioClip equipSFX;

        [Range(0f, 1f)]
        public float equipVolume = 1f;

        [NonSerialized] public bool isEquipped;
        [NonSerialized] public Vector3 originalPosition;
        [NonSerialized] public Vector3 originalScale;
        [NonSerialized] public Vector3 originalRotation;
        [NonSerialized] public SpriteRenderer[] renderers;
        [NonSerialized] public bool[] originalRendererStates;
        [NonSerialized] public float bobOffset;
        [NonSerialized] public float bobTimer;
    }

    [Header("Equipment")]
    public List<EquipmentItem> equipment =
        new List<EquipmentItem>();

    [Header("Player References")]
    public SpriteRenderer lunaRenderer;
    public LunaRest lunaRest;
    public Character character;
    public CharacterHorizontalMovement characterHorizontalMovement;

    [Header("Interaction")]
    public KeyCode interactKey = KeyCode.E;

    [Header("Audio")]
    public AudioSource equipAudioSource;

    [Header("Accessibility")]
    public bool reduceMotion = false;

    [Header("Debug")]
    public bool debugLogs = false;

    public event Action OnEquipmentChanged;

    private readonly List<EquipmentPickup> nearbyPickups =
        new List<EquipmentPickup>();

    private float baseWalkSpeed;
    private float appliedMovementMultiplier = 1f;
    private bool movementSpeedCaptured;
    private int lastInteractionFrame = -1;

    public float CurrentSlumberdustReductionPercent
    {
        get
        {
            float remaining = 1f;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    remaining *= 1f -
                        Mathf.Clamp01(item.slumberdustReductionPercent);
            }

            return 1f - remaining;
        }
    }

    public float CurrentNettleReductionPercent
    {
        get
        {
            float remaining = 1f;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    remaining *= 1f -
                        Mathf.Clamp01(item.nettleReductionPercent);
            }

            return 1f - remaining;
        }
    }

    public int CurrentFlowerMoteReduction
    {
        get
        {
            int reduction = 0;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    reduction += Mathf.Max(0, item.flowerMoteReduction);
            }

            return reduction;
        }
    }

    public int CurrentFlowerSporeReduction
    {
        get
        {
            int reduction = 0;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    reduction += Mathf.Max(0, item.flowerSporeReduction);
            }

            return reduction;
        }
    }

    public float CurrentRestSpeedMultiplier
    {
        get
        {
            float multiplier = 1f;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    multiplier *= Mathf.Max(
                        0.01f,
                        item.restSpeedMultiplier
                    );
            }

            return multiplier;
        }
    }

    public float CurrentMovementSpeedMultiplier
    {
        get
        {
            float multiplier = 1f;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    multiplier *= Mathf.Max(
                        0.01f,
                        item.movementSpeedMultiplier
                    );
            }

            return multiplier;
        }
    }

    public float CurrentEnergyRegenerationMultiplier
    {
        get
        {
            float multiplier = 1f;

            foreach (EquipmentItem item in equipment)
            {
                if (item != null && item.isEquipped)
                    multiplier *= Mathf.Max(
                        0.01f,
                        item.energyRegenerationMultiplier
                    );
            }

            return multiplier;
        }
    }

    public bool CanRevealHiddenFlowers
    {
        get
        {
            foreach (EquipmentItem item in equipment)
            {
                if (item != null &&
                    item.isEquipped &&
                    item.revealHiddenFlowers)
                    return true;
            }

            return false;
        }
    }

    public bool CanRevealHiddenRestAreas
    {
        get
        {
            foreach (EquipmentItem item in equipment)
            {
                if (item != null &&
                    item.isEquipped &&
                    item.revealHiddenRestAreas)
                    return true;
            }

            return false;
        }
    }

    public bool HasNearbyEquipmentInteraction
    {
        get
        {
            return lastInteractionFrame == Time.frameCount ||
                   GetClosestPickup() != null;
        }
    }

    private void Awake()
    {
        CachePlayerReferences();
        InitializeEquipment();
    }

    private void Start()
    {
        CaptureMovementSpeed();
        ApplyMovementSpeed();
        UpdateEquipmentVisuals();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(interactKey))
            return;

        EquipmentPickup pickup = GetClosestPickup();

        if (pickup == null)
            return;

        lastInteractionFrame = Time.frameCount;
        pickup.Interact(this);
    }

    private void LateUpdate()
    {
        UpdateEquipmentVisuals();
    }

    private void CachePlayerReferences()
    {
        if (lunaRenderer == null)
            lunaRenderer = GetComponentInParent<SpriteRenderer>(true);

        if (lunaRest == null)
            lunaRest = GetComponentInParent<LunaRest>(true);

        if (character == null)
            character = GetComponentInParent<Character>(true);

        if (characterHorizontalMovement == null)
        {
            characterHorizontalMovement =
                GetComponentInParent<CharacterHorizontalMovement>(true);
        }

        if (equipAudioSource == null)
            equipAudioSource = GetComponentInParent<AudioSource>(true);
    }

    private void InitializeEquipment()
    {
        foreach (EquipmentItem item in equipment)
        {
            if (item == null || item.wearableObject == null)
                continue;

            Transform wearable = item.wearableObject.transform;

            item.originalPosition = wearable.localPosition;
            item.originalScale = wearable.localScale;
            item.originalRotation = wearable.localEulerAngles;

            item.renderers =
                item.wearableObject
                    .GetComponentsInChildren<SpriteRenderer>(true);

            item.originalRendererStates =
                new bool[item.renderers.Length];

            for (int i = 0; i < item.renderers.Length; i++)
            {
                item.originalRendererStates[i] =
                    item.renderers[i].enabled;
            }

            item.isEquipped = false;
            item.wearableObject.SetActive(false);
        }

        foreach (EquipmentItem item in equipment)
        {
            if (item != null && item.startEquipped)
                EquipItem(item.equipmentID, false);
        }
    }

    public EquipmentItem GetEquipmentItem(string equipmentID)
    {
        if (string.IsNullOrWhiteSpace(equipmentID))
            return null;

        foreach (EquipmentItem item in equipment)
        {
            if (item != null && item.equipmentID == equipmentID)
                return item;
        }

        return null;
    }

    public bool HasEquipment(string equipmentID)
    {
        EquipmentItem item = GetEquipmentItem(equipmentID);

        return item != null &&
               item.wearableObject != null;
    }

    public bool IsEquipped(string equipmentID)
    {
        EquipmentItem item = GetEquipmentItem(equipmentID);

        return item != null && item.isEquipped;
    }

    public bool EquipItem(string equipmentID)
    {
        return EquipItem(equipmentID, true);
    }

    public bool EquipItem(string equipmentID, bool playFeedback)
    {
        EquipmentItem selected = GetEquipmentItem(equipmentID);

        if (selected == null || selected.wearableObject == null)
        {
            if (debugLogs)
                Debug.LogWarning("Unknown equipment: " + equipmentID);

            return false;
        }

        if (selected.isEquipped)
            return true;

        foreach (EquipmentItem item in equipment)
        {
            if (item == null || item == selected)
                continue;

            if (item.isEquipped &&
                item.equipmentSlot == selected.equipmentSlot)
            {
                SetItemEquipped(item, false);
            }
        }

        SetItemEquipped(selected, true);

        ApplyMovementSpeed();
        UpdateEquipmentVisuals();

        if (playFeedback)
            PlayEquipFeedback(selected);

        OnEquipmentChanged?.Invoke();

        if (debugLogs)
            Debug.Log("Equipped: " + equipmentID);

        return true;
    }

    public bool UnequipItem(string equipmentID)
    {
        EquipmentItem item = GetEquipmentItem(equipmentID);

        if (item == null || !item.isEquipped)
            return false;

        SetItemEquipped(item, false);

        ApplyMovementSpeed();

        OnEquipmentChanged?.Invoke();

        return true;
    }

    public void UnequipSlot(string equipmentSlot)
    {
        bool changed = false;

        foreach (EquipmentItem item in equipment)
        {
            if (item != null &&
                item.isEquipped &&
                item.equipmentSlot == equipmentSlot)
            {
                SetItemEquipped(item, false);
                changed = true;
            }
        }

        if (changed)
        {
            ApplyMovementSpeed();
            OnEquipmentChanged?.Invoke();
        }
    }

    private void SetItemEquipped(
        EquipmentItem item,
        bool equipped)
    {
        item.isEquipped = equipped;
        item.bobOffset = 0f;
        item.bobTimer = 0f;

        if (item.wearableObject == null)
            return;

        item.wearableObject.transform.localPosition =
            item.originalPosition;

        item.wearableObject.transform.localScale =
            item.originalScale;

        item.wearableObject.transform.localEulerAngles =
            item.originalRotation;

        item.wearableObject.SetActive(equipped);

        if (equipped)
            SetItemVisible(item, true);
    }

    private void PlayEquipFeedback(EquipmentItem item)
    {
        if (equipAudioSource != null && item.equipSFX != null)
        {
            equipAudioSource.PlayOneShot(
                item.equipSFX,
                item.equipVolume
            );
        }
    }

    private void CaptureMovementSpeed()
    {
        if (movementSpeedCaptured ||
            characterHorizontalMovement == null)
            return;

        baseWalkSpeed = characterHorizontalMovement.WalkSpeed;
        movementSpeedCaptured = true;
    }

    private void ApplyMovementSpeed()
    {
        if (!movementSpeedCaptured ||
            characterHorizontalMovement == null)
            return;

        float multiplier = CurrentMovementSpeedMultiplier;

        if (Mathf.Approximately(
            multiplier,
            appliedMovementMultiplier))
            return;

        characterHorizontalMovement.WalkSpeed =
            baseWalkSpeed * multiplier;

        appliedMovementMultiplier = multiplier;
    }

    public float GetReducedSlumberdustAmount(float originalAmount)
    {
        return originalAmount *
               (1f - CurrentSlumberdustReductionPercent);
    }

    public float GetReducedNettleDamage(float originalDamage)
    {
        return originalDamage *
               (1f - CurrentNettleReductionPercent);
    }

    public int GetRequiredFlowerMotes(int originalRequirement)
    {
        if (originalRequirement <= 0)
            return 0;

        return Mathf.Max(
            1,
            originalRequirement - CurrentFlowerMoteReduction
        );
    }

    public int GetRequiredFlowerSpores(int originalRequirement)
    {
        if (originalRequirement <= 0)
            return 0;

        return Mathf.Max(
            1,
            originalRequirement - CurrentFlowerSporeReduction
        );
    }

    private void UpdateEquipmentVisuals()
    {
        bool facingLeft =
            lunaRenderer != null && lunaRenderer.flipX;

        bool resting =
            lunaRest != null && lunaRest.isResting;

        bool climbing = false;
        bool ledgeClimbing = false;
        bool ledgeHanging = false;

        if (character != null &&
            character.MovementState != null)
        {
            var state = character.MovementState.CurrentState;

            climbing =
                state == CharacterStates.MovementStates.LadderClimbing;

            ledgeClimbing =
                state == CharacterStates.MovementStates.LedgeClimbing;

            ledgeHanging =
                state == CharacterStates.MovementStates.LedgeHanging;
        }

        foreach (EquipmentItem item in equipment)
        {
            if (item == null ||
                !item.isEquipped ||
                item.wearableObject == null)
                continue;

            bool visible = true;

            if (item.hideWhileResting && resting)
                visible = false;

            if (item.hideWhileClimbing && climbing)
                visible = false;

            if (item.hideWhileLedgeClimbing && ledgeClimbing)
                visible = false;

            if (item.hideWhenLunaIsInvisible &&
                lunaRenderer != null &&
                (!lunaRenderer.enabled ||
                 lunaRenderer.color.a <= 0.001f))
            {
                visible = false;
            }

            SetItemVisible(item, visible);

            UpdateItemPlacement(
                item,
                facingLeft,
                visible,
                climbing,
                ledgeClimbing,
                ledgeHanging,
                resting
            );
        }
    }

    private void UpdateItemPlacement(
        EquipmentItem item,
        bool facingLeft,
        bool visible,
        bool climbing,
        bool ledgeClimbing,
        bool ledgeHanging,
        bool resting)
    {
        Transform wearable = item.wearableObject.transform;

        Vector3 position = item.originalPosition;
        Vector3 scale = item.originalScale;
        Vector3 rotation = item.originalRotation;

        if (facingLeft)
        {
            if (item.mirrorXPosition)
                position.x = -position.x;

            if (item.mirrorXScale)
                scale.x = -scale.x;

            if (item.mirrorZRotation)
                rotation.z = -rotation.z;
        }

        if (item.useLedgeHangOverrides && ledgeHanging)
        {
            position = facingLeft
                ? item.ledgeHangLeftPosition
                : item.ledgeHangRightPosition;

            rotation.z = facingLeft
                ? item.ledgeHangLeftRotation
                : item.ledgeHangRightRotation;

            item.bobOffset = 0f;
            item.bobTimer = 0f;
        }
        else
        {
            bool grounded = true;

            if (character != null &&
                character.MovementState != null)
            {
                var state = character.MovementState.CurrentState;

                grounded =
                    state == CharacterStates.MovementStates.Walking ||
                    state == CharacterStates.MovementStates.Running;
            }

            bool moving =
                characterHorizontalMovement != null &&
                Mathf.Abs(
                    characterHorizontalMovement.HorizontalMovementForce
                ) > 0.01f;

            bool shouldBob =
                visible &&
                item.enableWalkingBob &&
                !reduceMotion &&
                grounded &&
                moving &&
                !resting &&
                !climbing &&
                !ledgeClimbing &&
                !ledgeHanging;

            if (shouldBob)
            {
                item.bobTimer += Time.deltaTime * item.bobSpeed;

                float targetBob =
                    Mathf.Sin(item.bobTimer) * item.bobAmplitude;

                item.bobOffset = Mathf.Lerp(
                    item.bobOffset,
                    targetBob,
                    Mathf.Clamp01(Time.deltaTime * 12f)
                );
            }
            else
            {
                item.bobTimer = 0f;

                item.bobOffset = Mathf.Lerp(
                    item.bobOffset,
                    0f,
                    Mathf.Clamp01(
                        Time.deltaTime * item.bobReturnSpeed
                    )
                );
            }

            position.y += item.bobOffset;
        }

        wearable.localPosition = position;
        wearable.localScale = scale;
        wearable.localEulerAngles = rotation;
    }

    private void SetItemVisible(
        EquipmentItem item,
        bool visible)
    {
        if (item.renderers == null)
            return;

        for (int i = 0; i < item.renderers.Length; i++)
        {
            if (item.renderers[i] != null)
            {
                item.renderers[i].enabled =
                    visible && item.originalRendererStates[i];
            }
        }
    }

    public void RegisterPickup(EquipmentPickup pickup)
    {
        if (pickup != null && !nearbyPickups.Contains(pickup))
            nearbyPickups.Add(pickup);
    }

    public void UnregisterPickup(EquipmentPickup pickup)
    {
        nearbyPickups.Remove(pickup);
    }

    public EquipmentPickup GetClosestPickup()
    {
        EquipmentPickup closest = null;
        float closestDistance = float.MaxValue;

        Vector3 playerPosition = character != null
            ? character.transform.position
            : transform.position;

        for (int i = nearbyPickups.Count - 1; i >= 0; i--)
        {
            EquipmentPickup pickup = nearbyPickups[i];

            if (pickup == null || !pickup.isActiveAndEnabled)
            {
                nearbyPickups.RemoveAt(i);
                continue;
            }

            if (!pickup.CanInteract(this))
                continue;

            float distance = Vector2.SqrMagnitude(
                (Vector2)(pickup.transform.position - playerPosition)
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = pickup;
            }
        }

        return closest;
    }
}