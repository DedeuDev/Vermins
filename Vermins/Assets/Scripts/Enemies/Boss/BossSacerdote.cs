using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class BossSacerdote : MonoBehaviour
{
    [SerializeField] private BossSacerdoteDataSO dados;
    
    private NavMeshAgent agent;
    private Transform player;
    
    private float timerArmadilha = 0f;
    private float timerZoltraak = 0f;
    private float timerMeteoro = 0f;
    private bool estaExecutandoAcao = false;

    // Ian: avisos e meteoro que estao na tela agora. Sem pai, eles ficavam
    // congelados na sala quando o boss morria ou o BossRoomLeash desligava
    // a IA no meio do ataque. O OnDisable apaga o que sobrar.
    private readonly List<GameObject> avisosAtivos = new List<GameObject>();

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        GameObject jogadorObj = GameObject.FindGameObjectWithTag("Player");
        if (jogadorObj != null)
        {
            player = jogadorObj.transform;
        }

        if (dados != null)
        {
            agent.speed = dados.velocidadeCaminhada;
        }
    }

    private void Update()
    {
        if (player == null || dados == null || estaExecutandoAcao)
            return;

        float distancia = Vector3.Distance(transform.position, player.position);

        // Atualiza os timers das habilidades
        timerArmadilha += Time.deltaTime;
        timerZoltraak += Time.deltaTime;
        timerMeteoro += Time.deltaTime;

        // Prioridade 1: Meteoro de Magia
        if (timerMeteoro >= dados.cooldownMeteoro)
        {
            StartCoroutine(RotinaMeteoroMagia());
            timerMeteoro = 0f;
            return;
        }

        // Prioridade 2: Zoltraak (Agora pode ser usado a qualquer distância quando o cooldown zerar)
        if (timerZoltraak >= dados.cooldownZoltraak)
        {
            StartCoroutine(RotinaZoltraak());
            timerZoltraak = 0f;
            return;
        }

        // Prioridade 3: Chuva de Fogo (Controle de área)
        if (timerArmadilha >= dados.cooldownArmadilha)
        {
            StartCoroutine(RotinaArmadilhaFogo());
            timerArmadilha = 0f;
            return;
        }

        // Movimentação tática: Mantém distância segura do player se ele chegar muito perto
        if (distancia < dados.distanciaSegura)
        {
            Vector3 direcaoFuga = (transform.position - player.position).normalized;
            Vector3 posicaoRecuo = transform.position + direcaoFuga * 4f;
            
            NavMeshHit hit;
            if (NavMesh.SamplePosition(posicaoRecuo, out hit, 4f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
        }
        else
        {
            agent.SetDestination(player.position);
        }
    }

    // --- CHUVA DE FOGO (Área) ---
    private IEnumerator RotinaArmadilhaFogo()
    {
        estaExecutandoAcao = true;
        agent.isStopped = true;

        int quantidadeArmadilhas = 10;
        float raioEspalhamento = 8f;

        // Ian: os circulos somavam 0,05 no y do Player, que fica no meio do
        // corpo, e boiavam a 1 m do chao. Agora cada um desce pro chao
        // embaixo dele; sem chao, fica na altura do chao do Player.
        Vector3 centroArena = BossTools.GroundBelow(player.position, player.position.y);
        List<Vector3> posicoesAlvo = new List<Vector3>();
        List<GameObject> circulosAviso = new List<GameObject>();
        float raioIndividual = dados.raioArmadilha * 0.6f;

        for (int i = 0; i < quantidadeArmadilhas; i++)
        {
            Vector2 offsetAleatorio = Random.insideUnitCircle * raioEspalhamento;
            Vector3 posicaoAlvo = centroArena + new Vector3(offsetAleatorio.x, 0f, offsetAleatorio.y);
            posicaoAlvo = BossTools.GroundBelow(posicaoAlvo, centroArena.y);
            posicaoAlvo.y += 0.05f;
            posicoesAlvo.Add(posicaoAlvo);

            GameObject circuloAviso = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(circuloAviso.GetComponent<Collider>());
            circuloAviso.transform.position = posicaoAlvo;
            
            float diametro = raioIndividual * 2f;
            circuloAviso.transform.localScale = new Vector3(diametro, 0.02f, diametro);

            Renderer renAviso = circuloAviso.GetComponent<Renderer>();
            if (renAviso != null) renAviso.material.color = new Color(1f, 0.1f, 0.5f, 0.6f);

            circulosAviso.Add(circuloAviso);
            avisosAtivos.Add(circuloAviso);
        }

        float tempoDecorrido = 0f;
        while (tempoDecorrido < dados.tempoAvisoArmadilha)
        {
            tempoDecorrido += Time.deltaTime;
            float pulso = 1f + Mathf.Sin(Time.time * 18f) * 0.1f;
            
            foreach (var circulo in circulosAviso)
            {
                if (circulo != null)
                {
                    float diametroOriginal = raioIndividual * 2f;
                    circulo.transform.localScale = new Vector3(diametroOriginal * pulso, 0.02f, diametroOriginal * pulso);
                }
            }
            yield return null;
        }

        foreach (var circulo in circulosAviso)
        {
            if (circulo != null) Destroy(circulo);
        }
        avisosAtivos.Clear();

        // Ian: cada circulo que pegava o Player dava 35. Com 10 circulos de
        // 1,5 m num raio de 8 m, eles se sobrepoem e o Player levava 70 ou
        // 105 de uma vez. Agora e um acerto so por magia.
        bool acertouPlayer = false;

        foreach (var posicaoAlvo in posicoesAlvo)
        {
            if (dados.prefabPilarFogo != null)
            {
                GameObject pilar = Instantiate(dados.prefabPilarFogo, posicaoAlvo, Quaternion.identity);
                pilar.transform.localScale = Vector3.one * 0.6f;
            }
            else
            {
                GameObject pilarFallback = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(pilarFallback.GetComponent<Collider>());
                pilarFallback.transform.position = posicaoAlvo + Vector3.up * 2f;
                pilarFallback.transform.localScale = new Vector3(raioIndividual * 1.5f, 4f, raioIndividual * 1.5f);
                
                Renderer renPilar = pilarFallback.GetComponent<Renderer>();
                if (renPilar != null) renPilar.material.color = Color.red;
                
                Destroy(pilarFallback, 0.6f);
            }

            Vector3 posicaoNoChaoPlayer = player.position;
            posicaoNoChaoPlayer.y = posicaoAlvo.y;
            
            if (!acertouPlayer && Vector3.Distance(posicaoAlvo, posicaoNoChaoPlayer) <= raioIndividual)
            {
                acertouPlayer = true;
                Health vidaPlayer = player.GetComponentInParent<Health>();
                if (vidaPlayer != null) vidaPlayer.TakeDamage(dados.danoArmadilha, gameObject); // Ian: origem pro bote
            }
        }

        yield return new WaitForSeconds(0.4f);
        agent.isStopped = false;
        estaExecutandoAcao = false;
    }

    // --- ZOLTRAAK (Raio Perfurante) ---
    private IEnumerator RotinaZoltraak()
    {
        estaExecutandoAcao = true;
        agent.isStopped = true;

        // Ian: normalizava antes de zerar o y, entao o raio saia mais curto
        // que 1 e, com o Player em cima do boss, virava vetor zero. Zero o
        // y primeiro e, sem direcao, atiro pra frente do boss.
        Vector3 direcaoTiro = player.position - transform.position;
        direcaoTiro.y = 0f;

        if (direcaoTiro.sqrMagnitude < 0.0001f)
        {
            direcaoTiro = transform.forward;
            direcaoTiro.y = 0f;
        }

        direcaoTiro.Normalize();
        transform.rotation = Quaternion.LookRotation(direcaoTiro);

        Debug.Log("<color=cyan>[SACERDOTE] Preparando ZOLTRAAK!</color>");

        GameObject linhaAviso = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(linhaAviso.GetComponent<Collider>());
        avisosAtivos.Add(linhaAviso);
        
        float comprimentoRaio = 15f;
        Vector3 chaoBoss = BossTools.GroundBelow(transform.position, transform.position.y); // Ian: linha no chao
        linhaAviso.transform.position = chaoBoss + direcaoTiro * (comprimentoRaio / 2f) + Vector3.up * 0.05f;
        linhaAviso.transform.rotation = Quaternion.LookRotation(direcaoTiro);
        linhaAviso.transform.localScale = new Vector3(0.4f, 0.02f, comprimentoRaio);

        Renderer renLinha = linhaAviso.GetComponent<Renderer>();
        if (renLinha != null) renLinha.material.color = new Color(0f, 0.8f, 1f, 0.7f);

        yield return new WaitForSeconds(dados.tempoAvisoZoltraak);

        if (linhaAviso != null) Destroy(linhaAviso);
        avisosAtivos.Clear();

        Debug.Log("<color=blue>[SACERDOTE] ZOLTRAAK DISPARADO!</color>");

        if (dados.prefabRaioZoltraak != null)
        {
            Instantiate(dados.prefabRaioZoltraak, transform.position + Vector3.up * 1f, Quaternion.LookRotation(direcaoTiro));
        }
        else
        {
            GameObject feixe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(feixe.GetComponent<Collider>());
            feixe.transform.position = transform.position + direcaoTiro * (comprimentoRaio / 2f) + Vector3.up * 1f;
            feixe.transform.rotation = Quaternion.LookRotation(direcaoTiro);
            feixe.transform.localScale = new Vector3(0.6f, 0.6f, comprimentoRaio);
            
            Renderer renFeixe = feixe.GetComponent<Renderer>();
            if (renFeixe != null) renFeixe.material.color = Color.cyan;
            
            Destroy(feixe, 0.2f);
        }

        Vector3 posicaoPlayerRelativa = player.position - transform.position;
        float distanciaProjecao = Vector3.Dot(posicaoPlayerRelativa, direcaoTiro);
        
        if (distanciaProjecao >= 0f && distanciaProjecao <= comprimentoRaio)
        {
            Vector3 pontoProjetado = transform.position + direcaoTiro * distanciaProjecao;
            float desvioLateral = Vector3.Distance(player.position, pontoProjetado);

            if (desvioLateral <= 1.0f)
            {
                Health vidaPlayer = player.GetComponentInParent<Health>();
                if (vidaPlayer != null)
                {
                    vidaPlayer.TakeDamage(dados.danoZoltraak, gameObject); // Ian: origem pro bote
                    Debug.Log("<color=red>[SACERDOTE] Player atingido em cheio pelo Zoltraak!</color>");
                }
            }
        }

        yield return new WaitForSeconds(0.5f);
        agent.isStopped = false;
        estaExecutandoAcao = false;
    }

    // --- METEORO DE MAGIA (Nasce acima do Boss e cai em diagonal até o alvo) ---
    private IEnumerator RotinaMeteoroMagia()
    {
        estaExecutandoAcao = true;
        agent.isStopped = true;

        // Olha na direção do alvo antes de conjurar
        Vector3 direcaoOlhar = player.position - transform.position;
        direcaoOlhar.y = 0f;
        if (direcaoOlhar.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direcaoOlhar);
        }

        // Define o ponto de impacto no chão (com leve ajuste de altura para não clipar)
        // Ian: era o y do Player + 0,05, a 1 m do chao. Agora e o chao embaixo dele.
        Vector3 pontoImpacto = BossTools.GroundBelow(player.position, player.position.y);
        pontoImpacto.y += 0.05f;

        // Ponto inicial logo acima da cabeça do Sacerdote
        float alturaAcimaBoss = 3.5f;
        Vector3 posicaoInicialMeteoro = transform.position + Vector3.up * alturaAcimaBoss;
        Vector3 posicaoFinalMeteoro = pontoImpacto + Vector3.up * 0.6f;

        Debug.Log("<color=purple>[SACERDOTE] Conjurando METEORO DE MAGIA em diagonal!</color>");

        // 1. Círculo de aviso no chão
        GameObject circuloAviso = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(circuloAviso.GetComponent<Collider>());
        circuloAviso.transform.position = pontoImpacto;
        avisosAtivos.Add(circuloAviso);

        float diametro = dados.raioMeteoro * 2f;
        circuloAviso.transform.localScale = new Vector3(diametro, 0.02f, diametro);

        Renderer renAviso = circuloAviso.GetComponent<Renderer>();
        if (renAviso != null)
        {
            renAviso.material.color = new Color(0.65f, 0.15f, 1f, 0.55f);
        }

        // 2. Cria o meteoro acima da cabeça do boss
        GameObject meteoroObj;
        if (dados.prefabMeteoro != null)
        {
            meteoroObj = Instantiate(dados.prefabMeteoro, posicaoInicialMeteoro, Quaternion.identity);
        }
        else
        {
            meteoroObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(meteoroObj.GetComponent<Collider>());
            meteoroObj.transform.position = posicaoInicialMeteoro;
            meteoroObj.transform.localScale = Vector3.one * 1.4f;

            Renderer renMeteoro = meteoroObj.GetComponent<Renderer>();
            if (renMeteoro != null)
            {
                renMeteoro.material.color = new Color(0.5f, 0.1f, 1f, 1f);
            }
        }

        avisosAtivos.Add(meteoroObj);

        // Orienta o meteoro na direção da trajetória diagonal (útil se você usar um prefab com frente/cauda)
        Vector3 trajetorias = posicaoFinalMeteoro - posicaoInicialMeteoro;
        if (trajetorias.sqrMagnitude > 0.001f && meteoroObj != null)
        {
            meteoroObj.transform.rotation = Quaternion.LookRotation(trajetorias);
        }

        float tempoDecorrido = 0f;
        float duracaoQueda = Mathf.Max(0.1f, dados.tempoAvisoMeteoro);

        while (tempoDecorrido < duracaoQueda)
        {
            tempoDecorrido += Time.deltaTime;
            float progresso = Mathf.Clamp01(tempoDecorrido / duracaoQueda);

            // Aceleração progressiva na trajetória diagonal
            float curvaQueda = progresso * progresso;
            if (meteoroObj != null)
            {
                meteoroObj.transform.position = Vector3.Lerp(posicaoInicialMeteoro, posicaoFinalMeteoro, curvaQueda);
            }

            // Pulso no círculo de aviso no chão
            if (circuloAviso != null)
            {
                float pulso = 1f + Mathf.Sin(Time.time * 16f) * 0.06f;
                circuloAviso.transform.localScale = new Vector3(diametro * pulso, 0.02f, diametro * pulso);
            }

            yield return null;
        }

        // Remove o aviso e o projétil em queda
        if (circuloAviso != null) Destroy(circuloAviso);
        if (meteoroObj != null) Destroy(meteoroObj);
        avisosAtivos.Clear();

        // 3. Explosão / Impacto final
        Debug.Log("<color=magenta>[SACERDOTE] IMPACTO DO METEORO DE MAGIA!</color>");

        GameObject explosaoFallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(explosaoFallback.GetComponent<Collider>());
        explosaoFallback.transform.position = pontoImpacto;
        explosaoFallback.transform.localScale = Vector3.one * (dados.raioMeteoro * 1.2f);

        Renderer renExplosao = explosaoFallback.GetComponent<Renderer>();
        if (renExplosao != null)
        {
            renExplosao.material.color = new Color(0.8f, 0.3f, 1f, 0.8f);
        }

        Destroy(explosaoFallback, 0.35f);

        // Checa se o player ainda está dentro do raio do meteoro
        Vector3 playerNoPlano = player.position;
        playerNoPlano.y = pontoImpacto.y;

        if (Vector3.Distance(pontoImpacto, playerNoPlano) <= dados.raioMeteoro)
        {
            Health vidaPlayer = player.GetComponentInParent<Health>();
            if (vidaPlayer != null)
            {
                vidaPlayer.TakeDamage(dados.danoMeteoro, gameObject); // Ian: origem pro bote
                Debug.Log("<color=red>[SACERDOTE] Player atingido pelo Meteoro de Magia!</color>");
            }
        }

        yield return new WaitForSeconds(0.5f);
        agent.isStopped = false;
        estaExecutandoAcao = false;
    }

    // Ian: desligar o componente nao para corrotina. O BossRoomLeash so faz
    // enabled = false, entao o ataque seguia rodando com a IA desligada e
    // o boss morto deixava o aviso parado na sala. Aqui paro tudo, apago o
    // que sobrou e libero o agente.
    private void OnDisable()
    {
        StopAllCoroutines();

        foreach (GameObject aviso in avisosAtivos)
        {
            if (aviso != null) Destroy(aviso);
        }
        avisosAtivos.Clear();

        estaExecutandoAcao = false;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = false;
    }
}
