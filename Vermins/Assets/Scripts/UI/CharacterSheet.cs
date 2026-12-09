using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A ficha do personagem: nivel, pontos livres, os 3 atributos com o botao
/// de gastar ponto e os numeros de agora (dano, vida e golpe a cada X s).
/// Antes os pontos so dava pra gastar nos botoes +P +C +V do painel de
/// debug, sem dizer o que cada um fazia nem quanto o equipamento somava.
///
/// Fica no Canvas de menus do GameHUD (sortingOrder 2, acima do Canvas do
/// inventario) e abre e fecha junto com o inventario do Rogger: no Update
/// leio o IsOpen das InventoryUI da cena, que e so um bool. Desde 09/12
/// (Etapa 3) ela desenha sem fundo proprio por cima da parte superior da
/// janela unica da direita (InventoryColumn, 560x1080 colada na borda
/// direita): cabecalho no topo, atributos na coluna da esquerda, e os
/// equipados do InventoryColumn ficam na coluna da direita, recebendo
/// clique porque o Painel da ficha nao tem raycast. O X no alto fecha tudo.
/// Com o jogo pausado (timeScale 0) ela some, porque a pausa da HUB tem o
/// mesmo sortingOrder dos menus, e volta sozinha se o inventario continuar
/// aberto.
///
/// O texto so e montado ao abrir e nos eventos (OnLevelChanged e
/// OnEquipmentChanged). A previa do botao + so e montada quando o mouse
/// entra nele, e sai da mesma conta que o CharacterAttributes aplica
/// (NumbersWith), entao o clique faz exatamente o que a previa disse.
///
/// Decimal com virgula: o SetText do TMP so escreve ponto, entao monto o
/// numero no StringBuilder na mao. O golpe vai com 3 casas, como no
/// PlayerDebugHUD: com 2, o 1,125 s de um ponto de Celeridade aparecia
/// 1,12.
/// </summary>
public class CharacterSheet : MonoBehaviour
{
    [Header("Ficha")]
    [Tooltip("O container transparente da ficha, sobreposto ao topo da janela unica da direita.")]
    [SerializeField] private RectTransform panel;

    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text freePointsText;
    [SerializeField] private GameObject freePointsIcon;

    [Tooltip("Pontos gastos em Poder, Celeridade e Vitalidade, nessa ordem.")]
    [SerializeField] private TMP_Text[] spentTexts = new TMP_Text[3];

    [Tooltip("O que o equipamento soma em cada atributo, na mesma ordem.")]
    [SerializeField] private TMP_Text[] equipmentTexts = new TMP_Text[3];

    [Tooltip("Os botoes +, na mesma ordem. Desativados sem ponto livre.")]
    [SerializeField] private Button[] plusButtons = new Button[3];

    [SerializeField] private TMP_Text damageText;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text cooldownText;

    [Header("Previa do botao +")]
    [Tooltip("Caixa com o painel_tooltip, sem raycast.")]
    [SerializeField] private RectTransform preview;
    [SerializeField] private TMP_Text previewText;

    [Tooltip("O X no alto da coluna. Fecha a ficha e o inventario.")]
    [SerializeField] private Button closeButton;

    [Header("Posicao")]
    [Tooltip("Distancia minima da borda da tela, na tela de 1080.")]
    [SerializeField, Min(0f)] private float margin = 24f;

    [Tooltip("Distancia entre a previa do + e a coluna.")]
    [SerializeField, Min(0f)] private float previewGap = 12f;

