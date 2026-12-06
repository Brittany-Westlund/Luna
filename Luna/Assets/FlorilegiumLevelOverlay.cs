using UnityEngine;
using UnityEngine.UI;
using PixelCrushers.DialogueSystem;
using MoreMountains.CorgiEngine;

[DefaultExecutionOrder(-200)]
public class FlorilegiumLevelOverlay : MonoBehaviour
{
    [System.Serializable]
    public class Spread
    {
        public GameObject pageObject;
        public string pageId;
        public bool availableFromStart = true;
    }

    [Header("Book UI")]
    public GameObject bookUIRoot;
    public GameObject[] objectsToHide;

    [Header("Spreads")]
    public Spread[] spreads;
    public bool openToLatestAvailable = true;

    [Header("Page Content")]
    public bool activateAllPageChildren = true;
    public bool restorePageOpacity = true;

    [Header("Page Turning")]
    public KeyCode previousPageKey = KeyCode.A;
    public KeyCode nextPageKey = KeyCode.D;
    public bool allowArrowKeys = true;
    public KeyCode closeBookKey = KeyCode.X;

    [Header("Movement Lock")]
    public bool lockHorizontalMovement = true;
    public CharacterHorizontalMovement lunaMovement;
    public string playerTag = "Player";

    [Header("Detection")]
    public float refreshInterval = 0.25f;

    private OpenBookTrigger[] worldBooks;
    private OpenBookTrigger activeBook;
    private OpenBookTrigger dismissedBook;

    private float nextRefresh;
    private int currentPage = -1;

    private bool movementLocked;
    private bool previousMovementForbidden;

    public bool IsOpen =>
        bookUIRoot != null &&
        bookUIRoot.activeInHierarchy;

    private void Start()
    {
        HideExcludedObjects();
        CloseBook();
        ResolvePlayerMovement();
    }

    private void Update()
    {
        if (worldBooks == null ||
            Time.unscaledTime >= nextRefresh)
        {
            worldBooks =
                FindObjectsOfType<OpenBookTrigger>();

            nextRefresh = Time.unscaledTime +
                Mathf.Max(0.05f, refreshInterval);
        }

        if (dismissedBook != null &&
            !IsWorldBookOpen(dismissedBook))
        {
            dismissedBook = null;
        }

        if (DialogueManager.isConversationActive)
        {
            CloseBook();
            return;
        }

        OpenBookTrigger foundBook = null;

        foreach (OpenBookTrigger book in worldBooks)
        {
            if (IsWorldBookOpen(book))
            {
                foundBook = book;
                break;
            }
        }

        if (foundBook == null)
        {
            dismissedBook = null;
            CloseBook();
            return;
        }

        if (foundBook == dismissedBook)
        {
            CloseBook();
            return;
        }

        if (foundBook != activeBook)
        {
            activeBook = foundBook;
            OpenBook();
        }

        if (!IsOpen)
            return;

        if (Input.GetKeyDown(closeBookKey))
        {
            dismissedBook = activeBook;
            CloseBook();
            return;
        }

        SetMovementLocked(lockHorizontalMovement);

        bool nextPressed =
            Input.GetKeyDown(nextPageKey) ||
            Input.GetKeyDown(KeyCode.D) ||
            (allowArrowKeys &&
             Input.GetKeyDown(KeyCode.RightArrow));

        bool previousPressed =
            Input.GetKeyDown(previousPageKey) ||
            Input.GetKeyDown(KeyCode.A) ||
            (allowArrowKeys &&
             Input.GetKeyDown(KeyCode.LeftArrow));

        if (nextPressed)
            TurnPage(1);
        else if (previousPressed)
            TurnPage(-1);
    }

    private bool IsWorldBookOpen(OpenBookTrigger book)
    {
        return book != null &&
               book.isActiveAndEnabled &&
               book.IsInteractionEnabled() &&
               book.IsOpen();
    }

