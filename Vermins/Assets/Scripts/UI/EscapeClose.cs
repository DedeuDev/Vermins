using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arquivo do Ian. O Esc fecha a tela de cima, uma por vez, e so abre a
/// pausa quando nao sobra nenhuma (igual o Diablo 4).
///
/// Cada tela chama Watch(painel, fechar) uma vez, no Awake ou no Start. Ponho
/// este componente no proprio painel: ele entra na pilha no OnEnable e sai no
/// OnDisable. Assim a ordem da pilha e a ordem em que as telas abriram, nao
/// importa qual script ligou o painel, e nenhum prefab precisa mudar.
///
/// Quem le o Esc e so a pausa (PauseMenu, SandboxPauseMenu). Ela chama
/// CloseTop antes de pausar: se fechou alguma tela, nao pausa. Um Esc faz uma
/// coisa so, e a ordem do Update entre os scripts nao importa, porque as telas
/// nao leem o Esc.
/// </summary>
[DisallowMultipleComponent]
public sealed class EscapeClose : MonoBehaviour
{
    // A lista e estatica e nao aloca no uso: Add e Remove so quando uma tela
    // abre ou fecha. Com 8 lugares cabe toda tela do jogo junto.
    private static readonly List<EscapeClose> open = new List<EscapeClose>(8);

    private Action close;

    /// <summary>Quantas telas estao abertas agora.</summary>
    public static int OpenCount => open.Count;

    /// <summary>
    /// Liga o painel ao Esc. Chamar de novo no mesmo painel nao faz nada: na
    /// HUB sao 2 InventoryUI apontando pro mesmo painel.
    /// </summary>
    public static void Watch(GameObject panel, Action fechar)
    {
        if (panel == null || fechar == null) return;
        if (panel.TryGetComponent(out EscapeClose existente))
        {
            if (existente.close == null) existente.close = fechar;
            return;
        }
        // AddComponent num painel ativo chama o OnEnable antes do close estar
        // pronto; o CloseTop trata isso desligando o painel direto.
        var watcher = panel.AddComponent<EscapeClose>();
        watcher.close = fechar;
    }

    /// <summary>
    /// Fecha a tela aberta por ultimo. Devolve true se fechou alguma, e ai
    /// quem chamou (a pausa) nao faz mais nada com esse Esc.
    /// </summary>
    public static bool CloseTop()
    {
        while (open.Count > 0)
        {
            var topo = open[open.Count - 1];
            if (topo == null || !topo.isActiveAndEnabled)
            {
                open.RemoveAt(open.Count - 1);
                continue;
            }
            if (topo.close != null) topo.close();
            // Se o fechar da tela nao desligou o painel, desligo eu: senao o
            // Esc ficaria preso nessa tela pra sempre.
            if (topo != null && topo.isActiveAndEnabled) topo.gameObject.SetActive(false);
            return true;
        }
        return false;
    }

    private void OnEnable()
    {
        open.Remove(this);
        open.Add(this);
    }

    private void OnDisable()
    {
        open.Remove(this);
    }

    // Play sem recarregar o dominio: a lista estatica sobraria do play anterior.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        open.Clear();
    }
}
