using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class FlorilegiumFlowerReveal : MonoBehaviour
{
    [Header("Reveal Settings")]
    [Min(1)] public int requiredFlowers = 1;
    [Min(0f)] public float fadeInDuration = 1f;
    [Min(0f)] public float fadeOutDuration = 0.25f;

    [Header("Runtime Debug")]
    [SerializeField] private LilyStool detectedLilystool;
    [SerializeField] private GameObject detectedTeapot;
    [SerializeField] private int detectedFlowers;
    [SerializeField] private float currentAlpha;

    private CanvasGroup canvasGroup;
    private LilyStool[] lilystools;
    private float nextRefreshTime;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
    }

    private void OnEnable()
    {
        canvasGroup.alpha = 0f;
        RefreshLilystools();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextRefreshTime)
            RefreshLilystools();

        DetectFlowers();

        bool shouldReveal = detectedFlowers >= requiredFlowers;

        float targetAlpha = shouldReveal ? 1f : 0f;

        float duration = shouldReveal
            ? fadeInDuration
            : fadeOutDuration;

        canvasGroup.alpha = duration <= 0f
            ? targetAlpha
            : Mathf.MoveTowards(
                canvasGroup.alpha,
                targetAlpha,
                Time.unscaledDeltaTime / duration
            );

        currentAlpha = canvasGroup.alpha;
    }

    private void RefreshLilystools()
    {
        lilystools = FindObjectsOfType<LilyStool>();
        nextRefreshTime = Time.unscaledTime + 0.25f;
    }

    private void DetectFlowers()
    {
        detectedLilystool = null;
        detectedTeapot = null;
        detectedFlowers = 0;

        if (lilystools == null)
            return;

        foreach (LilyStool stool in lilystools)
        {
            if (stool == null ||
                !stool.isActiveAndEnabled ||
                !stool.PlayerOnLilypad ||
                stool.CurrentTeapot == null)
                continue;

            TeapotReceiver receiver =
                stool.CurrentTeapot
                    .GetComponentInChildren<TeapotReceiver>(true);

            if (receiver == null)
                continue;

            detectedLilystool = stool;
            detectedTeapot = stool.CurrentTeapot;
            detectedFlowers = receiver.GetIngredientCount();

            return;
        }
    }
}