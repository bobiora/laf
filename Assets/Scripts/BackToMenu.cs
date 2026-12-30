using UnityEngine;
using UnityEngine.SceneManagement;

// In-game Menu button. The button sits right under the board, so a stray tap must not throw
// the match away: once a line has been drawn it asks for confirmation first.
public class BackToMenu : MonoBehaviour
{
    [Tooltip("Confirmation dialog. If empty, the button leaves immediately.")]
    [SerializeField] private GameObject confirmDialog;

    // Menu button.
    public void RequestMenu()
    {
        GameManager gm = GameManager.Instance;
        bool matchInProgress = gm != null && gm.MoveCount > 0 && !gm.isGameOver
                               && !GameSettings.IsTutorial;

        if (matchInProgress && confirmDialog != null) confirmDialog.SetActive(true);
        else GoToMenu();
    }

    // Dialog: "Stay".
    public void CancelMenu()
    {
        if (confirmDialog != null) confirmDialog.SetActive(false);
    }

    // Dialog: "Leave".
    public void GoToMenu()
    {
        SceneManager.LoadScene("MainMenu");
    }
}
