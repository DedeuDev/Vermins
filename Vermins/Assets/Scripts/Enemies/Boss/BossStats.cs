using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class BossStats : MonoBehaviour
{
    [Header("Dados")]
    public BossDataSO dadosBoss;

    [Header("Derrota")]
    [Tooltip(
        "Se ativado, o GameObject do boss será destruído " +
        "quando a vida chegar a zero."
    )]
    [SerializeField]
    private bool destruirAoSerDerrotado = true;

    [Tooltip(
        "Eventos disparados quando o boss é derrotado. " +
        "Pode ser usado para completar objetivos de quest."
    )]
    [SerializeField]
    private UnityEvent onBossDerrotado;

    private float vidaAtual;
    private Health vida;

    public event Action<int> OnMudancaFase;

    /*
     * Evento C# mantido porque outros componentes
     * podem querer reagir à derrota diretamente.
     *
     * O Boss 2, por exemplo, usa isso para parar
     * a IA e ficar disponível para interrogatório.
     */
    public event Action OnBossMorto;

    public int FaseAtual
    {
        get;
        private set;
    } = 1;

    public bool EstaDerrotado
    {
        get;
        private set;
    }

    // ==================================================
    // AWAKE
    // ==================================================

    private void Awake()
    {
        if (GetComponent<BossHealth>() == null)
        {
            gameObject.AddComponent<BossHealth>();
        }

        // Ian: o BossHealth exige um Health, entao aqui ele ja existe.
        vida = GetComponent<Health>();
    }

    // ==================================================
    // START
    // ==================================================

    private void Start()
    {
        if (dadosBoss != null)
        {
            vidaAtual =
                dadosBoss.vidaMaxima;
        }

        EstaDerrotado =
            false;
    }

    // ==================================================
    // UPDATE
    // ==================================================

    // Ian: Y e U sao atalhos de teste. Na build Release eles continuavam
    // ligados, ate com o jogo pausado: Y tira 45% e U 75%, entao Y+U
    // matava o boss sem golpe nenhum e sem passar pelo Health (sem som,
    // sem tombo). Agora so existem no editor e na Development, nao
    // funcionam pausados e o dano entra pelo Health, o mesmo caminho do
    // golpe do Player. O XP continua so no golpe do Player.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (EstaDerrotado)
            return;

        if (dadosBoss == null)
            return;

        if (Keyboard.current == null)
            return;

        if (Time.timeScale <= 0f)
            return;

        // ========================================
        // DEBUG - FASE 2
        // ========================================

        if (
            Keyboard.current.yKey.wasPressedThisFrame &&
            FaseAtual < 2
        )
        {
            Debug.Log(
                "<color=yellow>" +
                "[DEBUG] Pressionou Y: Ativando Fase 2!" +
                "</color>"
            );

            AplicarDanoDeDebug(
                dadosBoss.vidaMaxima * 0.45f
            );
        }

        // ========================================
        // DEBUG - FASE 3
        // ========================================

        if (
            Keyboard.current.uKey.wasPressedThisFrame &&
            FaseAtual < 3
        )
        {
            Debug.Log(
                "<color=red>" +
                "[DEBUG] Pressionou U: Ativando Fase 3!" +
                "</color>"
            );

            AplicarDanoDeDebug(
                dadosBoss.vidaMaxima * 0.75f
            );
        }
    }

    private void AplicarDanoDeDebug(
        float quantidade
    )
    {
        // O BossHealth repassa o dano do Health pro TomarDano.
        if (vida != null)
            vida.TakeDamage(quantidade);
        else
            TomarDano(quantidade);
    }
