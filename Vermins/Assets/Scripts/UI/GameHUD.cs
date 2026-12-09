using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A HUD de verdade, que trocou o painel cinza do PlayerDebugHUD: vida,
/// nivel e XP, as 2 habilidades, pocao, ouro, joias, volta a HUB, os
/// avisos curtos e o ponto livre. Fica no GameHUD.prefab, aninhado no
/// Player.prefab, entao vai junto pra toda cena que tem o Player.
///
/// Montei em 09/12 com pecas provisorias e troquei pela arte do Eduardo
/// no mesmo dia (Assets/Art/UI). Com o bloco Hud ligado, o PlayerDebugHUD
/// pergunta IsHudBlockOn e para de desenhar as linhas que ele mostra.
///
/// Os avisos curtos ("Mochila cheia", "Vida cheia", "Jogo salvo", "Em
/// combate"...) chegam pelo HudWarnings.Raised e usam uma caixa so. O
/// fade e o tempo copiei do QuestToast (0,35 s e 2,5 s), em tempo sem
/// escala, porque o "Jogo salvo" aparece com o jogo pausado. Aviso
/// repetido so estica o tempo, sem piscar: a pocao no chao com o cinto
/// cheio avisa a cada frame de fisica enquanto o Player esta em cima.
///
/// O codigo so mexe no fillAmount e no texto. Se a vida vai ser orbe ou
/// barra ainda e duvida da arte, entao quem decide e o tipo de
/// preenchimento da Image no prefab, e nao este script.
///
/// Sem lixo por frame. Vida, nivel, pocao, ouro e joias mudam pelos
/// eventos dos componentes. O XP ganho sem subir de nivel nao dispara
/// evento nenhum, entao ele e lido no Update, junto com a recarga e a
/// volta a HUB, que mudam com o relogio. O texto so e remontado quando o
/// numero que aparece muda (CachedText), e o SetText do TextMeshPro com
/// numero escreve direto no buffer dele, sem criar string. Isso vale na
/// build: no editor o TMP monta uma string a cada SetText pra mostrar no
/// Inspector (o trecho e #if UNITY_EDITOR). Medi 68 a 140 bytes por troca
/// de texto no editor; parado, 0.
///
/// Sem GraphicRaycaster e com o raycastTarget desligado em tudo: o
/// clique do mouse anda e ataca, e a HUD nao pode roubar esse clique. O
/// sortingOrder fica abaixo dos outros Canvas (pausa, inventario, Game
/// Over e quest, que vao de 0 a 100), pra qualquer tela abrir por cima.
/// A excecao e a caixa de aviso, num Canvas aninhado com sortingOrder 50:
/// o jogador salva na pausa (0 nas dungeons, 2 na HUB), e o "Jogo salvo"
/// tem que aparecer por cima dela, mas ainda abaixo do Game Over (100).
///
/// O F1 nao esconde a HUD: ele e so do debug.
/// </summary>
public class GameHUD : MonoBehaviour
{
    [Header("Blocos")]
    [Tooltip("Bloco 1: vida, XP, habilidades, pocao, ouro, joias, volta a HUB, " +
             "combate e ponto livre. Fica desligado ate a arte chegar.")]
    [SerializeField] private GameObject hudBlock;

    [Tooltip("Bloco 4: a barra do inimigo no topo. Fica desligado ate a arte chegar.")]
    [SerializeField] private GameObject enemyBarBlock;

    [Header("De onde vem os numeros (vazio procura no Player)")]
    [SerializeField] private Health health;
    [SerializeField] private CharacterLevel level;
    [SerializeField] private PotionBelt belt;
    [SerializeField] private GoldWallet wallet;
    [SerializeField] private JewelPouch pouch;
    [SerializeField] private PlayerController controller;
    [SerializeField] private ReturnToHub returnToHub;

    [Header("Vida")]
    [SerializeField] private Image healthFill;
    [SerializeField] private TMP_Text healthText;

    [Header("Nivel e XP")]
    [SerializeField] private Image xpFill;
    [SerializeField] private TMP_Text levelText;

    [Tooltip("Aparece so com ponto livre pra gastar.")]
    [SerializeField] private GameObject freePointIcon;

    [Header("Habilidades (0 e o botao direito, 1 e a tecla 1)")]
    [Tooltip("O quadrado escuro Filled Radial360 por cima do icone.")]
    [SerializeField] private Image[] cooldownOverlays = new Image[2];

