using UnityEngine;
using UnityEngine.SceneManagement;

public class SkipIntroScene : MonoBehaviour
{
    [Header("Skip Input")]
    public KeyCode skipKey = KeyCode.Escape;

    [Header("Scene")]
    public string nextSceneName;

    [Header("Optional Prompt")]
    public GameObject skipPrompt;
    public float promptDelay = 0f;

    private bool isLoading = false;
    private float elapsedTime = 0f;

    private void Start()
    {
        if (skipPrompt != null)
            skipPrompt.SetActive(promptDelay <= 0f);
    }

    private void Update()
    {
        if (isLoading)
            return;

        elapsedTime += Time.unscaledDeltaTime;

        if (elapsedTime < promptDelay)
            return;

        if (skipPrompt != null && !skipPrompt.activeSelf)
            skipPrompt.SetActive(true);

        if (Input.GetKeyDown(skipKey))
            SkipScene();
    }

    public void SkipScene()
    {
        if (isLoading)
            return;

        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

        if (string.IsNullOrWhiteSpace(nextSceneName))
        {
            if (nextIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogWarning("No next scene in build order.");
                return;
            }
        }
        else if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogWarning("Next scene is not available: " + nextSceneName);
            return;
        }

        isLoading = true;
        Time.timeScale = 1f;

        if (!string.IsNullOrWhiteSpace(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
        else
            SceneManager.LoadScene(nextIndex);
    }
}