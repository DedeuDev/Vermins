using UnityEngine;

[CreateAssetMenu(fileName = "NovoBossLadinoDados", menuName = "IA/Dados de Boss Ladino")]
public class BossLadinoDataSO : BossDataSO
{
    [Header("Movimentação")]
    public float velocidadeNativo = 4.5f;
    public float velocidadeFurtivo = 6.5f;
    public float distanciaSegura = 7.0f;

    // Ian: o Ladino fugia sem pausa e o golpe basico nunca alcancava. Agora
    // ele foge em arrancadas: foge fleeBurstDuration e para restDuration
    // (segue atirando), que e a janela pra bater.
    [Header("Fuga em arrancadas")]
    public float fleeBurstDuration = 1.5f;
    public float restDuration = 1.5f;

    [Header("Ataque Ranged (Besta)")]
    public float alcanceBesta = 10.0f;
    public float cooldownFlechaFase1 = 1.8f;
    public float cooldownFlechaFase2 = 1.0f;
    public GameObject prefabFlecha;
    public Transform pontoDisparo;

    [Header("Habilidade: Bomba de Veneno")]
    public float cooldownVeneno = 8.0f;
    public GameObject prefabPocaVeneno;

    [Header("Habilidade: Furtividade / Invisibilidade")]
    public float tempoInvisivel = 2.5f;
    public float cooldownInvisibilidadeFase2 = 12.0f;
    public GameObject prefabEfeitoFumaca;
}