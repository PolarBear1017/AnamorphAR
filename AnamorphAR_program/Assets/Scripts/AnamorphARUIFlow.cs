using UnityEngine;

/// <summary>
/// Small UI flow controller for the A_UI_Test scene. The success screen is
/// intentionally exposed as ShowSuccess() so the gameplay/checking system can
/// call it once the player has solved the anamorphic view.
/// </summary>
public sealed class AnamorphARUIFlow : MonoBehaviour
{
    public GameObject startPanel;
    public GameObject instructionsPanel;
    public GameObject gameplayPanel;
    public GameObject successPanel;
    public GameObject hintText;

    private void Start()
    {
        ShowStart();
    }

    public void ShowStart()
    {
        SetScreen(startPanel);
    }

    public void ShowInstructions()
    {
        SetScreen(instructionsPanel);
    }

    public void ShowGameplay()
    {
        if (hintText != null)
            hintText.SetActive(false);
        SetScreen(gameplayPanel);
    }

    public void ShowSuccess()
    {
        SetScreen(successPanel);
    }

    public void Restart()
    {
        if (hintText != null)
            hintText.SetActive(false);
        ShowStart();
    }

    public void ToggleHint()
    {
        if (hintText != null)
            hintText.SetActive(!hintText.activeSelf);
    }

    private void SetScreen(GameObject activeScreen)
    {
        if (startPanel != null) startPanel.SetActive(startPanel == activeScreen);
        if (instructionsPanel != null) instructionsPanel.SetActive(instructionsPanel == activeScreen);
        if (gameplayPanel != null) gameplayPanel.SetActive(gameplayPanel == activeScreen);
        if (successPanel != null) successPanel.SetActive(successPanel == activeScreen);
    }
}
