using UnityEngine;

/// <summary>
/// Um texto da tela e os numeros de que ele foi montado. So vira
/// string nova quando algum numero muda.
///
/// Existe por causa do lixo. Antes cada linha do PlayerDebugHUD era
/// montada com $"..." dentro do OnGUI, que roda mais de uma vez por
/// frame, e o painel ainda passava pelo GUILayout. Medi no Profiler: 8051
/// bytes de lixo por frame so no OnGUI do HUD. Na build isso dava uma
/// coleta de lixo por segundo, e com o Graphics Jobs ligado no D3D12 cada
/// coleta virava um engasgo na tela.
///
/// Guardo o GUIContent pronto, e nao so a string. Medi: um GUI.Label
/// com string gera uns 120 bytes por chamada, e com o GUIContent
/// guardado uns 50. Esses 50 sao do proprio Unity desenhando o texto,
/// e daqui nao da pra tirar.
///
/// Com isto, o fim do GUILayout e os textos remontados so quando
/// mudam, o HUD caiu de 9,5 KB de lixo por frame (8051 no OnGUI e 1433
/// no BeginGUI/EndGUI do Unity) pra uns 730 bytes, parado ou andando.
///
/// Era uma classe de dentro do PlayerDebugHUD. Tirei pra este arquivo
/// em 09/12 pra o GameHUD usar a mesma: la o HasChanged decide se o
/// TextMeshPro precisa remontar o texto, e o Content fica sem uso.
/// </summary>
public sealed class CachedText
{
    private bool isBuilt;
    private int a, b, c, d;

    public readonly GUIContent Content = new GUIContent(string.Empty);

    /// <summary>Verdadeiro se os numeros mudaram e o texto tem que ser remontado.</summary>
    public bool HasChanged(int a, int b = 0, int c = 0, int d = 0)
    {
        if (isBuilt && a == this.a && b == this.b && c == this.c && d == this.d)
            return false;

        isBuilt = true;
        this.a = a;
        this.b = b;
        this.c = c;
        this.d = d;
        return true;
    }

    public void Set(string valor)
    {
        Content.text = valor;
    }

    public void SetTooltip(string valor)
    {
        Content.tooltip = valor;
    }
}
