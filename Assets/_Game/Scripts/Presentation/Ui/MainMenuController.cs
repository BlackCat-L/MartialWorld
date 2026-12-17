using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EdgeGap.Presentation.Ui
{
    /// <summary>
    /// v0.1 main menu: Start Level 1 / Quit only.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] string levelSceneName = "L01_Inn";
        [SerializeField] Button startButton;
        [SerializeField] Button quitButton;

        void Awake()
        {
            if (startButton == null)
                startButton = FindButton("StartButton");
            if (quitButton == null)
                quitButton = FindButton("QuitButton");

            if (startButton != null)
            {
                startButton.onClick.RemoveListener(OnStartClicked);
                startButton.onClick.AddListener(OnStartClicked);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(OnQuitClicked);
                quitButton.onClick.AddListener(OnQuitClicked);
            }
        }

        void OnDestroy()
        {
            if (startButton != null)
                startButton.onClick.RemoveListener(OnStartClicked);
            if (quitButton != null)
                quitButton.onClick.RemoveListener(OnQuitClicked);
        }

        public void OnStartClicked()
        {
            if (string.IsNullOrWhiteSpace(levelSceneName))
            {
                Debug.LogError("[EdgeGap] MainMenu: levelSceneName is empty.");
                return;
            }

            SceneManager.LoadScene(levelSceneName);
        }

        public void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static Button FindButton(string objectName)
        {
            var go = GameObject.Find(objectName);
            return go != null ? go.GetComponent<Button>() : null;
        }
    }
}