#endif

    // ==================================================
    // TOMAR DANO
    // ==================================================

    public void TomarDano(
        float quantidade
    )
    {
        if (EstaDerrotado)
            return;

        if (dadosBoss == null)
        {
            Debug.LogError(
                "BossStats: dadosBoss não foi definido.",
                this
            );

            return;
        }

        vidaAtual -=
            quantidade;

        vidaAtual =
            Mathf.Max(
                vidaAtual,
                0f
            );

        Debug.Log(
            $"[BossStats] Vida Atual: " +
            $"{vidaAtual}/{dadosBoss.vidaMaxima} " +
            $"({(vidaAtual / dadosBoss.vidaMaxima) * 100f}%)"
        );

        VerificarMudancaFase();

        if (vidaAtual <= 0f)
        {
            ProcessarDerrota();
        }
    }

    // ==================================================
    // DERROTA
    // ==================================================

    private void ProcessarDerrota()
    {
        if (EstaDerrotado)
            return;

        EstaDerrotado =
            true;

        Debug.Log(
            "<color=red>[BOSS] Boss derrotado!</color>",
            this
        );

        // ========================================
        // EVENTO C#
        // ========================================

        OnBossMorto?.Invoke();

        // ========================================
        // UNITY EVENT
        //
        // Aqui podemos chamar diretamente:
        //
        // QuestObjectiveTrigger.TriggerObjective()
        //
        // pelo Inspector.
        // ========================================

        onBossDerrotado?.Invoke();

        // ========================================
        // DESTRUIÇÃO
        // ========================================

        if (destruirAoSerDerrotado)
        {
            ShutDownBody();

            Destroy(
                gameObject,
                DefeatDestroyDelay
            );
        }
    }

    // Ian: o Destroy na hora cortava o tombo de 0,5 s do CreatureMotion
    // nos 3 bosses. Agora o corpo fica 2 s no chao sem IA, sem andar e sem
    // collider (o clique passa direto e ninguem mira nele). Quest, escada
    // e XP continuam no mesmo frame da morte. O BossQuestObjective chama
    // isto tambem, porque ele recebe a morte antes daqui.
    public const float DefeatDestroyDelay = 2f;

    public void ShutDownBody()
    {
        Behaviour[] ias =
        {
            GetComponent<BossMonge>(),
            GetComponent<BossRogue>(),
            GetComponent<BossSacerdote>(),
            GetComponent<BossRoomLeash>(),
        };

        foreach (Behaviour ia in ias)
        {
            if (ia != null)
                ia.enabled = false;
        }

        UnityEngine.AI.NavMeshAgent agente =
            GetComponent<UnityEngine.AI.NavMeshAgent>();

        if (agente != null && agente.enabled)
        {
            if (agente.isOnNavMesh)
            {
                agente.isStopped = true;
                agente.velocity = Vector3.zero;
            }

            agente.enabled = false;
        }

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;
    }

    // ==================================================
    // MUDANÇA DE FASE
    // ==================================================

    private void VerificarMudancaFase()
    {
        if (
            dadosBoss == null ||
            dadosBoss.vidaMaxima <= 0f
        )
        {
            return;
        }

        float porcentagemVida =
            (vidaAtual / dadosBoss.vidaMaxima) *
            100f;

        if (
            porcentagemVida <= 30f &&
            FaseAtual != 3
        )
        {
            FaseAtual =
                3;

            Debug.Log(
                "<color=orange>" +
                "[BOSS] MUDANÇA PARA A FASE 3!" +
                "</color>"
            );

            OnMudancaFase?.Invoke(
                3
            );
        }
        else if (
            porcentagemVida <= 60f &&
            FaseAtual < 2
        )
        {
            FaseAtual =
                2;

            Debug.Log(
                "<color=yellow>" +
                "[BOSS] MUDANÇA PARA A FASE 2!" +
                "</color>"
            );

            OnMudancaFase?.Invoke(
                2
            );
        }
    }

    // ==================================================
    // GET VIDA
    // ==================================================

    public float GetPorcentagemVida()
    {
        if (
            dadosBoss == null ||
            dadosBoss.vidaMaxima <= 0f
        )
        {
            return 0f;
        }

        return
            vidaAtual /
            dadosBoss.vidaMaxima;
    }
}