    [Tooltip("Os segundos que faltam, em cima do icone. Some com a habilidade pronta.")]
    [SerializeField] private TMP_Text[] cooldownTexts = new TMP_Text[2];

    [Header("Pocao, ouro e joias")]
    [SerializeField] private TMP_Text potionText;
    [SerializeField] private TMP_Text goldText;
    [SerializeField] private TMP_Text jewelText;

    [Header("Volta a HUB")]
    [Tooltip("A barra e o texto. So aparece enquanto o Player canaliza.")]
    [SerializeField] private GameObject channelBlock;
    [SerializeField] private Image channelFill;
    [SerializeField] private TMP_Text channelText;

    [Header("Avisos curtos")]
    [Tooltip("A caixa do aviso, num Canvas aninhado acima da pausa. Fica " +
             "desligada quando nao tem aviso.")]
    [SerializeField] private GameObject warningBox;

    [Tooltip("CanvasGroup da caixa. O fade mexe no alpha dele.")]
    [SerializeField] private CanvasGroup warningGroup;

    [SerializeField] private TMP_Text warningText;

    [Tooltip("As espadas. So aparecem no \"Em combate\".")]
    [SerializeField] private GameObject warningIcon;

    [Tooltip("Tempo com o aviso inteiro na tela, sem contar o fade. O mesmo do QuestToast.")]
    [SerializeField, Min(0.1f)] private float warningHoldSeconds = 2.5f;

    [SerializeField, Min(0.01f)] private float warningFadeSeconds = 0.35f;

    [Tooltip("Cor dos avisos de \"nao deu\": mochila cheia, sem pocoes, em combate...")]
    [SerializeField] private Color warningColor = new Color(1f, 0.35f, 0.35f, 1f);

    [Tooltip("Cor do \"Jogo salvo\". Em vermelho ele parecia erro.")]
    [SerializeField] private Color savedColor = new Color(0.96f, 0.93f, 0.85f, 1f);

    // Na ordem do enum HudWarning. Texto fixo: trocar de aviso nao monta
    // string nenhuma.
    private static readonly string[] WarningTexts =
    {
        "Mochila cheia",
        "Cinto de poções cheio",
        "Vida cheia",
        "Sem poções",
        "Jogo salvo",
        "Em combate",
    };

    /// <summary>
    /// Se o bloco 1 esta na tela. O PlayerDebugHUD pergunta isto pra
    /// nao desenhar as mesmas linhas duas vezes.
    /// </summary>
    public bool IsHudBlockOn => hudBlock != null && hudBlock.activeInHierarchy;

    /// <summary>Se o bloco 4, a barra do inimigo, esta na tela.</summary>
    public bool IsEnemyBarOn => enemyBarBlock != null && enemyBarBlock.activeInHierarchy;

    // As habilidades dos dois botoes, na ordem dos slots.
    private readonly Ability[] abilities = new Ability[2];

    // Os numeros que cada texto mostra agora. So remonto quando mudam.
    private readonly CachedText healthLine = new CachedText();
    private readonly CachedText levelLine = new CachedText();
    private readonly CachedText potionLine = new CachedText();
    private readonly CachedText goldLine = new CachedText();
    private readonly CachedText jewelLine = new CachedText();
    private readonly CachedText channelLine = new CachedText();
    private readonly CachedText[] cooldownLines = { new CachedText(), new CachedText() };

    // O XP que a barra mostra, pra saber no Update se ele mudou.
    private int shownXp = -1;

    // O aviso na caixa (-1 = nenhum ainda), quando ele apareceu (tempo
    // sem escala) e o "Em combate" do frame anterior.
    private int shownWarning = -1;
    private bool warningShowing;
    private float warningShownAt;
    private bool wasInCombat;

    private bool hasStarted;

    private void Awake()
    {
        // Fica dentro do Player, entao o pai resolve. Os campos existem
        // pra a HUD poder ser testada fora dele, ligando na mao.
        if (health == null) health = GetComponentInParent<Health>();
        if (level == null) level = GetComponentInParent<CharacterLevel>();
        if (belt == null) belt = GetComponentInParent<PotionBelt>();
        if (wallet == null) wallet = GetComponentInParent<GoldWallet>();
        if (pouch == null) pouch = GetComponentInParent<JewelPouch>();
        if (controller == null) controller = GetComponentInParent<PlayerController>();
        if (returnToHub == null) returnToHub = GetComponentInParent<ReturnToHub>();
    }