    private bool IsAvailable(int index)
    {
        if (spreads == null ||
            index < 0 ||
            index >= spreads.Length)
            return false;

        Spread spread = spreads[index];

        return spread != null &&
               spread.pageObject != null &&
               (spread.availableFromStart ||
                FlorilegiumProgress.IsUnlocked(
                    spread.pageId));
    }

    private void OpenBook()
    {
        currentPage = -1;

        if (spreads == null)
            return;

        for (int i = 0; i < spreads.Length; i++)
        {
            if (!IsAvailable(i))
                continue;

            currentPage = i;

            if (!openToLatestAvailable)
                break;
        }

        ShowPage(currentPage);

        if (bookUIRoot != null)
            bookUIRoot.SetActive(currentPage >= 0);

        SetMovementLocked(
            IsOpen && lockHorizontalMovement);
    }

    private void CloseBook()
    {
        activeBook = null;

        if (bookUIRoot != null &&
            bookUIRoot.activeSelf)
        {
            bookUIRoot.SetActive(false);
        }

        SetMovementLocked(false);
    }

    private void TurnPage(int direction)
    {
        if (spreads == null || currentPage < 0)
            return;

        int index = currentPage + direction;

        while (index >= 0 &&
               index < spreads.Length)
        {
            if (IsAvailable(index))
            {
                ShowPage(index);
                return;
            }

            index += direction;
        }
    }

    private void ShowPage(int index)
    {
        if (spreads == null)
            return;

        currentPage = index;

        for (int i = 0; i < spreads.Length; i++)
        {
            if (spreads[i] == null ||
                spreads[i].pageObject == null)
                continue;

            GameObject page =
                spreads[i].pageObject;

            bool selected = i == index;

            if (selected)
                PreparePageContent(page.transform);

            page.SetActive(selected);
        }

        HideExcludedObjects();
    }

    private void PreparePageContent(Transform target)
    {
        if (target == null ||
            IsExcluded(target.gameObject))
            return;

        if (activateAllPageChildren)
            target.gameObject.SetActive(true);

        if (restorePageOpacity)
        {
            foreach (Graphic graphic
                in target.GetComponents<Graphic>())
            {
                Color color = graphic.color;
                color.a = 1f;

                graphic.color = color;
                graphic.enabled = true;
            }

            foreach (CanvasGroup group
                in target.GetComponents<CanvasGroup>())
            {
                group.alpha = 1f;
                group.ignoreParentGroups = false;
            }
        }

        foreach (Transform child in target)
        {
            PreparePageContent(child);
        }
    }

    private bool IsExcluded(GameObject target)
    {
        if (objectsToHide == null)
            return false;

        foreach (GameObject obj in objectsToHide)
        {
            if (obj == target)
                return true;
        }

        return false;
    }

    private void HideExcludedObjects()
    {
        if (objectsToHide == null)
            return;

        foreach (GameObject obj in objectsToHide)
        {
            if (obj != null)
                obj.SetActive(false);
        }
    }

    private void ResolvePlayerMovement()
    {
        if (lunaMovement != null)
            return;

        GameObject player =
            GameObject.FindGameObjectWithTag(playerTag);

        if (player != null)
        {
            lunaMovement =
                player.GetComponentInChildren
                    <CharacterHorizontalMovement>();
        }
    }

    private void SetMovementLocked(bool locked)
    {
        if (locked)
        {
            if (lunaMovement == null)
            {
                movementLocked = false;
                ResolvePlayerMovement();
            }

            if (lunaMovement == null)
                return;

            if (!movementLocked)
            {
                previousMovementForbidden =
                    lunaMovement.MovementForbidden;

                movementLocked = true;
            }

            lunaMovement.MovementForbidden = true;
            lunaMovement.SetHorizontalMove(0f);
        }
        else if (movementLocked)
        {
            if (lunaMovement != null)
            {
                lunaMovement.MovementForbidden =
                    previousMovementForbidden;
            }

            movementLocked = false;
        }
    }

    private void OnDisable()
    {
        CloseBook();
        dismissedBook = null;
    }
}