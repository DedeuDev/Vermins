using UnityEngine;

/// <summary>
/// O vendedor da loja da HUB. O clique chega pelo PlayerInteractor, igual
/// as outras pessoas da HUB: de longe o lobo anda ate aqui, e perto chama o
/// Interact, que abre o ShopPanel.
///
/// Fica na banca embaixo da "Placa Loja", e o BoxCollider dela e o que o
/// clique acerta. Usei a banca, e nao um dos ratos da Lyv, porque os 4
/// ratos sao os modelos dos inimigos e dos chefes: um deles vendendo na
/// praca confundiria quem acabou de apanhar dele na dungeon.
///
/// O ShopPanel mora no GameHUD do Player, e o Player nasce de novo em cada
/// cena, entao procuro na hora do clique, e nao no Awake.
/// </summary>
[DisallowMultipleComponent]
public class ShopVendor : MonoBehaviour, IInteractable
{
    private Collider body;

    /// <summary>O collider da banca, pra medir a distancia ate o lobo.</summary>
    public Collider Body
    {
        get
        {
            if (body == null)
                body = GetComponentInChildren<Collider>();
            return body;
        }
    }

    public void Interact()
    {
        var painel = FindFirstObjectByType<ShopPanel>(FindObjectsInactive.Include);

        if (painel == null)
        {
            Debug.LogWarning("ShopVendor: nenhum ShopPanel na cena (o GameHUD do Player nao esta aqui?).", this);
            return;
        }

        painel.Open(this);
    }
}
