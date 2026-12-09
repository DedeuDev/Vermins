using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneLoader : MonoBehaviour
{
    // Ian: so a MainMenu liga este campo; nas outras cenas fica vazio.
    [SerializeField] private Button continueButton;

    // Ian: sem save o Continue ficava clicavel, e o clique so escrevia
    // "Nenhum save encontrado." no log, sem nada na tela. Agora ele ja
    // nasce apagado. O SaveSystem fica na propria MainMenu e pega a
    // instancia no Awake, entao no Start ela ja existe; voltando do jogo,
    // vale a instancia que veio com o DontDestroyOnLoad.
    private void Start()
    {
        if (continueButton == null)
            return;

        bool temSave = SaveSystem.Instance != null && SaveSystem.Instance.HasSave();
        continueButton.interactable = temSave;

        // Ian: o Color Tint do botao so pinta a placa; o texto e um TMP
        // filho e continuava claro. Sem save, apago ele perto do alfa da
        // placa (0,502).
        if (!temSave)
        {
            TMP_Text texto = continueButton.GetComponentInChildren<TMP_Text>(true);
            if (texto != null)
                texto.alpha = 0.5f;
        }
    }

    public void LoadGame()
    {
        // Ian: o QuestManager sobrevive a troca de cena, entao sem isto o New Game
        // na mesma sessao entrava na cidade com a quest do jogo anterior.
        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.ResetAllQuests();
        }

        // Ian: o jogo novo comeca na cidade, onde o guarda da a quest e o
        // bueiro leva pra dungeon. Direto na dungeon a HUBCity nunca
        // aparecia e a quest nao tinha como comecar.
        SceneManager.LoadScene("HUBCity");
    }

    public void SaveGame()
    {
        if (SaveSystem.Instance != null)
        {
            SaveSystem.Instance.SaveGame();
            HudWarnings.Show(HudWarning.GameSaved); // Ian: aviso "Jogo salvo" por cima da pausa
        }
    }

    public void LoadSavedGame()
    {
        if (SaveSystem.Instance != null)
        {
            SaveSystem.Instance.LoadGame();
        }
    }

    public void OpenOptions()
    {
        SceneManager.LoadScene("Options");
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame()
    {
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}