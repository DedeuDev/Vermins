using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Le o input e traduz em ordens pro PlayerMotor.
///
/// Tudo passa pelo asset InputSystem_Actions em vez de ler
/// Mouse.current direto. Da mais trabalho agora, mas quando a gente
/// precisar remapear tecla, ou ligar a tela de opcoes, ou travar o
/// input durante um dialogo, ja vai estar no lugar certo.
///
/// Os controles seguem o Diablo 4 e o Path of Exile 2: o botao
/// esquerdo faz tudo, e o que ele faz depende do que esta embaixo do
/// cursor quando desce - NPC interage, inimigo ataca, chao anda. Antes
/// era o direito que andava, herdado do Movement.cs antigo, e o
/// esquerdo so atacava. O direito agora solta a habilidade (Ability), fora
/// da fila do esquerdo: ele nao olha o que esta embaixo do cursor, so
/// manda a habilidade pro ponto do chao.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class PlayerController : MonoBehaviour
{
    [Header("Clique pra mover")]
    [Tooltip("So o chao conta como destino. Sem isso, clicar numa " +
             "parede ou num inimigo faz o jogador tentar andar pra " +
             "dentro dele.")]
    [SerializeField] private LayerMask groundMask;

    [SerializeField] private float maxRayDistance = 200f;

    [Header("Clique pra atacar")]
    [Tooltip("Tudo menos a Ignore Raycast. Nao existe layer de inimigo " +
             "ainda, entao em vez de filtrar por layer eu exijo um " +
             "Health no que foi clicado - o que nao tem vida nao vira " +
             "alvo. Quando a gente criar a layer, e so apertar aqui.")]
    [SerializeField] private LayerMask attackMask = ~(1 << 2);

    [Header("Camera")]
    [Tooltip("Deixe vazio pra usar a Camera.main.")]
    [SerializeField] private Camera viewCamera;

    [Header("Comando guardado")]
    [Tooltip("Por quanto tempo a esquiva apertada antes da hora fica " +
             "guardada. Apertando ate isso antes da recarga acabar, ela " +
             "sai sozinha assim que puder, em vez de se perder.")]
    [SerializeField] private float dodgeBufferWindow = 0.2f;

    [Tooltip("O mesmo da esquiva, pra habilidade apertada na recarga. " +
             "Apertada no meio do rolamento, ela espera o fim dele.")]
    [SerializeField] private float abilityBufferWindow = 0.2f;

    [Header("Habilidade")]
    [Tooltip("O que o botao direito solta. Vazio pega a primeira Ability " +
             "do Player.")]
    [SerializeField] private Ability rightClickAbility;

    [Tooltip("O que a tecla 1 solta. Vazio deixa a tecla sem nada: com " +
             "duas habilidades no Player, pegar a primeira poria a mesma " +
             "nos dois botoes.")]
    [SerializeField] private Ability key1Ability;

    // O HUD le pra mostrar a recarga com a tecla certa. O direito vazio
    // so e preenchido no Awake, entao quem le espera o Start.
    public Ability RightClickAbility => rightClickAbility;
    public Ability Key1Ability => key1Ability;

    private InputSystem_Actions input;
    private PlayerMotor motor;
    private Health health;
    private PlayerCombat combat;
    private PotionBelt belt;
    private PlayerInteractor interactor;
    private Dodge dodge;
    private Ability[] abilities;
    private readonly RaycastHit[] castHits = new RaycastHit[16];

    /// <summary>
    /// O que o clique decidiu quando o botao desceu. Segurar o botao
    /// repete essa ordem em vez de olhar de novo o que esta embaixo do
    /// cursor - se olhasse, andar segurando o botao por cima de um
    /// inimigo virava ataque sem querer, e quem queria fugir parava pra
    /// brigar.
    /// </summary>
    private enum Order { None, Move, Attack, StandingAttack }

    /// <summary>O que esta embaixo do mouse, pro cursor contextual.</summary>
    public enum CursorTarget { Nothing, Ground, Enemy, Interactable }

    private Order order;

    // Comandos dados quando o personagem ainda nao podia obedecer. Os
    // dois jogos que a gente copia guardam o comando e executam assim que
    // da; aqui eles se perdiam. Medi com clique e tecla simulados: um
    // clique no chao 0,2 s depois do rolamento comecar nao fazia nada (o
    // Player terminou a 9,46 m do ponto, parado), e a esquiva apertada
    // 0,15 s antes da recarga acabar nao saia.
    private bool hasBufferedClick;
    private Ray bufferedClick;
    private bool bufferedStandingAttack;
    private float bufferedDodgeUntil = -1f;
    private Vector3 bufferedDodgePoint;
    private float bufferedAbilityUntil = -1f;
    private Vector3 bufferedAbilityPoint;
    private float bufferedKey1Until = -1f;
    private Vector3 bufferedKey1Point;

    /// <summary>
    /// Disparado toda vez que o jogador manda andar pra um ponto.
    /// Serve pra VFX de destino, som de passo, tutorial, o que for -
    /// sem ninguem precisar mexer aqui dentro.
    /// </summary>
    public static event System.Action<Vector3> OnMoveOrdered;

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        health = GetComponent<Health>();
        combat = GetComponent<PlayerCombat>();
        belt = GetComponent<PotionBelt>();
        interactor = GetComponent<PlayerInteractor>();
        dodge = GetComponent<Dodge>();
        abilities = GetComponents<Ability>();
        input = new InputSystem_Actions();

        if (rightClickAbility == null)
            rightClickAbility = GetComponent<Ability>();

        if (viewCamera == null)
            viewCamera = Camera.main;

        if (viewCamera == null)
        {
            Debug.LogError(
                $"{name}: nenhuma camera encontrada. Marque a camera " +
                $"da cena como MainCamera ou preencha o campo View Camera.",
                this
            );
        }
    }

    private void OnEnable()
    {
        input.Player.Enable();

        if (health != null)
            health.OnDied += HandleDied;
    }

    private void OnDisable()
    {
        input.Player.Disable();
        motor.SpeedScale = 1f;

        if (health != null)
            health.OnDied -= HandleDied;
    }

    private void OnDestroy()
    {
        input.Dispose();
    }

    private void Update()
    {
        UpdateCastSpeed();
        // Morto nao anda nem bate. Checo aqui em vez de desligar o
        // componente porque assim, quando o Revive existir, o controle
        // volta sozinho sem ninguem precisar religar nada.
        if (health != null && health.IsDead)
            return;

        // Pausado tambem nao. O menu de pausa so zera o timeScale, e o que
        // e instantaneo, como beber pocao, continuaria funcionando com o
        // jogo parado.
        if (Time.timeScale == 0f)
            return;

        // Zoom na roda. Com o mouse em cima da UI a roda e da UI (rolar a
        // mochila, a lista do Options), entao nao aproxima a camera.
        float scroll = input.Player.Zoom.ReadValue<float>();

        if (scroll != 0f && !IsPointerOverUI())
            IsometricCameraFollow.Zoom(scroll);

        // Pocao e toque unico: WasPressedThisFrame, e nao IsPressed como o
        // clique. Segurando o Q, o IsPressed beberia uma pocao por frame
        // ate a vida encher. Fica antes do filtro de clique porque e
        // tecla - da pra beber andando, brigando ou com o mouse na UI.
        // Quando nao bebe, a tela diz por que (antes o Q so nao fazia
        // nada). Morto, nao aviso: o Game Over ja esta na tela.
        if (belt != null && input.Player.DrinkPotion.WasPressedThisFrame() &&
            !belt.TryDrink() && health != null && !health.IsDead)
            HudWarnings.Show(belt.Count == 0 ? HudWarning.NoPotions : HudWarning.FullHealth);

        if (viewCamera == null)
            return;

        // Dodge vai pro lado do mouse, esteja ele no chao, num inimigo
        // ou em cima da UI - e tecla, nao clique.
        if (dodge != null)
            TryBufferedDodge();

        // Antes do return do rolamento: apertada rolando, a habilidade tem
        // que ficar guardada, igual ao clique.
        if (rightClickAbility != null)
        {
            TryBufferedAbility(input.Player.Ability1, rightClickAbility,
                ref bufferedAbilityUntil, ref bufferedAbilityPoint);
        }

        if (key1Ability != null)
        {
            TryBufferedAbility(input.Player.Ability2, key1Ability,
                ref bufferedKey1Until, ref bufferedKey1Point);
        }

        UpdateCastSpeed();

        // Rolando, o clique espera. Nao zero a ordem: se o botao continua
        // segurado, o jogador volta a andar ou a bater sozinho no fim do
        // rolamento, que e o que se espera de quem rolou no meio da briga.
        // Clique novo no meio do rolamento fica guardado e vale no fim.
        // No gesto parado, mantive a mesma espera.
        if (IsBusy())
        {
            if (input.Player.Click.WasPressedThisFrame() && !IsPointerOverUI())
            {
                // Guardo o raio e nao a posicao na tela: a camera anda
                // junto com o rolamento, e o mesmo pixel ja estaria
                // apontando pra outro lugar no fim.
                BufferClick(CursorRay());
            }

            return;
        }

        if (CastingAbility() != null)
        {
            HandleMovingCastClick();
            return;
        }

        if (hasBufferedClick)
        {
            hasBufferedClick = false;
            order = DecideOrder(bufferedClick, bufferedStandingAttack);
            return;
        }

        if (input.Player.Click.WasPressedThisFrame())
        {
            order = IsPointerOverUI() ? Order.None : DecideOrder(CursorRay());
            return;
        }

        // Segurar o botao continua valendo, igual ARPG. Nao e so no
        // clique.
        if (!input.Player.Click.IsPressed())
        {
            order = Order.None;
            return;
        }

        if (IsPointerOverUI())
            return;

        if (order == Order.Move)
        {
            TryMoveToPointer(CursorRay());
        }
        else if (order == Order.Attack)
        {
            Ray ray = CursorRay();

            // Morto o alvo e encerrado o golpe que matou, segurar o botao
            // passa a andar pro cursor, como no Diablo 4 e no PoE 2. Com
            // alvo vivo e o cursor no chao, nada muda.
            if (!TryAttackAtPointer(ray) && combat != null && !combat.HasTarget && !combat.IsSwinging)
            {
                order = Order.Move;
                TryMoveToPointer(ray);
            }
        }
        else if (order == Order.StandingAttack)
        {
            combat.StandingAttack(GroundPoint(CursorRay()));
        }
    }

    /// <summary>
    /// Olha o que esta embaixo do cursor e da a ordem certa. A
    /// prioridade e interagivel, depois inimigo, depois chao.
    /// </summary>
    private Order DecideOrder(Ray ray, bool standingAttack = false)
    {
        // Shift manda mais que tudo: e o "fica parado" do Diablo 4 e do
        // Path of Exile 2. O personagem golpeia pro lado do cursor sem
        // andar, tenha inimigo, NPC ou chao embaixo. Como o resto, vale o
        // que estava apertado no clique: soltar o Shift com o botao ainda
        // segurado nao faz ele sair andando.
        if (combat != null && (standingAttack || input.Player.AtacarParado.IsPressed()))
        {
            if (interactor != null)
                interactor.ClearTarget();

            combat.StandingAttack(GroundPoint(ray));
            return Order.StandingAttack;
        }

        // NPC primeiro. O collider do CaptainGuard e trigger, e os raios
        // do ataque e do chao ignoram trigger: se o interactor nao olhasse
        // antes, o clique no NPC atravessava ele e virava passo pro chao
        // de tras.
        if (interactor != null && interactor.TryInteract(ray))
        {
            if (combat != null)
            {
                combat.ClearTarget();
                combat.InterruptAttack();
            }

            return Order.None;
        }

        if (TryAttackAtPointer(ray))
            return Order.Attack;

        // Clique no vazio tambem vira Move: se a pessoa arrastar o
        // cursor pro chao segurando o botao, o jogador vai atras.
        TryMoveToPointer(ray);
        return Order.Move;
    }

    /// <summary>
    /// Dodge e tecla: vai pro lado do mouse, esteja ele no chao, num
    /// inimigo ou em cima da UI. Apertada na recarga, fica guardada pela
    /// dodgeBufferWindow e sai sozinha quando der, pro lado em que o mouse
    /// estava no aperto.
    /// </summary>
    private void TryBufferedDodge()
    {
        if (input.Player.Esquiva.WasPressedThisFrame())
        {
            bufferedDodgePoint = CursorGroundPoint();
            bufferedDodgeUntil = Time.time + dodgeBufferWindow;
        }

        if (Time.time > bufferedDodgeUntil || !dodge.TryDodge(bufferedDodgePoint))
            return;

        bufferedDodgeUntil = -1f;

        // A esquiva nova corta tudo, entao o clique guardado na anterior
        // tambem cai. Vale o comando mais novo.
        hasBufferedClick = false;

        // E as habilidades guardadas antes dela tambem.
        bufferedAbilityUntil = -1f;
        bufferedKey1Until = -1f;
    }

    /// <summary>
    /// Botao direito ou tecla 1: solta a habilidade no ponto do chao embaixo
    /// do mouse. Apertado na recarga, fica guardado pela abilityBufferWindow,
    /// como a esquiva. Apertado rolando, espera o rolamento acabar e sai no
    /// fim, pro ponto em que o mouse estava no aperto.
    ///
    /// O prazo e o ponto de cada botao vem por ref: e o mesmo codigo pros
    /// dois, cada um com o seu comando guardado.
    /// </summary>
    private void TryBufferedAbility(InputAction acao, Ability habilidade,
                                    ref float ate, ref Vector3 ponto)
    {
        // Clique na UI nao conta. Na tecla tambem nao: o mouse em cima de
        // um botao do HUD nao aponta pra lugar nenhum do chao.
        if (acao.WasPressedThisFrame() && !IsPointerOverUI())
        {
            ponto = CursorGroundPoint();
            ate = Time.time + abilityBufferWindow;
        }

        if (ate < 0f)
            return;

        // O rolamento dura 0,5 s, mais que a janela. Sem empurrar o prazo,
        // a habilidade apertada no comeco dele venceria antes do fim.
        if (dodge != null && dodge.IsDodging)
        {
            ate = Mathf.Max(ate, Time.time + abilityBufferWindow);
            return;
        }

        // Pus a mesma espera para qualquer gesto: outra habilidade nao o corta.
        if (CastingAbility() != null)
        {
            ate = Mathf.Max(ate, Time.time + abilityBufferWindow);
            return;
        }

        if (Time.time > ate)
        {
            ate = -1f;
            return;
        }

        if (habilidade.TryUse(ponto))
            ate = -1f;
    }

    /// <summary>
    /// Rolando ou no gesto parado: o corpo nao obedece clique agora.
    /// </summary>
    private bool IsBusy()
    {
        if (dodge != null && dodge.IsDodging)
            return true;

        for (int i = 0; i < abilities.Length; i++)
        {
            if (abilities[i].IsCasting && !abilities[i].MoveWhileCasting)
                return true;
        }

        return false;
    }

    private Ability CastingAbility()
    {
        for (int i = 0; i < abilities.Length; i++)
        {
            if (abilities[i].IsCasting)
                return abilities[i];
        }

        return null;
    }

    private void UpdateCastSpeed()
    {
        Ability ability = CastingAbility();
        motor.SpeedScale = ability != null && ability.MoveWhileCasting &&
                           (health == null || !health.IsDead) &&
                           (dodge == null || !dodge.IsDodging)
            ? ability.CastMoveSpeedScale : 1f;
    }

    private void BufferClick(Ray ray)
    {
        bufferedClick = ray;
        bufferedStandingAttack = input.Player.AtacarParado.IsPressed();
        hasBufferedClick = true;
    }

    private void HandleMovingCastClick()
    {
        if (IsPointerOverUI())
            return;

        bool pressed = input.Player.Click.WasPressedThisFrame();
        if (!pressed && !input.Player.Click.IsPressed())
        {
            order = Order.None;
            return;
        }

        Ray ray = CursorRay();
        bool groundOnly = !input.Player.AtacarParado.IsPressed() &&
                          (interactor == null || !interactor.TemInteragivel(ray)) &&
                          !FindEnemy(ray, out _) && !HasPickupAtPointer(ray);

        if (!groundOnly)
        {
            // Guardei o Shift junto do raio para soltar a tecla nao trocar a ordem.
            if (pressed)
                BufferClick(ray);
            return;
        }

        if (pressed)
            hasBufferedClick = false;

        order = Order.Move;
        TryMoveToPointer(ray);
    }

    private bool HasPickupAtPointer(Ray ray)
    {
        // Pus buffer fixo porque item e trigger; ignorei os triggers das salas
        // e limitei pela parede mais proxima para nao pegar item atras dela.
        int count = Physics.RaycastNonAlloc(ray, castHits, maxRayDistance,
            attackMask, QueryTriggerInteraction.Collide);
        float solidDistance = maxRayDistance;
        for (int i = 0; i < count; i++)
        {
            if (!castHits[i].collider.isTrigger)
                solidDistance = Mathf.Min(solidDistance, castHits[i].distance);
        }

        for (int i = 0; i < count; i++)
        {
            if (castHits[i].distance <= solidDistance &&
                castHits[i].collider.GetComponentInParent<Pickup>() != null)
                return true;
        }

        return false;
    }

    private Ray CursorRay()
    {
        Vector2 screenPosition = input.Player.Point.ReadValue<Vector2>();
        return viewCamera.ScreenPointToRay(screenPosition);
    }

    /// <summary>
    /// O que um clique faria agora, sem dar ordem nenhuma. O
    /// ContextualCursor usa isto pra trocar o cursor. Passa pelos mesmos
    /// testes do DecideOrder e na mesma ordem, entao o cursor nunca
    /// promete uma coisa e o clique faz outra.
    /// </summary>
    public CursorTarget GetCursorTarget(out Ray ray, out Health inimigo)
    {
        ray = default;
        inimigo = null;

        if (viewCamera == null || IsPointerOverUI())
            return CursorTarget.Nothing;

        ray = CursorRay();

        if (interactor != null && interactor.TemInteragivel(ray))
            return CursorTarget.Interactable;

        if (combat != null && FindEnemy(ray, out inimigo))
            return CursorTarget.Enemy;

        return CursorTarget.Ground;
    }

    /// <summary>
    /// Onde o mouse esta no chao. Sem chao embaixo (mouse no ceu, fora do
    /// mapa), um metro na frente do jogador.
    /// </summary>
    private Vector3 CursorGroundPoint()
    {
        return GroundPoint(CursorRay());
    }

    private Vector3 GroundPoint(Ray ray)
    {
        if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                maxRayDistance,
                groundMask,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return transform.position + transform.forward;
    }

    private void TryMoveToPointer(Ray ray)
    {
        // Trigger nunca e destino de clique. Hoje a groundMask sozinha
        // ja daria conta, porque ela so aceita a layer do chao - isso
        // aqui e pra quando alguem puser uma zona de agua ou de dano
        // nessa mesma layer e o clique parar de responder sem motivo
        // aparente.
        bool hitGround = Physics.Raycast(
            ray,
            out RaycastHit hit,
            maxRayDistance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        if (!hitGround)
            return;

        if (!motor.MoveTo(hit.point, out Vector3 markerPoint))
            return;

        // Mandar andar desiste do alvo. Sem isso o PlayerCombat
        // sobrescreveria o destino no frame seguinte e o jogador nao
        // conseguiria fugir de uma briga. E corta o golpe que estiver no
        // meio, senao as pernas terminam o gesto com o corpo deslizando.
        if (combat != null)
        {
            combat.ClearTarget();
            combat.InterruptAttack();
        }

        // Mesma coisa com a ida ate um NPC.
        if (interactor != null)
            interactor.ClearTarget();

        OnMoveOrdered?.Invoke(markerPoint);
    }

    /// <summary>
    /// Escolhe em quem bater. Quem persegue e da o golpe e o
    /// PlayerCombat - aqui so traduzo o clique num alvo. Devolve false
    /// quando nao tinha inimigo embaixo do cursor.
    /// </summary>
    private bool TryAttackAtPointer(Ray ray)
    {
        if (combat == null)
            return false;

        if (!FindEnemy(ray, out Health alvo))
            return false;

        combat.SetTarget(alvo);

        if (interactor != null)
            interactor.ClearTarget();

        return true;
    }

    /// <summary>
    /// Acha um inimigo vivo embaixo do raio. Separado do
    /// TryAttackAtPointer pra o cursor usar o mesmo teste do clique.
    /// </summary>
    private bool FindEnemy(Ray ray, out Health alvo)
    {
        alvo = null;

        // Sem isto o clique nao acha alvo nenhum dentro da dungeon. Os
        // modulos tem um BoxCollider "PlacementBounds" que e trigger,
        // esta na layer Default e cobre a sala ate 3 m de altura - e a
        // attackMask aceita Default. Testei com uma caixa igual: o raio
        // batia nela, que nao tem Health, e o ataque morria ali.
        bool acertouAlgo = Physics.Raycast(
            ray,
            out RaycastHit hit,
            maxRayDistance,
            attackMask,
            QueryTriggerInteraction.Ignore
        );

        if (!acertouAlgo)
            return false;

        // InParent porque o collider costuma estar num filho e a vida
        // no objeto raiz.
        Health achado = hit.collider.GetComponentInParent<Health>();

        if (achado == null || achado == health || achado.IsDead)
            return false;

        alvo = achado;
        return true;
    }

    /// <summary>
    /// O jogador para na hora que morre. Se ele estivesse no meio de
    /// um caminho, o NavMeshAgent continuaria andando com o corpo caido.
    /// </summary>
    private void HandleDied(Health _)
    {
        motor.Stop();

        if (interactor != null)
            interactor.ClearTarget();
    }

    /// <summary>
    /// Evita que um clique num botao da interface tambem mova o
    /// jogador. Ainda nao temos UI, mas quando tiver isso ja resolve.
    /// </summary>
    private static bool IsPointerOverUI()
    {
        // Os controles do HUD de debug sao OnGUI, e o EventSystem nao
        // enxerga OnGUI.
        if (PlayerDebugHUD.IsCursorOverControls)
            return true;

        return EventSystem.current != null &&
               EventSystem.current.IsPointerOverGameObject();
    }
}
