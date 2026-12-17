using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace EdgeGap.Presentation.Ui
{
    /// <summary>
    /// Win / Lose overlay shell for L01.
    /// </summary>
    public sealed class MatchResultView : MonoBehaviour
    {
        [SerializeField] GameObject rootPanel;
        [SerializeField] TMP_Text titleLabel;
        [SerializeField] Button retryButton;
        [SerializeField] Button menuButton;

        void Awake()
        {
            if (rootPanel == null)
            {
                var go = GameObject.Find("ResultPanel");
                if (go != null)
                    rootPanel = go;
            }

            if (titleLabel == null)
            {
                var go = GameObject.Find("ResultTitle");
                if (go != null)
                    titleLabel = go.GetComponent<TMP_Text>();
            }

            if (retryButton == null)
            {
                var go = GameObject.Find("RetryButton");
                if (go != null)
                    retryButton = go.GetComponent<Button>();
            }

            if (menuButton == null)
            {
                var go = GameObject.Find("MenuButton");
                if (go != null)
                    menuButton = go.GetComponent<Button>();
            }

            if (retryButton != null)
            {
                retryButton.onClick.RemoveListener(OnRetry);
                retryButton.onClick.AddListener(OnRetry);
            }

            if (menuButton != null)
            {
                menuButton.onClick.RemoveListener(OnMenu);
                menuButton.onClick.AddListener(OnMenu);
            }

            Hide();
        }

        void OnDestroy()
        {
            if (retryButton != null)
                retryButton.onClick.RemoveListener(OnRetry);
            if (menuButton != null)
                menuButton.onClick.RemoveListener(OnMenu);
        }

        public void ShowVictory()
        {
            Show("Victory", "Stage 1 cleared");
        }

        public void ShowDefeat()
        {
            Show("Defeat", "Retry this stage");
        }

        public void Hide()
        {
            if (rootPanel != null)
                rootPanel.SetActive(false);
        }

        void Show(string title, string subtitle)
        {
            if (rootPanel != null)
                rootPanel.SetActive(true);
            if (titleLabel != null)
                titleLabel.text = string.IsNullOrEmpty(subtitle)
                    ? title
                    : string.Concat(title, System.Environment.NewLine, subtitle);
        }

        void OnRetry()
        {
            var active = SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(active);
        }

        void OnMenu()
        {
            SceneManager.LoadScene("MainMenu");
        }
    }
}
