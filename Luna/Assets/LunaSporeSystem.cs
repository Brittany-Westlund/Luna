using UnityEngine;
using System.Collections;
using MoreMountains.Tools;
using MoreMountains.CorgiEngine;

[RequireComponent(typeof(Health))]
public class LunaSporeSystem : MonoBehaviour
{
    [Header("Spore Management")]
    public GameObject sporePrefab;
    public Transform attachPoint;
    public float slideSpeed = 1.5f;
    public float slideOffset = 0.1f;
    public float sporeHealthCost = 5f;
    public float healthReturnOnDetach = 5f;

    private bool healthLocked = false;

    [Header("Aiding Sprouts")]
    public LayerMask sproutLayer;
    public float aidRadius = 1.0f;

    [Header("Wild Spore Pickup")]
    public LayerMask sporeLayer;
    public float pickupRadius = 1.0f;

    [Header("Equipment")]
    public LunaEquipmentController equipmentController;

    [Header("Spore SFX")]
    public AudioSource pickupOrCreateSFX;
    public AudioSource growFlowerSFX;
    public AudioSource storeSporeSFX;

    private GameObject activeSpore;
    private Coroutine slideCoroutine;
    private bool isSliding = false;

    public bool IsSliding => isSliding;
    public bool HasSporeAttached => activeSpore != null;

    private Health _healthComponent;
    private LunaStatusBarConnector _statusBarConnector;

