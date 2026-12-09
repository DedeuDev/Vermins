using System;
using UnityEngine;

/// <summary>Os avisos curtos que aparecem na caixa do meio da tela.</summary>
public enum HudWarning
{
    BackpackFull,
    BeltFull,
    FullHealth,
    NoPotions,
    GameSaved,
    InCombat,
}

/// <summary>
/// Canal dos avisos curtos ("Mochila cheia", "Vida cheia", "Jogo salvo"...).
/// Antes essas 5 situacoes passavam sem aviso nenhum: o item ou a pocao
/// ficava no chao, o Q nao fazia nada e o salvar so aparecia no log.
///
/// Quem percebe a situacao chama o Show, e o GameHUD, que assina o Raised,
/// desenha na mesma caixa do "Em combate". Deixei estatico pra quem chama
/// nao precisar achar a HUD: a pocao no chao e o menu de pausa nao tem
/// referencia nenhuma pro Player. Sem a HUD na cena, ninguem assina e o
/// aviso so nao aparece.
///
/// Passar o enum nao aloca nada: o texto e fixo e fica na HUD.
/// </summary>
public static class HudWarnings
{
    public static event Action<HudWarning> Raised;

    public static void Show(HudWarning aviso) => Raised?.Invoke(aviso);

    // O projeto hoje recarrega o dominio ao dar play, e o evento volta
    // vazio sozinho. Se alguem desligar isso no Enter Play Mode Options,
    // sem esta limpeza o evento guardaria a HUD destruida da rodada anterior.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Raised = null;
}
