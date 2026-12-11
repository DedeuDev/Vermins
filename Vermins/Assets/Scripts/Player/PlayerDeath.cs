using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// O que acontece quando o jogador morre: depois do clipe de morte, a
/// tela de Game Over escurece por cima e espera o jogador escolher.
///
/// Ate 04/12 a tela so escurecia, mostrava "Voce morreu" e recarregava a
/// cena sozinha. A Etapa 5 pede uma tela de Game Over de verdade, e
/// junto mudou o castigo: morrer guarda tudo (XP, equipamento, ouro e
/// mochila), como no Diablo 4, e perde so a dungeon. Quem cuida disso e
/// a GameOverScreen, pelo CrossSceneState.CaptureForRespawn.
///
/// Recarregar continua sendo o jeito de renascer: zera de uma vez
/// inimigos, flechas, poca de veneno e dungeon gerada, sem eu precisar
/// lembrar do estado de cada coisa.
///
/// Fica no Player.prefab, entao vale em qualquer cena que usar o prefab.
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerDeath : MonoBehaviour
{
    [Header("Tempo")]
    [Tooltip("Segundos entre morrer e a tela comecar a escurecer. O " +
             "clipe de morte tem 3.63 s, mas nao precisa ver ate o fim.")]
    [SerializeField] private float fadeDelay = 1.2f;

    [SerializeField] private float fadeDuration = 1f;

    [Tooltip("Segundos com a tela escura antes de recarregar sozinho, " +
             "quando ninguem vai clicar: com o DungeonBot rodando ou sem " +
             "o prefab da tela.")]
    [SerializeField] private float holdDuration = 1.8f;

    [Header("Tela")]
    [Tooltip("O GameOverScreen.prefab.")]
    [SerializeField] private GameOverScreen gameOverPrefab;

    private Health health;
    private bool isDying;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        health.OnDied += HandleDied;
    }

    private void OnDisable()
    {
        health.OnDied -= HandleDied;
    }

    private void HandleDied(Health _)
    {
        // O Health ja nao dispara OnDied duas vezes, mas se um dia
        // alguem chamar Revive e o jogador morrer de novo durante a
        // espera, sem isso seriam duas telas na fila.
        if (isDying)
            return;

        isDying = true;
        StartCoroutine(ShowGameOver());
    }

    private IEnumerator ShowGameOver()
    {
        yield return new WaitForSeconds(fadeDelay);

        if (gameOverPrefab == null)
        {
            Debug.LogWarning("PlayerDeath: sem o GameOverScreen.prefab, recarrego sozinho.", this);
            yield return new WaitForSeconds(holdDuration);
            CrossSceneState.CaptureForRespawn();
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
            yield break;
        }

        GameOverScreen screen = Instantiate(gameOverPrefab);
        yield return screen.FadeIn(fadeDuration);

        // O bot joga sozinho e nao clica: com ele rodando, a rodada
        // seguinte comeca quando a cena voltar, como antes da tela. Na
        // Release o bot nem compila.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DungeonBot.IsRunning)
        {
            yield return new WaitForSecondsRealtime(holdDuration);
            screen.Retry();
            yield break;
        }
#endif

        screen.Open();
    }
}
