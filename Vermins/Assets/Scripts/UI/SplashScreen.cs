using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Arquivo do Ian. A abertura com o logo da PUC Minas, que a Etapa 5 pede
/// entre as telas obrigatorias. Mora na cena Splash, a primeira do Build
/// Settings: o logo aparece, fica um pouco e some, e entao carrega o
/// MainMenu. Clique ou tecla pula direto pro menu.
///
/// Sem imagem no campo logo, mostro o texto "PUC Minas" no lugar. O
/// arquivo do logo ainda nao chegou (04/12); quando chegar, e so arrastar
/// o sprite no Image da cena que o texto some sozinho.
///
/// Tempo sem escala: o timeScale pode vir 0 de um Game Over ou pausa
/// numa sessao do editor.
/// </summary>
public class SplashScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image logo;

    [Tooltip("O texto que fica no lugar do logo enquanto nao tem imagem.")]
    [SerializeField] private GameObject placeholder;

    [SerializeField, Min(0f)] private float fadeIn = 0.8f;
    [SerializeField, Min(0f)] private float hold = 1.6f;
    [SerializeField, Min(0f)] private float fadeOut = 0.8f;
    [SerializeField] private string nextScene = "MainMenu";

    private bool leaving;

    private IEnumerator Start()
    {
        bool hasLogo = logo.sprite != null;
        logo.gameObject.SetActive(hasLogo);
        placeholder.SetActive(!hasLogo);
        group.alpha = 0f;

        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fadeIn;
            yield return null;
        }

        group.alpha = 1f;

        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
            yield return null;

        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / fadeOut;
            yield return null;
        }

        Leave();
    }

    private void Update()
    {
        bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        bool pressed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;

        if (clicked || pressed)
            Leave();
    }

    private void Leave()
    {
        if (leaving)
            return;

        leaving = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(nextScene);
    }
}
