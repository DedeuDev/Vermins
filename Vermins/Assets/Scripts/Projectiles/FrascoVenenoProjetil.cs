using UnityEngine;

public class FrascoVenenoProjetil : MonoBehaviour
{
    [SerializeField] private float velocidade = 8f;
    [SerializeField] private float alturaArco = 3f;
    [SerializeField] private GameObject prefabPocaVeneno;

    private Vector3 pontoInicial;
    private Vector3 pontoDestinoChao;
    private float progresso = 0f;
    private float distanciaTotal;

    public void Inicializar(Vector3 origem, Vector3 alvoPlayer, GameObject pocaPrefab)
    {
        pontoInicial = origem;
        prefabPocaVeneno = pocaPrefab;

        // Calcula a posição do chão ignorando a colisão com o Player
        pontoDestinoChao = EncontrarPontoNoChao(alvoPlayer);
        distanciaTotal = Vector3.Distance(pontoInicial, pontoDestinoChao);
    }

    void Update()
    {
        // Ian: com distancia zero o frasco ficava parado no ar pra sempre.
        // Origem em cima do alvo: a poca cai na hora.
        if (distanciaTotal <= 0.01f)
        {
            CriarPocaNoChao();
            return;
        }

        progresso += (velocidade / distanciaTotal) * Time.deltaTime;

        if (progresso < 1.0f)
        {
            Vector3 posicaoAtual = Vector3.Lerp(pontoInicial, pontoDestinoChao, progresso);
            posicaoAtual.y += Mathf.Sin(progresso * Mathf.PI) * alturaArco;
            transform.position = posicaoAtual;
        }
        else
        {
            CriarPocaNoChao();
        }
    }

    private Vector3 EncontrarPontoNoChao(Vector3 posicaoAlvo)
    {
        // Ian: o RaycastAll nao ignorava trigger nem vinha em ordem, entao
        // parava no PlacementBounds da sala (trigger com topo a 3 m) e a
        // poca nascia no ar. O BossTools ignora trigger e quem anda e pega
        // o chao mais alto. Sem chao, fica a 0,02 m como antes.
        return BossTools.GroundBelow(posicaoAlvo, 0.02f);
    }

    private void CriarPocaNoChao()
    {
        if (prefabPocaVeneno != null)
        {
            // Instancia a poça ligeiramente acima da superfície do chão (0.02f)
            Vector3 posicaoFinal = pontoDestinoChao + new Vector3(0, 0.02f, 0);
            Instantiate(prefabPocaVeneno, posicaoFinal, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}