    private void OnEnable()
    {
        if (health != null) health.OnChanged += HandleHealthChanged;
        if (level != null) level.OnLevelChanged += HandleLevelChanged;
        if (belt != null) belt.OnChanged += HandlePotionsChanged;
        if (wallet != null) wallet.OnChanged += HandleGoldChanged;
        if (pouch != null) pouch.OnChanged += HandleJewelsChanged;
        HudWarnings.Raised += HandleWarning;

        // Na primeira vez quem atualiza e o Start, depois do Awake dos
        // outros componentes.
        if (hasStarted)
            RefreshAll();
    }

    private void OnDisable()
    {
        if (health != null) health.OnChanged -= HandleHealthChanged;
        if (level != null) level.OnLevelChanged -= HandleLevelChanged;
        if (belt != null) belt.OnChanged -= HandlePotionsChanged;
        if (wallet != null) wallet.OnChanged -= HandleGoldChanged;
        if (pouch != null) pouch.OnChanged -= HandleJewelsChanged;
        HudWarnings.Raised -= HandleWarning;

        // Nao desligo a caixa aqui: se quem esta desligando e o objeto
        // inteiro, mexer no filho da o erro "already being activated or
        // deactivated" da Unity. So escondo pelo alfa.
        warningShowing = false;
        if (warningGroup != null)
            warningGroup.alpha = 0f;
    }

    /// <summary>
    /// Pego as habilidades no Start e nao no Awake: o PlayerController
    /// preenche o botao direito vazio no Awake dele, e a ordem entre dois
    /// Awake e indefinida. Mesmo motivo do PlayerDebugHUD.
    /// </summary>
    private void Start()
    {
        if (controller != null)
        {
            abilities[0] = controller.RightClickAbility;
            abilities[1] = controller.Key1Ability;
        }

        hasStarted = true;
        RefreshAll();
    }

    private void Update()
    {
        // Com o bloco desligado nao tem o que desenhar. Os eventos
        // continuam valendo, e o resto volta no primeiro frame ligado.
        if (!IsHudBlockOn)
            return;

        if (level != null && level.Xp != shownXp)
            RefreshLevel();

        for (int i = 0; i < abilities.Length; i++)
            UpdateCooldown(i);

        UpdateReturnToHub();
        UpdateWarning();
    }

    private void RefreshAll()
    {
        RefreshHealth();
        RefreshLevel();
        RefreshPotions();
        RefreshGold();
        RefreshJewels();

        for (int i = 0; i < abilities.Length; i++)
            UpdateCooldown(i);

        UpdateReturnToHub();
    }

    private void HandleHealthChanged(float atual, float maxima) => RefreshHealth();
    private void HandleLevelChanged(bool subiuJogando) => RefreshLevel();
    private void HandlePotionsChanged(int quantas, int capacidade) => RefreshPotions();
    private void HandleGoldChanged(int quantia, int diferenca) => RefreshGold();
    private void HandleJewelsChanged(int quantas, int valor) => RefreshJewels();

    private void RefreshHealth()
    {
        if (health == null)
            return;

        if (healthFill != null)
            healthFill.fillAmount = health.Normalized;

        // Arredondo do jeito que aparece, entao 99,7 pra 99,8 nao
        // remonta nada.
        int atual = Mathf.RoundToInt(health.Current);
        int maxima = Mathf.RoundToInt(health.Max);

        if (healthText != null && healthLine.HasChanged(atual, maxima))
            healthText.SetText("{0}/{1}", atual, maxima);
    }

    private void RefreshLevel()
    {
        if (level == null)
            return;

        shownXp = level.Xp;

        if (xpFill != null)
            xpFill.fillAmount = level.LevelProgress;

        if (levelText != null && levelLine.HasChanged(level.Level, level.IsMaxLevel ? 1 : 0))
        {
            if (level.IsMaxLevel)
                levelText.SetText("MAX");
            else
                levelText.SetText("{0}", level.Level);
        }

        // Gastar ponto tambem dispara o OnLevelChanged, entao o icone
        // some no mesmo clique.
        if (freePointIcon != null)
            freePointIcon.SetActive(level.FreePoints > 0);
    }

    private void RefreshPotions()
    {
        if (belt != null && potionText != null && potionLine.HasChanged(belt.Count))
            potionText.SetText("{0}", belt.Count);
    }

