using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using PixelCrushers.DialogueSystem;

[DefaultExecutionOrder(-200)]
public class TeaStateManager : MonoBehaviour
{
    [Header("Spawn Settings")]
    [HideInInspector] public GameObject teapotPrefab;
    [HideInInspector] public KeyCode teaKey = KeyCode.E;
    public float lilyStoolSearchRadius = 1.5f;

    [Header("Held Cup Input Buffer")]
    [Tooltip("Prevents the same keypress that brewed the tea from immediately consuming it.")]
    public float postReceiveUseBlockTime = 0.2f;

    [Header("SFX")]
    public AudioSource spawnAudioSource;
    public AudioSource storeAudioSource;

    [Header("Hint Icon (shown when not near Lilystool)")]
    public GameObject lilystoolHintIcon;
    public float hintShowTime = 2f;

    [Header("Highlights")]
    public TeacupHighlight lunaHighlight;
    public float highlightTime = 1f;

    private TeacupInventory _teacupInventory;
    private TeacupReceiver _lastNpcHighlighted;
    private float lastCupReceivedTime = -999f;
    private static TeaStateManager instance;
    private static int lastReservedFrame = -1;

    public static bool PlayerHasTeacup => instance != null &&
        instance.isActiveAndEnabled && instance._teacupInventory != null &&
        instance._teacupInventory.HasTeacup();

    // Other E handlers must check this before acting. The frame marker also
    // protects the frame on which a cup is given away or consumed.
    public static bool BlocksInteractionInput =>
        lastReservedFrame == Time.frameCount ||
        (instance != null && instance.isActiveAndEnabled &&
         (PlayerHasTeacup || instance.FindOccupiedLilystool() != null));

    private void Awake()
    {
        teaKey = KeyCode.E;
        _teacupInventory = GetComponent<TeacupInventory>();
    }

    private void OnEnable() { instance = this; }
    private void OnDisable()
    {
        RemoveDrinkTargetHighlight();
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E) && BlocksInteractionInput)
        {
            lastReservedFrame = Time.frameCount;
            HandleTeaLogic();
        }

        if (_teacupInventory != null && _teacupInventory.HasTeacup())
            UpdateDrinkTargetHighlight();
        else
            RemoveDrinkTargetHighlight();
    }

    private LilyStool FindOccupiedLilystool()
    {
        LilyStool closest = null;
        float nearest = float.MaxValue;
        foreach (LilyStool stool in FindObjectsOfType<LilyStool>())
        {
            if (stool == null || !stool.PlayerOnLilypad) continue;
            float distance = ((Vector2)(stool.transform.position - transform.position)).sqrMagnitude;
            if (distance < nearest)
            {
                nearest = distance;
                closest = stool;
            }
        }
        return closest;
    }

    private void HandleTeaLogic()
    {
        if (_teacupInventory == null) return;

        if (_teacupInventory.HasTeacup())
        {
            if (Time.time - lastCupReceivedTime < postReceiveUseBlockTime) return;
            if (IsNearNPC())
                _teacupInventory.TryGiveTeacupToNPC();
            else
            {
                _teacupInventory.DrinkTeacup();
                DialogueLua.SetVariable("LunaConsumeTeaDone", true);
            }
            RemoveDrinkTargetHighlight();
            return;
        }

        LilyStool stool = FindOccupiedLilystool();
        if (stool == null || stool.CurrentTeapot == null) return;
        TeapotReceiver receiver = stool.CurrentTeapot.GetComponentInChildren<TeapotReceiver>(true);
        if (receiver == null || !receiver.CanBrew) return;

        GameObject cup = receiver.BrewTea();
        if (cup == null) return;

        _teacupInventory.ReceiveTeacup(cup);
        lastCupReceivedTime = Time.time;
        stool.NotifyTeapotDestroyed();
    }

    private void UpdateDrinkTargetHighlight()
    {
        TeacupReceiver npc = GetNearbyNPC();

        if (npc != null)
        {
            if (lunaHighlight != null)
                lunaHighlight.RemoveHighlight();

            if (_lastNpcHighlighted != npc)
            {
                if (_lastNpcHighlighted != null)
                    _lastNpcHighlighted.GetComponent<TeacupHighlight>()?.RemoveHighlight();

                npc.GetComponent<TeacupHighlight>()?.Highlight();
                _lastNpcHighlighted = npc;
            }
        }
        else
        {
            if (_lastNpcHighlighted != null)
            {
                _lastNpcHighlighted.GetComponent<TeacupHighlight>()?.RemoveHighlight();
                _lastNpcHighlighted = null;
            }

            if (lunaHighlight != null)
                lunaHighlight.Highlight();
        }
    }

    public void RemoveDrinkTargetHighlight()
    {
        if (_lastNpcHighlighted != null)
            _lastNpcHighlighted.GetComponent<TeacupHighlight>()?.RemoveHighlight();

        if (lunaHighlight != null)
            lunaHighlight.RemoveHighlight();

        _lastNpcHighlighted = null;
    }

    private void ShowLilystoolHint()
    {
        if (lilystoolHintIcon != null)
            StartCoroutine(ShowHintForSeconds());
    }

    private IEnumerator ShowHintForSeconds()
    {
        ToggleHintRenderers(true);
        yield return new WaitForSeconds(hintShowTime);
        ToggleHintRenderers(false);
    }

    private bool IsNearNPC()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 0.35f);
        foreach (Collider2D h in hits)
        {
            if (h.GetComponent<TeacupReceiver>() != null)
                return true;
        }
        return false;
    }

    private TeacupReceiver GetNearbyNPC()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 0.35f);
        foreach (Collider2D h in hits)
        {
            TeacupReceiver receiver = h.GetComponent<TeacupReceiver>();
            if (receiver != null)
                return receiver;
        }
        return null;
    }

    private void ToggleHintRenderers(bool visible)
    {
        if (lilystoolHintIcon == null)
            return;

        foreach (SpriteRenderer sr in lilystoolHintIcon.GetComponentsInChildren<SpriteRenderer>(true))
            sr.enabled = visible;

        foreach (Image img in lilystoolHintIcon.GetComponentsInChildren<Image>(true))
            img.enabled = visible;

        foreach (CanvasGroup cg in lilystoolHintIcon.GetComponentsInChildren<CanvasGroup>(true))
            cg.alpha = visible ? 1f : 0f;
    }
}
