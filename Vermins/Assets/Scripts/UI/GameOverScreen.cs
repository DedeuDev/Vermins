using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Arquivo do Ian. A tela de Game Over: "Voce morreu" e tres botoes.
/// Quem cria e o PlayerDeath, que espera o clipe de morte, chama o FadeIn
/// e depois o Open. Aberta, ela pausa o jogo (timeScale 0).
///
/// Morrer guarda tudo desde 04/12 (ver CrossSceneState): tentar de novo
/// e voltar pra cidade levam XP, equipamento, ouro e mochila, com a vida
/// cheia, e perdem so a dungeon, que e gerada de novo. O menu principal
/// nao leva nada: quem volta pro jogo entra pelo save.
///
/// O visual e o do menu de pausa do Rogger (sprite Botoes, LiberationSans,
/// texto creme) e mora no GameOverScreen.prefab, pra ele poder trocar sem
/// mexer aqui. Os botoes sao ligados por codigo, entao o prefab nao
/// precisa de evento arrastado no Inspector.
/// </summary>
public class GameOverScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button cityButton;
    [SerializeField] private Button mainMenuButton;

    [Tooltip("Cena da cidade. Morrendo nela, o botao de voltar some.")]
    [SerializeField] private string cityScene = "HUBCity";

    [SerializeField] private string mainMenuScene = "MainMenu";

    /// <summary>
    /// Verdadeiro do momento em que a tela nasce ate a troca de cena. O
    /// PauseMenu le pra ignorar o Esc: o Resume dele despausaria o jogo
    /// por tras da tela.
    /// </summary>
    public static bool IsOpen { get; private set; }

    private bool leaving;

    // Campo estatico nao zera sozinho quando o editor entra em Play sem
    // recarregar o dominio.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
    }

    private void Awake()
    {
        retryButton.onClick.AddListener(Retry);
        cityButton.onClick.AddListener(ReturnToCity);
        mainMenuButton.onClick.AddListener(GoToMainMenu);

        cityButton.gameObject.SetActive(SceneManager.GetActiveScene().name != cityScene);

        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    private void OnEnable()
    {
        IsOpen = true;
    }

    private void OnDisable()
    {
        IsOpen = false;
    }

    /// <summary>
    /// Escurece a tela com o texto e os botoes ainda sem clique. Em tempo
    /// sem escala, pra nao depender do timeScale de quem chamou.
    /// </summary>
    public IEnumerator FadeIn(float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / duration;
            yield return null;
        }

        group.alpha = 1f;
    }

    /// <summary>Libera os botoes e pausa o jogo.</summary>
    public void Open()
    {
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        Time.timeScale = 0f;
    }

    public void Retry()
    {
        CrossSceneState.CaptureForRespawn();

        // Pelo caminho e nao pelo buildIndex: cena fora do Build Settings
        // recebe um buildIndex inventado no editor.
        Leave(SceneManager.GetActiveScene().path);
    }

    public void ReturnToCity()
    {
        CrossSceneState.CaptureForRespawn();
        Leave(cityScene);
    }

    public void GoToMainMenu()
    {
        Leave(mainMenuScene);
    }

    private void Leave(string scene)
    {
        // Dois cliques no mesmo frame carregariam a cena duas vezes.
        if (leaving)
            return;

        leaving = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }
}
