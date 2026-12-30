using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MainMenu : MonoBehaviour
{
    public Slider widthSlider;
    public Slider heightSlider;
    public TMP_Text widthLabel;
    public TMP_Text heightLabel;

    [Header("Player names")]
    public TMP_InputField player1NameInput; // empty = default "Player 1"
    public TMP_InputField player2NameInput; // empty = default "Player 2"

    [Header("Player icons")]
    public Button player1IconButton;   // button with player 1 icon slot
    public Button player2IconButton;   // button with player 2 icon slot
    public IconPickerDialog iconPicker; // shared icon picker dialog

    void Start()
    {
        // Keep the last used board size when returning from a match.
        BindSlider(widthSlider, widthLabel, GameSettings.BoardWidth);
        BindSlider(heightSlider, heightLabel, GameSettings.BoardHeight);

        widthSlider.onValueChanged.AddListener(v => GameSettings.BoardWidth = (int)v);
        heightSlider.onValueChanged.AddListener(v => GameSettings.BoardHeight = (int)v);
        GameSettings.IsTutorial = false; // left the tutorial through the Menu button

        BindName(player1NameInput, 1);
        BindName(player2NameInput, 2);

        // Load icons and saved player selection.
        PlayerIcons.EnsureLoaded();

        if (player1IconButton != null)
            player1IconButton.onClick.AddListener(OnPlayer1IconClicked);
        if (player2IconButton != null)
            player2IconButton.onClick.AddListener(OnPlayer2IconClicked);

        RefreshIconSlots();
    }

    static void BindSlider(Slider slider, TMP_Text label, int value)
    {
        slider.onValueChanged.AddListener(v => label.text = ((int)v).ToString());
        slider.value = value;
        label.text = ((int)slider.value).ToString();
    }

    static void BindName(TMP_InputField input, int id)
    {
        input.characterLimit = PlayerNames.MaxLength;
        input.SetTextWithoutNotify(PlayerNames.GetCustom(id));
        input.onEndEdit.AddListener(_ => SaveName(input, id));
    }

    // Saves the name and shows it back the way it was stored (trimmed, unsupported
    // characters removed). Empty text reveals the "Player N" placeholder.
    static void SaveName(TMP_InputField input, int id)
    {
        PlayerNames.Set(id, input.text);
        input.SetTextWithoutNotify(PlayerNames.GetCustom(id));
    }

    // Updates sprites on both slot buttons from the current selection.
    void RefreshIconSlots()
    {
        SetSlotSprite(player1IconButton, PlayerIcons.GetPlayer1Icon());
        SetSlotSprite(player2IconButton, PlayerIcons.GetPlayer2Icon());
    }

    // Draws the sprite on the button's child Image (named "IconImage" if present),
    // without changing the button's own colored background.
    static void SetSlotSprite(Button button, Sprite sprite)
    {
        if (button == null) return;

        Image iconImage = null;
        foreach (var img in button.GetComponentsInChildren<Image>(true))
        {
            if (img.gameObject == button.gameObject) continue; // button background
            iconImage = img;
            if (img.gameObject.name == "IconImage") break;     // prefer named child
        }
        if (iconImage == null) return;

        iconImage.sprite = sprite;
        iconImage.color = Color.white;
        iconImage.preserveAspect = true;
    }

    void OnPlayer1IconClicked()
    {
        if (iconPicker == null) return;
        iconPicker.Open(index =>
        {
            PlayerIcons.SetPlayer1Icon(index);
            RefreshIconSlots();
        });
    }

    void OnPlayer2IconClicked()
    {
        if (iconPicker == null) return;
        iconPicker.Open(index =>
        {
            PlayerIcons.SetPlayer2Icon(index);
            RefreshIconSlots();
        });
    }

    public void OnStartGameClicked()
    {
        // Play can be pressed while a name field is still being edited.
        SaveName(player1NameInput, 1);
        SaveName(player2NameInput, 2);

        GameSettings.BoardWidth = (int)widthSlider.value;
        GameSettings.BoardHeight = (int)heightSlider.value;

        // The very first Play goes through the tutorial, which then starts the match.
        if (TutorialProgress.IsCompleted) TutorialProgress.StartMatch();
        else TutorialProgress.StartTutorial(replay: false);
    }

    public void OnQuitClicked()
    {
        Application.Quit();
    }
}
