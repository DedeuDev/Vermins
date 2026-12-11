using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class InimigoSeguir : MonoBehaviour
{
    public enum EstadoInimigo { Patrulhando, Perseguindo, Investigando, Atacando }
    
    [Header("Configuração de Tipo (ScriptableObject)")]
    public DadosInimigoSO dados;

    [Header("Estado Atual")]
    public EstadoInimigo estadoAtual = EstadoInimigo.Patrulhando;

    [Header("Referências da Cena")]
    public Transform player;
    public LayerMask camadaObstaculos;
    public Transform[] pontosPatrulha; 
    
    private Vector3 ultimaPosicaoVistaPlayer;
    private bool estaInvestigando = false;
    private int indicePontoAtual = 0;
    private bool estaEsperando = false;

    private NavMeshAgent agent;
    private float tempoUltimoAtaque;

    // Ian: opcional. Se o inimigo nao tiver um MeleeAttack, tudo
    // aqui funciona exatamente como antes.
    private MeleeAttack ataque;

    // Ian: opcional tambem. Sem Health o inimigo nao morre, e o Update
    // segue igual.
    private Health vida;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        ataque = GetComponent<MeleeAttack>();
        vida = GetComponent<Health>();

        // Ian: o inimigo que a dungeon spawna vem de prefab, e prefab nao guarda
        // referencia pra objeto da cena. Entao o player chega vazio e o Update
        // estoura logo na primeira linha. Se ninguem arrastou o player, eu procuro
        // pela tag, do mesmo jeito que o BossRogue ja faz.
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (dados != null)
        {
            agent.speed = dados.velocidade;
        }
        else
        {
            Debug.LogWarning($"Dados de Inimigo não atribuídos em {gameObject.name}!");
        }
    }

    void Update()
    {
        // Ian: morto nao persegue nem bate. O Health so destroi o inimigo
        // 2 s depois de morrer (o destroyDelay, que fica pra animacao de
        // morte), e nesse meio tempo este Update continuava rodando: medi
        // um golpe de 12 saindo 1,4 s depois da morte. Paro o agent junto,
        // senao o corpo segue andando ate o ultimo destino que recebeu.
        if (vida != null && vida.IsDead)
        {
            agent.isStopped = true;
            // Ian: o isStopped freia aos poucos e o corpo deslizava depois de
            // morto. Zero a velocidade, como no Atacando.
            if (agent.isOnNavMesh)
                agent.velocity = Vector3.zero;
            return;
        }

        if (player == null || dados == null) return;

        float distanciaPlayer = Vector3.Distance(transform.position, player.position);
        bool temVisaoDireta = ChecarLinhaDeVisao(distanciaPlayer);

        // Transição de Estados
        if (distanciaPlayer <= dados.raioAtaque && temVisaoDireta)
        {
            CancelarEspera();
            CancelarInvestigacao();
            // Ian: guardo onde viu o Player tambem no ataque, pra investigar
            // o lugar certo se ele rolar pra longe.
            ultimaPosicaoVistaPlayer = player.position;
            estadoAtual = EstadoInimigo.Atacando;
        }
        else if (distanciaPlayer <= dados.raioDetecao && temVisaoDireta)
        {
            CancelarEspera();
            CancelarInvestigacao();
            ultimaPosicaoVistaPlayer = player.position; 
            estadoAtual = EstadoInimigo.Perseguindo;
        }
        else
        {
            // Ian: o Atacando tambem vai investigar. Antes, rolar pra tras do
            // inimigo no meio do ataque jogava ele no Patrulhando ainda com o
            // isStopped do ataque, e sem ponto de patrulha ele ficava travado.
            if (estadoAtual == EstadoInimigo.Perseguindo || estadoAtual == EstadoInimigo.Atacando)
            {
                estadoAtual = EstadoInimigo.Investigando;
            }
            else if (estadoAtual != EstadoInimigo.Investigando)
            {
                estadoAtual = EstadoInimigo.Patrulhando;
            }
        }

        ExecutingState();
    }

    /// <summary>
    /// Checa se o jogador está dentro do raio, do cone de visão de ângulo (FOV) e sem obstáculos cortando a linha de visão.
    /// </summary>
    bool ChecarLinhaDeVisao(float distanciaPlayer)
    {
        // 1. Checagem de Raio Básico
        if (distanciaPlayer > dados.raioDetecao) return false;

        // 2. Checagem do Ângulo do Cone de Visão (FOV)
        Vector3 direcaoParaPlayer = (player.position - transform.position).normalized;
        float angulo = Vector3.Angle(transform.forward, direcaoParaPlayer);

        // Se o jogador estiver fora da metade do ângulo limite (ex: fora de 45° para cada lado), ignora
        if (angulo > dados.anguloVisao / 2f)
        {
            return false;
        }

        // 3. Checagem de Obstáculos (Physics.Linecast)
        Vector3 olhosInimigo = transform.position + Vector3.up * 0.5f;
        Vector3 centroPlayer = player.position + Vector3.up * 0.5f;

        if (Physics.Linecast(olhosInimigo, centroPlayer, camadaObstaculos))
            return false;

        // Ian: as paredes das salas da dungeon nao tem collider; a parede e
        // a borda do NavMesh. Entao confiro a linha tambem pelo NavMesh, como
        // no BossRogue. Medi nos Esgotos 1: com o Player a 2,8-4,8 m do outro
        // lado da parede, 4 de 4 inimigos viam e davam a volta (5,9 m em
        // 1,5 s); agora nenhum ve, e na mesma sala continuam vendo.
        if (agent.isOnNavMesh && agent.Raycast(player.position, out _))
            return false;

        return true;
    }

    void ExecutingState()
    {
        switch (estadoAtual)
        {
            case EstadoInimigo.Patrulhando:
                agent.speed = dados.velocidade;
                ExecutarPatrulha();
                break;

            case EstadoInimigo.Perseguindo:
                agent.isStopped = false;
                agent.speed = dados.velocidadePerseguicao;
                agent.SetDestination(player.position);
                break;

            case EstadoInimigo.Investigando:
                agent.speed = dados.velocidadePerseguicao;
                ExecutarInvestigacao();
                break;

            case EstadoInimigo.Atacando:
                agent.isStopped = true;
                // Ian: o isStopped freia aos poucos. O inimigo chegava a 5 m/s
                // e deslizava de 1,5 m ate 0,9 m do Player, onde o agent dele
                // bate no do Player; com o bote, o focinho entrava 0,5 m no
                // lobo. Zerando a velocidade ele fica nos 1,5 m.
                agent.velocity = Vector3.zero;
                transform.LookAt(new Vector3(player.position.x, transform.position.y, player.position.z));
                
                if (Time.time >= tempoUltimoAtaque + dados.tempoEntreAtaques)
                {
                    Debug.Log($"{dados.nomeTipo} Atacou!");

                    // Ian: aqui o ataque sai do console e vira dano
                    // de verdade. O quanto tira fica no componente
                    // MeleeAttack do proprio inimigo.
                    if (ataque != null)
                        ataque.TryHit(player);
                    tempoUltimoAtaque = Time.time;
                }
                break;
        }
    }

    void ExecutarPatrulha()
    {
        if (pontosPatrulha.Length == 0 || estaEsperando) return;

        agent.isStopped = false;
        agent.SetDestination(pontosPatrulha[indicePontoAtual].position);

        if (!agent.pathPending && agent.remainingDistance <= 0.5f)
        {
            StartCoroutine(AguardarNoPonto());
        }
    }

    void ExecutarInvestigacao()
    {
        if (estaInvestigando) return;

        agent.isStopped = false;
        agent.SetDestination(ultimaPosicaoVistaPlayer);

        if (!agent.pathPending && agent.remainingDistance <= 0.5f)
        {
            StartCoroutine(AguardarInvestigacao());
        }
    }

    IEnumerator AguardarNoPonto()
    {
        estaEsperando = true;
        agent.isStopped = true;

        yield return new WaitForSeconds(dados.tempoEsperaPonto);

        indicePontoAtual = (indicePontoAtual + 1) % pontosPatrulha.Length;
        estaEsperando = false;
    }

    IEnumerator AguardarInvestigacao()
    {
        estaInvestigando = true;
        agent.isStopped = true;

        yield return new WaitForSeconds(dados.tempoInvestigacao);

        estaInvestigando = false;
        estadoAtual = EstadoInimigo.Patrulhando;
    }

    void CancelarEspera()
    {
        if (estaEsperando)
        {
            StopAllCoroutines();
            estaEsperando = false;
        }
    }

    void CancelarInvestigacao()
    {
        if (estaInvestigando)
        {
            StopAllCoroutines();
            estaInvestigando = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (dados == null) return;

        // Desenha a esfera do Raio de Detecção
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, dados.raioDetecao);

        // Desenha a esfera de Ataque
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dados.raioAtaque);

        // Desenha as bordas do Cone de Visão (FOV)
        Vector3 visaoEsquerda = Quaternion.Euler(0, -dados.anguloVisao / 2f, 0) * transform.forward;
        Vector3 visaoDireita = Quaternion.Euler(0, dados.anguloVisao / 2f, 0) * transform.forward;

        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, visaoEsquerda * dados.raioDetecao);
        Gizmos.DrawRay(transform.position, visaoDireita * dados.raioDetecao);

        if (player != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, player.position + Vector3.up * 0.5f);
        }

        if (estadoAtual == EstadoInimigo.Investigando)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawSphere(ultimaPosicaoVistaPlayer, 0.4f);
        }
    }
}