using UnityEngine;
using UnityEngine.InputSystem;

public class PauseMenu : MonoBehaviour
{
    public GameObject pauseMenu;
    public GameObject optionsMenu;

    void Update()
    {
        // Ian: com o Game Over aberto o Esc nao faz nada. O Resume
        // despausaria o jogo por tras da tela de morte.
        if (GameOverScreen.IsOpen)
            return;

        // Ian: sem teclado ligado o Keyboard.current e nulo e isto estourava
        // NullReference todo frame nas 4 cenas de jogo.
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // Ian: sem pausa nem opcoes na tela, o Esc fecha primeiro a tela de
            // cima (loja, inventario, dialogo, escolha da dungeon) e nao pausa.
            if (!pauseMenu.activeSelf && (optionsMenu == null || !optionsMenu.activeSelf) && EscapeClose.CloseTop())
                return;

            // o optionsMenu nao existe na cena da dungeon, so na do menu principal.
            // sem essa checagem o ESC estourava aqui e o menu de pausa nunca abria.
            if (optionsMenu != null && optionsMenu.activeSelf)
            {
                BackToPause();
            }
            else if (pauseMenu.activeSelf)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    void Pause()
    {
        pauseMenu.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Resume()
    {
        pauseMenu.SetActive(false);
        Time.timeScale = 1f;
    }

    public void OpenOptions()
    {
        // saio antes de esconder o menu de pausa. se escondesse primeiro e estourasse
        // depois, o jogo ficava com timeScale 0 e nenhum botao na tela pra sair.
        if (optionsMenu == null)
        {
            Debug.LogWarning("Nao tem painel de opcoes nessa cena, o botao Options nao faz nada.", this);
            return;
        }

        pauseMenu.SetActive(false);
        optionsMenu.SetActive(true);
    }

    public void BackToPause()
    {
        if (optionsMenu != null)
        {
            optionsMenu.SetActive(false);
        }

        pauseMenu.SetActive(true);
    }
}