    private void RefreshGold()
    {
        if (wallet != null && goldText != null && goldLine.HasChanged(wallet.Amount))
            goldText.SetText("{0}", wallet.Amount);
    }

    private void RefreshJewels()
    {
        if (pouch != null && jewelText != null && jewelLine.HasChanged(pouch.Count))
            jewelText.SetText("{0}", pouch.Count);
    }

    /// <summary>
    /// O escuro desce em volta do icone, de 1 logo depois do uso a 0
    /// pronta. O texto conta em decimos de segundo, entao troca no maximo
    /// 10 vezes por segundo, e so durante a recarga.
    /// </summary>
    private void UpdateCooldown(int i)
    {
        Ability habilidade = abilities[i];

        if (habilidade == null)
            return;

        if (cooldownOverlays[i] != null)
            cooldownOverlays[i].fillAmount = habilidade.CooldownFraction;

        int decimos = Mathf.CeilToInt(habilidade.CooldownRemaining * 10f);
        TMP_Text texto = cooldownTexts[i];

        if (texto == null || !cooldownLines[i].HasChanged(decimos))
            return;

        texto.enabled = decimos > 0;

        // Dois inteiros com a virgula no meio: o SetText com float escreve
        // ponto, e o jogo escreve "3,2 s".
        if (decimos > 0)
            texto.SetText("{0},{1}", decimos / 10, decimos % 10);
    }

    private void UpdateReturnToHub()
    {
        if (returnToHub == null)
            return;

        bool canalizando = returnToHub.IsChanneling;

        if (channelBlock != null && channelBlock.activeSelf != canalizando)
            channelBlock.SetActive(canalizando);

        if (canalizando)
        {
            if (channelFill != null)
                channelFill.fillAmount = returnToHub.ChannelProgress;

            int decimos = Mathf.CeilToInt(returnToHub.ChannelRemaining * 10f);

            if (channelText != null && channelLine.HasChanged(decimos))
                channelText.SetText("Voltando à HUB {0},{1} s", decimos / 10, decimos % 10);
        }

        // O "Em combate" passa pela mesma caixa dos outros avisos. So a
        // subida conta: o ReturnToHub deixa o ShowCombatWarning ligado 2 s,
        // e a caixa tem o tempo dela.
        bool emCombate = returnToHub.ShowCombatWarning;

        if (emCombate && !wasInCombat)
            HandleWarning(HudWarning.InCombat);

        wasInCombat = emCombate;
    }

    private void HandleWarning(HudWarning aviso)
    {
        if (warningBox == null)
            return;

        float agora = Time.unscaledTime;

        if (!warningShowing)
        {
            warningShowing = true;
            warningShownAt = agora;

            if (!warningBox.activeSelf)
                warningBox.SetActive(true);
        }
        else if (agora - warningShownAt > warningFadeSeconds)
        {
            // Ja estava na tela: volta pro alfa cheio e o tempo recomeca.
            // Se ainda estava no fade de entrada, deixo ele terminar.
            warningShownAt = agora - warningFadeSeconds;
        }

        int indice = (int)aviso;

        if (indice == shownWarning)
            return;

        shownWarning = indice;

        if (warningText != null)
        {
            warningText.SetText(WarningTexts[indice]);
            warningText.color = aviso == HudWarning.GameSaved ? savedColor : warningColor;
        }

        if (warningIcon != null)
            warningIcon.SetActive(aviso == HudWarning.InCombat);
    }

    private void UpdateWarning()
    {
        if (!warningShowing)
            return;

        float t = Time.unscaledTime - warningShownAt;
        float alpha;

        // So o fade de saida acaba com o aviso. O "Em combate" nasce dentro
        // deste mesmo Update, com t = 0 e alfa 0 no fade de entrada, e
        // sumia no frame em que aparecia.
        if (t < warningFadeSeconds)
            alpha = t / warningFadeSeconds;
        else if (t < warningFadeSeconds + warningHoldSeconds)
            alpha = 1f;
        else
            alpha = 1f - (t - warningFadeSeconds - warningHoldSeconds) / warningFadeSeconds;

        if (alpha <= 0f && t >= warningFadeSeconds)
        {
            alpha = 0f;
            warningShowing = false;
            warningBox.SetActive(false);
        }

        if (warningGroup != null && warningGroup.alpha != alpha)
            warningGroup.alpha = alpha;
    }
}
