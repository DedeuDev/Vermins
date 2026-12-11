using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class BossMonge : MonoBehaviour
{
    [Header("Configurações")]
    [SerializeField] private BossMongeDataSO dados;
    [SerializeField] private Transform player;

    [Header("Referências Visuais e Pontos de Efeito")]
    [SerializeField] private Transform pontoImpactoTerremoto;
    [SerializeField] private Transform pontoEscudoKi;

    private NavMeshAgent agent;
    private BossStats stats;

    private float timerAtaqueMelee;
    private float timerTerremoto;
    private float timerEscudoKi;

    private bool estaExecutandoAcao = false;
    private bool escudoAtivo = false;
    private GameObject instanciaEscudo;
    private GameObject indicadorChao; // Ian: guardado pro OnDisable apagar

    // Propriedade pública para consulta em outros scripts
    public bool EscudoAtivo => escudoAtivo;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        stats = GetComponent<BossStats>();

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (dados != null && agent != null)
        {
            agent.speed = dados.velocidadeCaminhada;
        }

        if (stats != null)
        {
            stats.OnMudancaFase += TratarMudancaFase;
        }
    }

    void Update()
    {
        if (player == null || dados == null || estaExecutandoAcao) return;

        AtualizarTimers();

        float distanciaPlayer = Vector3.Distance(transform.position, player.position);

        LookAtPlayer();

        if (stats != null && stats.FaseAtual == 1)
        {
            ExecutarComportamentoFase1(distanciaPlayer, dados.velocidadeCaminhada);
        }
        else
        {
            ExecutarComportamentoFase2(distanciaPlayer);
        }
    }

    private void AtualizarTimers()
    {
        timerAtaqueMelee += Time.deltaTime;
        timerTerremoto += Time.deltaTime;
        timerEscudoKi += Time.deltaTime;
    }

    // Ian: a velocidade entra por parametro. A fase 2 punha a de
    // aproximacao (6) e chamava este metodo, que voltava pra de caminhada
    // (2) todo frame: o Monge nunca corria na fase 2.
    private void ExecutarComportamentoFase1(float distancia, float velocidade)
    {
        // 1. Habilidade: Terremoto (se o jogador estiver no alcance e cooldown pronto)
        if (timerTerremoto >= dados.cooldownTerremoto && distancia <= dados.alcanceDecisaoTerremoto)
        {
            StartCoroutine(RotinaTerremoto());
            return;
        }

        // 2. Ataque Melee
        if (distancia <= dados.alcanceAtaqueMelee)
        {
            agent.isStopped = true;

            if (timerAtaqueMelee >= dados.cooldownAtaqueMelee)
            {
                AtacarMelee();
            }
        }
        else
        {
            // Persegue o jogador
            agent.isStopped = false;
            agent.speed = velocidade;
            agent.SetDestination(player.position);
        }
    }

    private void ExecutarComportamentoFase2(float distancia)
    {
        if (timerEscudoKi >= dados.cooldownEscudoKi && !escudoAtivo)
        {
            StartCoroutine(RotinaEscudoKi());
        }

        ExecutarComportamentoFase1(distancia, dados.velocidadeAproximacao);
    }

    #region Habilidades

    private void AtacarMelee()
    {
        timerAtaqueMelee = 0f;
        Debug.Log("<color=cyan>[MONGE] Executou Ataque Melee!</color>");

        if (Vector3.Distance(transform.position, player.position) <= dados.alcanceAtaqueMelee)
        {
            Health vidaPlayer = player.GetComponentInParent<Health>();
            if (vidaPlayer != null)
            {
                // Ian: com a origem o sangue sai pro lado certo e o
                // CreatureMotion faz o bote.
                vidaPlayer.TakeDamage(dados.danoMelee, gameObject);
            }
        }
    }

    private IEnumerator RotinaTerremoto()
    {
        estaExecutandoAcao = true;
        timerTerremoto = 0f;
        agent.isStopped = true;

        Debug.Log("<color=orange>[MONGE] Canalizando TERREMOTO!</color>");

        Vector3 posicaoImpacto = pontoImpactoTerremoto != null ? pontoImpactoTerremoto.position : transform.position;
        // Ian: era y = 0,05 fixo, mas o chao das dungeons fica em ~0,13: o
        // circulo e o EfeitoTerremoto nasciam 0,08 m abaixo do chao. Agora
        // desco pro chao de verdade embaixo do ponto e somo os 0,05.
        posicaoImpacto = BossTools.GroundBelow(posicaoImpacto, 0f);
        posicaoImpacto.y += 0.05f; // Mantém rente ao chão

        // 1. Criar Indicador Visual Temporário de Canalização no chão
        indicadorChao = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(indicadorChao.GetComponent<Collider>()); // Sem colisão
        
        indicadorChao.transform.position = posicaoImpacto;
        float diametroArea = dados.raioImpactoTerremoto * 2f;
        indicadorChao.transform.localScale = new Vector3(0.1f, 0.01f, 0.1f); // Começa pequeno

        // Mudar cor do indicador temporário
        // Ian: material compartilhado e transparente, sem clonar (BossTools.Paint).
        BossTools.Paint(indicadorChao.GetComponent<Renderer>(), new Color(1f, 0.3f, 0f, 0.5f)); // Laranja semi-transparente

        // Animação de crescimento durante a canalização (0.6s)
        float tempoCanalizacao = 0.6f;
        float tempoDecorrido = 0f;

        while (tempoDecorrido < tempoCanalizacao)
        {
            tempoDecorrido += Time.deltaTime;
            float progresso = tempoDecorrido / tempoCanalizacao;
            float escalaAtual = Mathf.Lerp(0.1f, diametroArea, progresso);
            indicadorChao.transform.localScale = new Vector3(escalaAtual, 0.01f, escalaAtual);
            yield return null;
        }

        // Remove o indicador de canalização antes do impacto
        Destroy(indicadorChao);

        // 2. IMPACTO DO TERREMOTO!
        Debug.Log("<color=red>[MONGE] IMPACTO DO TERREMOTO!</color>");

        if (dados.prefabEfeitoTerremoto != null)
        {
            Instantiate(dados.prefabEfeitoTerremoto, posicaoImpacto, Quaternion.identity);
        }

        // Verifica dano no chão
        Vector3 posicaoNoChao = player.position;
        posicaoNoChao.y = posicaoImpacto.y;
        if (Vector3.Distance(posicaoImpacto, posicaoNoChao) <= dados.raioImpactoTerremoto)
        {
            Health vidaPlayer = player.GetComponentInParent<Health>();
            if (vidaPlayer != null)
            {
                vidaPlayer.TakeDamage(dados.danoTerremoto, gameObject); // Ian: origem pro bote
                Debug.Log("<color=red>[MONGE] Player atingido pelo Terremoto!</color>");
            }
        }

        yield return new WaitForSeconds(0.4f);
        estaExecutandoAcao = false;
    }

    private IEnumerator RotinaEscudoKi()
    {
        escudoAtivo = true;
        timerEscudoKi = 0f;

        Debug.Log("<color=green>[MONGE] Ativou Escudo de Ki!</color>");

        // 1. Ativa invulnerabilidade no componente Health usando a própria API
        Health minhaVida = GetComponent<Health>();
        if (minhaVida != null)
        {
            minhaVida.AddInvulnerability(this);
        }

        Transform pontoPai = pontoEscudoKi != null ? pontoEscudoKi : transform;

        if (dados.prefabEscudoKi != null)
        {
            instanciaEscudo = Instantiate(dados.prefabEscudoKi, pontoPai.position, Quaternion.identity, pontoPai);
        }
        else
        {
            instanciaEscudo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(instanciaEscudo.GetComponent<Collider>());
            instanciaEscudo.transform.SetParent(pontoPai);
            instanciaEscudo.transform.localPosition = Vector3.zero;
            instanciaEscudo.transform.localScale = new Vector3(2.5f, 2.5f, 2.5f);

            BossTools.Paint(instanciaEscudo.GetComponent<Renderer>(), new Color(0f, 0.8f, 1f, 0.4f)); // Ian: sem clonar
        }

        // Pulso visual durante o tempo ativo
        float tempoAtivo = 0f;
        Vector3 escalaBase = instanciaEscudo.transform.localScale;

        while (tempoAtivo < dados.duracaoEscudoKi)
        {
            tempoAtivo += Time.deltaTime;
            if (instanciaEscudo != null)
            {
                float pulso = 1f + Mathf.Sin(Time.time * 8f) * 0.08f;
                instanciaEscudo.transform.localScale = escalaBase * pulso;
            }
            yield return null;
        }

        // 2. Remove o efeito e limpa a invulnerabilidade
        if (instanciaEscudo != null)
        {
            Destroy(instanciaEscudo);
        }

        if (minhaVida != null)
        {
            minhaVida.RemoveInvulnerability(this);
        }

        escudoAtivo = false;
        Debug.Log("<color=gray>[MONGE] Escudo de Ki expirou.</color>");
    }

    private void TratarMudancaFase(int novaFase)
    {
        if (novaFase == 2)
        {
            Debug.Log("<color=yellow>[MONGE] ENTROU NA FASE 2: FÚRIA DO KI!</color>");
            StartCoroutine(RotinaEscudoKi());
        }
    }

    private void LookAtPlayer()
    {
        Vector3 direction = (player.position - transform.position).normalized;
        direction.y = 0;
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private void OnDisable()
    {
        // Ian: desligar o componente nao para corrotina. Com o BossRoomLeash
        // desligando a IA (ou o boss morrendo) no meio do terremoto, o
        // circulo laranja ficava parado na sala e o escudo seguia ligado.
        StopAllCoroutines();

        if (indicadorChao != null) Destroy(indicadorChao);
        if (instanciaEscudo != null) Destroy(instanciaEscudo);

        escudoAtivo = false;
        estaExecutandoAcao = false;

        Health minhaVida = GetComponent<Health>();
        if (minhaVida != null)
        {
            minhaVida.RemoveInvulnerability(this);
        }
    }

    private void OnDestroy()
    {
        if (stats != null)
        {
            stats.OnMudancaFase -= TratarMudancaFase;
        }
    }

    #endregion
}