using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra de vida do inimigo no topo da tela, como no Diablo 4 e no Path
/// of Exile 2: uma barra so, do inimigo que importa agora, em vez de uma
/// em cima de cada um. E a versao de verdade do EnemyHealthDebug, que
/// desenhava com OnGUI: a regra e a mesma, so que desenhada com Image no
/// Canvas da GameHUD.
///
/// Quem aparece, nesta ordem (copiei do debug):
/// 1. o inimigo sob o mouse (ContextualCursor.EnemyUnderMouse);
/// 2. o alvo travado do PlayerCombat;
/// 3. o ultimo que eu acertei, por alguns segundos (PlayerCombat.OnAttackHit,
///    que tambem pega o golpe em area e a onda de choque).
///
/// Atras da vermelha tem uma barra clara que desce devagar, mostrando
/// quanto o ultimo golpe tirou.
///
/// Diferente do debug, o F1 nao esconde esta barra: o F1 e do painel de
/// debug, e esta e a UI do jogo.
///
/// O boss tem a barra propria da arte (640 de largura, outra moldura): sao
/// duas copias das pecas no barRoot, e a troca acontece so na troca de
/// alvo.
/// </summary>
public class EnemyHealthBar : MonoBehaviour
{
    [Header("Pecas da barra")]
    [Tooltip("O objeto que liga e desliga a barra inteira. Tem que ser um " +
             "filho, nao este objeto: desligar o objeto do script para o " +
             "Update, e a barra nunca mais volta.")]
    [SerializeField] private GameObject barRoot;

    [Tooltip("Preenchimento vermelho. Image em Filled, Horizontal, origem " +
             "Left. O codigo so mexe no fillAmount.")]
    [SerializeField] private Image healthFill;

    [Tooltip("Rastro claro atras do vermelho. Mesmo jeito do preenchimento: " +
             "Filled, Horizontal, origem Left.")]
    [SerializeField] private Image trailFill;

    [SerializeField] private TMP_Text nameLabel;

    [Tooltip("Texto \"atual / maxima\" em cima da barra.")]
    [SerializeField] private TMP_Text numbersLabel;

    [Header("Boss")]
    [Tooltip("Opcional. As pecas da barra comum (fundo, rastro, vida e " +
             "moldura), que desligam quando o alvo e um boss.")]
    [SerializeField] private GameObject normalLook;

    [Tooltip("Opcional. As pecas da barra de boss, que ligam no lugar das " +
             "comuns. Deixe as duas como filhas do barRoot.")]
    [SerializeField] private GameObject bossLook;

    [Tooltip("Vida e rastro da barra de boss. Vazias, o boss usa as comuns.")]
    [SerializeField] private Image bossHealthFill;

    [SerializeField] private Image bossTrailFill;

    [Header("Player")]
    [Tooltip("Se ficar vazio, procuro no pai: o Canvas fica dentro do Player.")]
    [SerializeField] private PlayerCombat combat;

    [Tooltip("Se ficar vazio, procuro no pai: o Canvas fica dentro do Player.")]
    [SerializeField] private ContextualCursor cursor;

    [Header("Tempo")]
    [Tooltip("Segundos que o ultimo inimigo acertado continua na barra " +
             "depois que o mouse sai dele.")]
    [SerializeField] private float lastHitDuration = 3f;

    [Tooltip("Segundos que a barra clara espera antes de comecar a descer.")]
    [SerializeField] private float trailDelay = 0.4f;

    [Tooltip("Quanto da barra a parte clara desce por segundo (1 = a barra toda).")]
    [SerializeField] private float trailSpeed = 0.8f;

    private Health lastHit;
    private float lastHitTime = float.NegativeInfinity;

    private Health shown;
    private float trailAmount;

    // As duas Images em uso: as comuns ou as do boss.
    private Image health;
    private Image trail;
    private float trailWaitUntil;

    // Mesma ideia do CachedText do HUD: o texto dos numeros so e
    // remontado quando a vida inteira ou o maximo mudam, nunca por frame.
    private int shownCurrent = -1;
    private int shownMax = -1;

    private void Awake()
    {
        if (combat == null)
            combat = GetComponentInParent<PlayerCombat>();

        if (cursor == null)
            cursor = GetComponentInParent<ContextualCursor>();

        health = healthFill;
        trail = trailFill;

        // Desligar o proprio objeto pararia o Update, e a barra ficaria
        // escondida pra sempre na primeira vez que sumisse.
        if (barRoot == gameObject)
        {
            Debug.LogError("EnemyHealthBar: o barRoot tem que ser um filho, " +
                           "nao o objeto do script.", this);
            barRoot = null;
        }

        if (barRoot == null || healthFill == null || trailFill == null ||
            nameLabel == null || numbersLabel == null ||
            combat == null || cursor == null)
        {
            Debug.LogError("EnemyHealthBar: falta ligar alguma peca no prefab " +
                           "ou o Player nao esta no pai.", this);
            enabled = false;
        }

        // Nao escondo a barra aqui: o primeiro LateUpdate, sem alvo, ja
        // esconde antes do frame ser desenhado.
    }

