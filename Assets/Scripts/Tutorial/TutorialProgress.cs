using UnityEngine.SceneManagement;

// Saved tutorial/hint flags and the scene switches into and out of the tutorial.
public static class TutorialProgress
{
    const string CompletedKey = "tutorial_completed";

    static string HintKey(RuleHints.Hint hint) => $"hint_{hint}_shown";

    public static bool IsCompleted => SaveSystem.Current.LoadInt(CompletedKey, 0) == 1;

    public static void MarkCompleted()
    {
        SaveSystem.Current.SaveInt(CompletedKey, 1);
        SaveSystem.Current.Flush();
    }

    // True only the first time it is asked about a given hint.
    public static bool TryUseHint(RuleHints.Hint hint)
    {
        if (SaveSystem.Current.LoadInt(HintKey(hint), 0) == 1) return false;
        SaveSystem.Current.SaveInt(HintKey(hint), 1);
        SaveSystem.Current.Flush();
        return true;
    }

    public static void StartTutorial(bool replay)
    {
        if (replay)
        {
            foreach (RuleHints.Hint hint in System.Enum.GetValues(typeof(RuleHints.Hint)))
                SaveSystem.Current.DeleteKey(HintKey(hint));
            SaveSystem.Current.Flush();
        }

        GameSettings.IsTutorial = true;
        GameSettings.IsTutorialReplay = replay;
        SceneManager.LoadScene("Game");
    }

    public static void StartMatch()
    {
        GameSettings.IsTutorial = false;
        SceneManager.LoadScene("Game");
    }
}
