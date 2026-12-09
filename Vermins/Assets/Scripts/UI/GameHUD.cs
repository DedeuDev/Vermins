using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A HUD de verdade, que vai trocar o painel cinza do PlayerDebugHUD:
/// vida, nivel e XP, as 2 habilidades, pocao, ouro, joias, volta a HUB,
/// o aviso de combate e o ponto livre. Fica no GameHUD.prefab, aninhado
/// no Player.prefab, entao vai junto pra toda cena que tem o Player.
///
/// Montei em 09/12 com pecas provisorias (Image lisa e os icones de
/// Placeholders/Icones), antes da arte do Eduardo chegar. Por isso cada
/// bloco comeca desligado no prefab e a build continua mostrando o
/// debug. Quando o bloco Hud liga, o PlayerDebugHUD pergunta
/// IsHudBlockOn e para de desenhar as linhas que ele mostra.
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
/// Inspector (o trecho e #if UNITY_EDITOR). Medi 82 a 143 bytes por troca
/// de texto no editor; parado, 0.
///
/// Sem GraphicRaycaster e com o raycastTarget desligado em tudo: o
/// clique do mouse anda e ataca, e a HUD nao pode roubar esse clique. O
/// sortingOrder fica abaixo dos outros Canvas (pausa, inventario, Game
/// Over e quest, que vao de 0 a 100), pra qualquer tela abrir por cima.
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

    [Tooltip("\"Em combate\", quando aperta T perto de inimigo. Some sozinho.")]
    [SerializeField] private GameObject combatWarning;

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

        bool emCombate = returnToHub.ShowCombatWarning;

        if (combatWarning != null && combatWarning.activeSelf != emCombate)
            combatWarning.SetActive(emCombate);
    }
}
