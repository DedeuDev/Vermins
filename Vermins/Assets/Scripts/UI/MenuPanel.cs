using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Arquivo do Ian. Painel simples que abre por cima do menu principal e
/// fecha no Voltar ou no Esc. E o das telas de Ajuda e Creditos, que a
/// Etapa 5 pede (HelpScreen.prefab e CreditsScreen.prefab).
///
/// O painel comeca desligado na cena. O botao do menu chama o Open pelo
/// evento do Inspector; o Voltar e ligado aqui por codigo, entao o prefab
/// nao depende de evento arrastado.
/// </summary>
public class MenuPanel : MonoBehaviour
{
    [SerializeField] private Button closeButton;

    private void Awake()
    {
        closeButton.onClick.AddListener(Close);
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }
}
