using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Arquivo do Ian. Faz o Esc apertar o botao Voltar de uma tela que nao tem
/// pausa, como a cena Options: o Esc chama o mesmo onClick do botao. So age
/// com o botao visivel e clicavel.
/// </summary>
[RequireComponent(typeof(Button))]
public sealed class EscapeButton : MonoBehaviour
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
        if (button.IsInteractable()) button.onClick.Invoke();
    }
}