    void Start()
    {
        _healthComponent = GetComponent<Health>();

        if (_healthComponent == null)
        {
            Debug.LogError("Health component not found!");
        }

        if (equipmentController == null)
        {
            equipmentController =
                GetComponentInChildren<LunaEquipmentController>(true);
        }

        _statusBarConnector =
            GetComponent<LunaStatusBarConnector>();

        if (_statusBarConnector == null)
        {
            _statusBarConnector =
                FindObjectOfType<LunaStatusBarConnector>();

            if (_statusBarConnector == null)
            {
                Debug.LogWarning(
                    "No LunaStatusBarConnector found."
                );
            }
        }

        UpdateHealthBar();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.S) && !isSliding)
        {
            foreach (var seat in FindObjectsOfType<HidePlayerVisualsAndAudioOnE>())
            {
                if (seat.BlocksSporeInput)
                    return;
            }

            if (activeSpore != null && IsNearSprout())
            {
                AidSprout();
            }
            else if (activeSpore == null && IsNearWildSpore())
            {
                PickupWildSpore();
            }
            else if (activeSpore == null)
            {
                CreateSpore();
            }
            else
            {
                DetachSpore();
            }
        }
    }

    private bool IsNearSprout()
    {
        Collider2D[] colliders =
            Physics2D.OverlapCircleAll(
                transform.position,
                aidRadius,
                sproutLayer
            );

        foreach (var col in colliders)
        {
            var sprout =
                col.GetComponentInParent<SproutAndLightManager>();

            if (sprout != null && sprout.isPlayerNearby)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsNearWildSpore()
    {
        Collider2D sporeCollider =
            Physics2D.OverlapCircle(
                transform.position,
                pickupRadius,
                sporeLayer
            );

        return sporeCollider != null;
    }

    public GameObject CreateSpore()
    {
        if (_healthComponent == null ||
            _healthComponent.CurrentHealth < sporeHealthCost)
        {
            Debug.Log("Not enough health to create a spore!");
            return null;
        }

        Vector3 spawnPosition =
            attachPoint.position + Vector3.up * slideOffset;

        activeSpore = Instantiate(
            sporePrefab,
            spawnPosition,
            Quaternion.identity
        );

        slideCoroutine =
            StartCoroutine(SlideSporeIntoPlace());

        if (pickupOrCreateSFX != null)
            pickupOrCreateSFX.Play();

        DeductHealth(sporeHealthCost);

        return activeSpore;
    }

    private void DetachSpore()
    {
        if (FindObjectOfType<ButterflyFlyHandler>()
            ?.justDismounted == true)
        {
            Debug.Log(
                "Skipping DetachSpore() because Luna just dismounted."
            );

            return;
        }

        if (activeSpore != null)
        {
            if (slideCoroutine != null)
                StopCoroutine(slideCoroutine);

            slideCoroutine =
                StartCoroutine(SlideSporeOutAndDestroy());

            if (storeSporeSFX != null)
                storeSporeSFX.Play();

            RestoreHealth(healthReturnOnDetach);

            Debug.Log("Health restored by DetachSpore().");
        }
    }

    public void ResetSporeState()
    {
        Debug.Log("Resetting spore system state...");

        if (activeSpore != null)
        {
            Destroy(activeSpore);
            activeSpore = null;
        }

        isSliding = false;

        Debug.Log("Spore system fully reset.");
    }

    public void DestroyAttachedSpore(bool playStoreSound = false)
    {
        if (activeSpore != null)
        {
            if (slideCoroutine != null)
            {
                StopCoroutine(slideCoroutine);
                slideCoroutine = null;
            }

            if (playStoreSound && storeSporeSFX != null)
            {
                storeSporeSFX.Play();
            }

            Destroy(activeSpore);
            activeSpore = null;
            isSliding = false;

            Debug.Log(
                $"Attached spore destroyed. playStoreSound = {playStoreSound}"
            );
        }
    }

    private void DeductHealth(float amount)
    {
        if (_healthComponent == null)
            return;

        _healthComponent.Damage(
            amount,
            gameObject,
            0.5f,
            0f,
            Vector3.zero
        );

        UpdateHealthBar();
    }

    public void SetHealthLock(bool state)
    {
        Debug.Log($"Health lock set to: {state}");

        healthLocked = state;
    }

    private void RestoreHealth(float amount)
    {
        if (_healthComponent == null)
            return;

        if (healthLocked)
        {
            Debug.Log(
                "Health gain prevented due to recent dismount."
            );

            return;
        }

        _healthComponent.CurrentHealth = Mathf.Min(
            _healthComponent.CurrentHealth + amount,
            _healthComponent.MaximumHealth
        );

        UpdateHealthBar();

        Debug.Log(
            "Health AFTER restore: " +
            _healthComponent.CurrentHealth
        );
    }

    public void UpdateHealthBar()
    {
        if (_statusBarConnector != null &&
            _healthComponent != null)
        {
            var method = _statusBarConnector
                .GetType()
                .GetMethod(
                    "UpdateHealthBar",
                    System.Type.EmptyTypes
                );

            if (method != null)
            {
                _statusBarConnector.UpdateHealthBar();
            }
            else
            {
                _statusBarConnector.SendMessage(
                    "UpdateHealthBar",
                    new float[]
                    {
                        _healthComponent.CurrentHealth,
                        _healthComponent.MaximumHealth
                    },
                    SendMessageOptions.DontRequireReceiver
                );
            }
        }
    }

    private void AidSprout()
    {
        Debug.Log("Looking for a sprout to aid...");

        Collider2D[] colliders =
            Physics2D.OverlapCircleAll(
                transform.position,
                aidRadius,
                sproutLayer
            );

        if (equipmentController == null)
        {
            equipmentController =
                GetComponentInChildren<LunaEquipmentController>(true);
        }

        int sporeReduction = equipmentController != null
            ? equipmentController.CurrentFlowerSporeReduction
            : 0;

        foreach (var col in colliders)
        {
            SproutAndLightManager sprout =
                col.GetComponentInParent<SproutAndLightManager>();

            if (sprout != null && sprout.isPlayerNearby)
            {
                Debug.Log("Aiding sprout: " + col.name);

                sprout.ResetOnGrowth(sporeReduction);

                if (growFlowerSFX != null)
                    growFlowerSFX.Play();

                DestroyAttachedSpore();

                return;
            }
        }

        Debug.Log("No valid sprout found to aid.");
    }

    private void PickupWildSpore()
    {
        Debug.Log("Attempting to pick up a wild spore...");

        Collider2D sporeCollider =
            Physics2D.OverlapCircle(
                transform.position,
                pickupRadius,
                sporeLayer
            );

        if (sporeCollider != null)
        {
            Debug.Log($"Wild spore detected: {sporeCollider.name}");

            Destroy(sporeCollider.gameObject);

            Vector3 spawnPosition =
                attachPoint.position + Vector3.up * slideOffset;

            activeSpore = Instantiate(
                sporePrefab,
                spawnPosition,
                Quaternion.identity
            );

            slideCoroutine =
                StartCoroutine(SlideSporeIntoPlace());

            Debug.Log("Wild spore picked up and attached!");

            if (pickupOrCreateSFX != null)
                pickupOrCreateSFX.Play();
        }
    }

    IEnumerator SlideSporeIntoPlace()
    {
        isSliding = true;

        if (activeSpore == null)
        {
            Debug.LogWarning(
                "SlideSporeIntoPlace: activeSpore is null."
            );

            isSliding = false;
            yield break;
        }

        while (activeSpore != null &&
               Vector3.Distance(
                   activeSpore.transform.position,
                   attachPoint.position
               ) > 0.01f)
        {
            activeSpore.transform.position =
                Vector3.MoveTowards(
                    activeSpore.transform.position,
                    attachPoint.position,
                    slideSpeed * Time.deltaTime
                );

            yield return null;
        }

        if (activeSpore != null)
        {
            activeSpore.transform.SetParent(attachPoint);
            activeSpore.transform.localPosition = Vector3.zero;
        }

        isSliding = false;
    }

    IEnumerator SlideSporeOutAndDestroy()
    {
        isSliding = true;

        Vector3 targetPosition =
            attachPoint.position + Vector3.up * slideOffset;

        while (activeSpore != null &&
               Vector3.Distance(
                   activeSpore.transform.position,
                   targetPosition
               ) > 0.01f)
        {
            activeSpore.transform.position =
                Vector3.MoveTowards(
                    activeSpore.transform.position,
                    targetPosition,
                    slideSpeed * Time.deltaTime
                );

            yield return null;
        }

        if (activeSpore != null)
        {
            Destroy(activeSpore);
            activeSpore = null;
        }

        isSliding = false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, aidRadius);

        Gizmos.color = new Color(0.4f, 0.6f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }
}                