    // Cores: cinza nos rotulos e no zero, dourado no que vem do item.
    private const string MutedColor = "#B8AE9C";
    private const string BetterColor = "#7CD67C";
    private static readonly Color Muted = new Color(0.72f, 0.68f, 0.61f, 1f);
    private static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f, 1f);
    private static readonly Color ItemGold = new Color(0.93f, 0.78f, 0.42f, 1f);

    private static readonly string[] StatNames = { "Poder", "Celeridade", "Vitalidade" };
    private static readonly string[] StatHints = { "mais dano por golpe", "golpe mais rápido", "mais vida máxima (não cura)" };

    private readonly StringBuilder text = new StringBuilder(128);
    private readonly Vector3[] corners = new Vector3[4];

    private CharacterLevel level;
    private CharacterAttributes attributes;
    private CharacterEquipment equipment;
    private Health health;
    private MeleeAttack melee;
    private PlayerCombat combat;

    private InventoryUI[] inventories = new InventoryUI[0];
    private RectTransform area;

    private bool showing;
    private bool dirty = true;

    // O botao + com o mouse em cima, ou -1.
    private int hovered = -1;

    /// <summary>Se a ficha esta na tela. Os testes perguntam.</summary>
    public bool IsShowing => showing;

    /// <summary>Se a previa do + esta na tela.</summary>
    public bool IsPreviewShowing => preview != null && preview.gameObject.activeSelf;

    private void Awake()
    {
        level = GetComponentInParent<CharacterLevel>();
        attributes = GetComponentInParent<CharacterAttributes>();
        equipment = GetComponentInParent<CharacterEquipment>();
        health = GetComponentInParent<Health>();
        melee = GetComponentInParent<MeleeAttack>();
        combat = GetComponentInParent<PlayerCombat>();

        area = transform as RectTransform;

        if (panel == null || levelText == null || preview == null || previewText == null || level == null)
        {
            Debug.LogError("CharacterSheet: falta ligar o painel ou os textos no prefab, ou o Player nao tem CharacterLevel.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < plusButtons.Length; i++)
        {
            if (plusButtons[i] == null)
                continue;

            // Os listeners sao criados uma vez aqui, nunca por frame.
            int indice = i;
            plusButtons[i].onClick.AddListener(() => SpendPoint(indice));

            var trigger = plusButtons[i].GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = plusButtons[i].gameObject.AddComponent<EventTrigger>();

            var entrar = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entrar.callback.AddListener(_ => ShowPreview(indice));
            trigger.triggers.Add(entrar);

            var sair = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            sair.callback.AddListener(_ => HidePreview(indice));
            trigger.triggers.Add(sair);
        }

        if (closeButton != null)
            closeButton.onClick.AddListener(CloseInventory);

        panel.gameObject.SetActive(false);
        preview.gameObject.SetActive(false);
    }

    /// <summary>O X: fecha o inventario, e a ficha vai junto pelo IsOpen.</summary>
    private void CloseInventory()
    {
        for (int i = 0; i < inventories.Length; i++)
        {
            if (inventories[i] != null)
                inventories[i].Close();
        }
    }

    private void OnEnable()
    {
        if (level != null) level.OnLevelChanged += HandleLevelChanged;
        if (equipment != null) equipment.OnEquipmentChanged += MarkDirty;
        dirty = true;
    }

    private void OnDisable()
    {
        if (level != null) level.OnLevelChanged -= HandleLevelChanged;
        if (equipment != null) equipment.OnEquipmentChanged -= MarkDirty;
        SetShowing(false);
    }

    private void Start()
    {
        // O inventario e da cena, e o Player tambem: os dois nascem de novo
        // na troca de cena, entao procurar uma vez aqui basta. Na HUB sao 2
        // InventoryUI no mesmo painel, e por isso leio todas.
        inventories = FindObjectsByType<InventoryUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void Update()
    {
        bool aberto = Time.timeScale > 0f && InventoryOpen();

        if (aberto != showing)
            SetShowing(aberto);

        if (showing && dirty)
            Refresh();
    }

    private void LateUpdate()
    {
        // Posiciono todo frame com a ficha aberta, depois dos Update: o
        // CanvasScaler acerta a escala no Update dele, e o inventario muda
        // de tamanho junto. Sao 2 conversoes de ponto, sem lixo.
        if (showing)
            Place();
    }

    private bool InventoryOpen()
    {
        for (int i = 0; i < inventories.Length; i++)
        {
            if (inventories[i] != null && inventories[i].IsOpen)
                return true;
        }
        return false;
    }

    private void SetShowing(bool mostrar)
    {
        showing = mostrar;

        if (panel != null && panel.gameObject.activeSelf != mostrar)
            panel.gameObject.SetActive(mostrar);

        if (!mostrar)
        {
            hovered = -1;
            if (preview != null && preview.gameObject.activeSelf)
                preview.gameObject.SetActive(false);
            return;
        }

        Refresh();
        Place();
    }

    private void HandleLevelChanged(bool subiu) => dirty = true;

    private void MarkDirty() => dirty = true;

    private void SpendPoint(int indice)
    {
        if (level != null && level.TrySpendPoint((CharacterLevel.Stat)indice))
            Refresh();
    }

    /// <summary>Remonta os textos da ficha. So ao abrir e nos eventos.</summary>
    private void Refresh()
    {
        dirty = false;

        int livres = level.FreePoints;
        BonusPoints gastos = level.SpentPoints;
        BonusPoints doEquipamento = equipment != null ? equipment.TotalBonus : default;

        text.Clear();
        text.Append("Nível ").Append(level.Level);
        levelText.SetText(text);

        text.Clear();
        if (livres == 0)
            text.Append("Sem pontos livres");
        else
            text.Append(livres).Append(livres == 1 ? " ponto livre" : " pontos livres");
        freePointsText.SetText(text);
        freePointsText.color = livres > 0 ? Cream : Muted;

        if (freePointsIcon != null && freePointsIcon.activeSelf != (livres > 0))
            freePointsIcon.SetActive(livres > 0);

        SetStat(0, gastos.Power, doEquipamento.Power, livres);
        SetStat(1, gastos.Haste, doEquipamento.Haste, livres);
        SetStat(2, gastos.Vitality, doEquipamento.Vitality, livres);

        CurrentNumbers(out float dano, out float vida, out float golpe);

        text.Clear();
        AppendDecimal(dano, 1);
        damageText.SetText(text);

        text.Clear();
        text.Append(Mathf.RoundToInt(vida));
        healthText.SetText(text);

        text.Clear();
        AppendDecimal(golpe, 3);
        text.Append(" s");
        cooldownText.SetText(text);

        // O clique no + com o mouse em cima muda os numeros: a previa
        // acompanha, ou fecha se acabaram os pontos.
        if (hovered >= 0)
            ShowPreview(hovered);
    }

    private void SetStat(int i, int gasto, int doItem, int livres)
    {
        if (i < spentTexts.Length && spentTexts[i] != null)
        {
            text.Clear();
            text.Append(gasto);
            spentTexts[i].SetText(text);
            spentTexts[i].color = gasto > 0 ? Cream : Muted;
        }

        if (i < equipmentTexts.Length && equipmentTexts[i] != null)
        {
            text.Clear();
            if (doItem > 0)
                text.Append('+');
            text.Append(doItem);
            equipmentTexts[i].SetText(text);
            equipmentTexts[i].color = doItem > 0 ? ItemGold : Muted;
        }

        if (i < plusButtons.Length && plusButtons[i] != null)
            plusButtons[i].interactable = livres > 0;
    }

    /// <summary>
    /// Os numeros de agora. Com build, pela mesma conta da previa; sem
    /// build, o que estiver nos componentes.
    /// </summary>
    private void CurrentNumbers(out float dano, out float vida, out float golpe)
    {
        if (attributes != null && attributes.Build != null)
        {
            CharacterAttributes.Numbers n = attributes.NumbersWith(default);
            dano = n.Damage;
            vida = n.MaxHealth;
            golpe = n.AttackCooldown;
            return;
        }

        dano = melee != null ? melee.Damage : 0f;
        vida = health != null ? health.Max : 0f;
        golpe = combat != null ? combat.AttackCooldown : 0f;
    }

    private void ShowPreview(int indice)
    {
        hovered = indice;

        // Sem ponto livre ou sem build, o + esta desativado e nao tem o que
        // prever.
        bool pode = level.FreePoints > 0 && attributes != null && attributes.Build != null;
        if (!showing || !pode)
        {
            if (preview.gameObject.activeSelf)
                preview.gameObject.SetActive(false);
            return;
        }

        CharacterAttributes.Numbers agora = attributes.NumbersWith(default);
        CharacterAttributes.Numbers depois = attributes.NumbersWith(OnePoint(indice));

        text.Clear();
        text.Append("<b>").Append(StatNames[indice]).Append("</b>: ").Append(StatHints[indice]).Append('\n');
        text.Append("<color=").Append(MutedColor).Append('>');

        switch (indice)
        {
            case 0:
                text.Append("Dano </color>");
                AppendDecimal(agora.Damage, 1);
                text.Append(" » <color=").Append(BetterColor).Append('>');
                AppendDecimal(depois.Damage, 1);
                break;
            case 1:
                text.Append("Golpe a cada </color>");
                AppendDecimal(agora.AttackCooldown, 3);
                text.Append(" s » <color=").Append(BetterColor).Append('>');
                AppendDecimal(depois.AttackCooldown, 3);
                text.Append(" s");
                break;
            default:
                text.Append("Vida máxima </color>");
                text.Append(Mathf.RoundToInt(agora.MaxHealth));
                text.Append(" » <color=").Append(BetterColor).Append('>');
                text.Append(Mathf.RoundToInt(depois.MaxHealth));
                break;
        }
        text.Append("</color>");
        previewText.SetText(text);

        if (!preview.gameObject.activeSelf)
            preview.gameObject.SetActive(true);

        LayoutRebuilder.ForceRebuildLayoutImmediate(preview);
        PlacePreview((RectTransform)plusButtons[indice].transform);
    }

    private void HidePreview(int indice)
    {
        if (hovered != indice)
            return;

        hovered = -1;
        if (preview.gameObject.activeSelf)
            preview.gameObject.SetActive(false);
    }

    private static BonusPoints OnePoint(int indice)
    {
        switch (indice)
        {
            case 0: return new BonusPoints(1, 0, 0);
            case 1: return new BonusPoints(0, 1, 0);
            default: return new BonusPoints(0, 0, 1);
        }
    }

    /// <summary>Numero com virgula e casas fixas (1 a 3).</summary>
    private void AppendDecimal(float valor, int casas)
    {
        int escala = casas >= 3 ? 1000 : casas == 2 ? 100 : 10;
        int inteiro = Mathf.RoundToInt(valor * escala);

        if (inteiro < 0)
        {
            text.Append('-');
            inteiro = -inteiro;
        }

        text.Append(inteiro / escala).Append(',');

        // Zeros a esquerda do resto: 1,005 e nao 1,5.
        int resto = inteiro % escala;
        for (int casa = escala / 10; casa > 1 && resto < casa; casa /= 10)
            text.Append('0');
        text.Append(resto);
    }

    /// <summary>
    /// Sobreposto ao topo da janela unica da direita (InventoryColumn.Panel),
    /// com a mesma largura e altura SheetHeight, sem fundo nem moldura propria.
    /// Sem o inventario arrumado, fica colado no canto de cima a direita.
    /// </summary>
    private void Place()
    {
        Rect r = area.rect;
        panel.pivot = new Vector2(1f, 1f);

        RectTransform inv = InventoryColumn.Panel;
        if (inv == null)
        {
            panel.sizeDelta = new Vector2(InventoryColumn.Width, InventoryColumn.SheetHeight);
            panel.localPosition = new Vector3(r.xMax, r.yMax, 0f);
            return;
        }

        inv.GetWorldCorners(corners);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, corners[1], null, out Vector2 topoEsquerdo);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, corners[2], null, out Vector2 topoDireito);

        float largura = topoDireito.x - topoEsquerdo.x;
        panel.sizeDelta = new Vector2(largura, InventoryColumn.SheetHeight);
        panel.localPosition = new Vector3(topoDireito.x, topoDireito.y, 0f);
    }

    /// <summary>
    /// A esquerda da coluna, com o topo alinhado ao botao, dentro da tela.
    /// Na direita ela sairia da tela.
    /// </summary>
    private void PlacePreview(RectTransform botao)
    {
        Rect r = area.rect;
        botao.GetWorldCorners(corners);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, corners[1], null, out Vector2 topoDoBotao);

        panel.GetWorldCorners(corners);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, corners[0], null, out Vector2 esquerdaDaColuna);

        float largura = preview.rect.width;
        float altura = preview.rect.height;
        preview.pivot = new Vector2(1f, 1f);

        float x = Mathf.Max(esquerdaDaColuna.x - previewGap, r.xMin + margin + largura);
        float y = Mathf.Clamp(topoDoBotao.y, r.yMin + margin + altura, r.yMax - margin);
        preview.localPosition = new Vector3(x, y, 0f);
    }
}
