using UnityEngine;

public class GameSettings
{
    public static int BoardWidth = 4;
    public static int BoardHeight = 4;

    // The Game scene runs the guided tutorial on its own small board instead of a match.
    public const int TutorialBoardSize = 3;
    public static bool IsTutorial;
    // Started from the rules card (Skip returns to the menu), not by the first Play.
    public static bool IsTutorialReplay;
}