    private void OnEnable()
    {
        if (combat != null)
            combat.OnAttackHit += HandleAttackHit;
    }

    private void OnDisable()
    {
        if (combat != null)
            combat.OnAttackHit -= HandleAttackHit;

        shown = null;
        lastHit = null;

        // O debug parava de desenhar sozinho; aqui a barra e um objeto, e
        // ficaria congelada na tela se so este script fosse desligado.
        // Quando e o objeto inteiro que esta desligando, o filho apaga
        // junto, e mexer nele no meio disso da o erro "already being
        // activated or deactivated" da Unity.
        if (gameObject.activeInHierarchy)
            SetVisible(false);
    }

    private void HandleAttackHit(Health alvo, float dano)
    {
        lastHit = alvo;
        lastHitTime = Time.time;

        // A barra clara so espera se o golpe foi no inimigo que ja esta
        // na tela; num inimigo novo o LateUpdate zera ela de qualquer jeito.
        if (alvo == shown)
            trailWaitUntil = Time.time + trailDelay;
    }

    // LateUpdate e nao Update: o ContextualCursor acha o inimigo sob o
    // mouse no Update dele, e assim leio o deste frame, nao o do anterior.
    private void LateUpdate()
    {
        Health alvo = PickTarget();

        if (alvo != shown)
            Show(alvo);

        // Pega tambem o inimigo destruido sem morrer (troca de cena,
        // despawn): o "!= shown" acima nao ve diferenca entre null e
        // destruido, entao sem isto a barra ficava parada na tela.
        if (shown == null)
        {
            SetVisible(false);
            return;
        }

        // A clara nunca fica abaixo da vermelha: se o inimigo curar (o
        // boneco da Sandbox enche em 3 s), ela sobe junto na hora.
        float cheio = shown.Normalized;

        if (trailAmount < cheio)
            trailAmount = cheio;
        else if (Time.time >= trailWaitUntil)
            trailAmount = Mathf.MoveTowards(trailAmount, cheio, trailSpeed * Time.deltaTime);

        // O fillAmount so marca a Image pra redesenhar quando o valor muda,
        // entao com a vida parada o Canvas nao refaz nada.
        health.fillAmount = cheio;
        trail.fillAmount = trailAmount;

        int atual = Mathf.CeilToInt(shown.Current);
        int maximo = Mathf.CeilToInt(shown.Max);

        if (atual != shownCurrent || maximo != shownMax)
        {
            shownCurrent = atual;
            shownMax = maximo;

            // SetText com argumento nao monta string nova na build. No
            // editor o TMP monta uma pro Inspector: medi 106 bytes por
            // troca de numero, e 0 com a vida parada.
            numbersLabel.SetText("{0} / {1}", atual, maximo);
        }
    }

    private void Show(Health alvo)
    {
        shown = alvo;

        if (alvo == null)
            return;

        trailAmount = alvo.Normalized;
        shownCurrent = -1;

        // So monta o nome quando o alvo troca, nunca por frame.
        nameLabel.text = CleanName(alvo.gameObject.name);

        // Boss e quem tem BossHealth, e nao quem tem muita vida: pelo
        // limite de 500 os bonecos da Sandbox (10.000) ganhavam a moldura.
        // O BossHealth exige um Health, entao fica no mesmo objeto. O
        // TryGetComponent nao aloca e so roda na troca de alvo.
        UseLook(alvo.TryGetComponent<BossHealth>(out _));

        SetVisible(true);
    }

    // SetActive e trocar a referencia nao alocam. As Images que acabaram
    // de ligar ficam com o fillAmount velho so ate o LateUpdate deste
    // mesmo frame, antes do desenho.
    private void UseLook(bool boss)
    {
        bool usaBoss = boss && bossLook != null && bossHealthFill != null && bossTrailFill != null;

        if (bossLook != null && bossLook.activeSelf != usaBoss)
            bossLook.SetActive(usaBoss);

        if (normalLook != null && normalLook.activeSelf == usaBoss)
            normalLook.SetActive(!usaBoss);

        health = usaBoss ? bossHealthFill : healthFill;
        trail = usaBoss ? bossTrailFill : trailFill;
    }

    private void SetVisible(bool visivel)
    {
        // O "!= null" pega o barRoot que falhou no Awake ou ja foi
        // destruido na troca de cena.
        if (barRoot != null && barRoot.activeSelf != visivel)
            barRoot.SetActive(visivel);
    }

    private Health PickTarget()
    {
        Health sobMouse = cursor.EnemyUnderMouse;

        if (IsAlive(sobMouse))
            return sobMouse;

        if (combat.HasTarget)
            return combat.Target;

        if (IsAlive(lastHit) && Time.time - lastHitTime <= lastHitDuration)
            return lastHit;

        return null;
    }

    // O "!= null" do Unity tambem pega o inimigo destruido.
    private static bool IsAlive(Health h) => h != null && !h.IsDead;

    private static string CleanName(string nome)
    {
        int clone = nome.IndexOf("(Clone)", System.StringComparison.Ordinal);
        return clone >= 0 ? nome.Substring(0, clone).TrimEnd() : nome;
    }
}
