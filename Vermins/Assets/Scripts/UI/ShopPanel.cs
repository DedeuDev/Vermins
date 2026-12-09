using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A tela da loja da HUB. A conta continua na HubShop (no Player); aqui so
/// mostro e chamo. Antes a loja so existia no F2 do painel de debug.
///
/// Desde 09/12 (Layout) ela e a coluna da esquerda, como no Diablo 4 e no
/// PoE 2: colada na borda esquerda, da altura da tela e sem margem, e abre
/// junto o inventario da direita (InventoryColumn). Enquanto a loja esta
/// aberta, escondo o painel da quest do Eduardo com um CanvasGroup em
/// runtime (alpha 0, sem mexer no QuestUI) e devolvo alpha 1 ao fechar por
/// qualquer caminho. A loja nao repete mais a mochila nem o equipado: com
/// ela aberta, o clique num item do inventario (mochila ou equipado) so
/// escolhe o item, com o slot_item_selecionado em volta, e quem vende e o
/// botao "Vender item". Venda nao tem volta, entao um clique so nao vende
/// nada. Os cliques do Rogger perguntam aqui primeiro (SelectBackpack e
/// SelectEquipped, uma linha // Ian: em cada).
///
/// Fecha no X, no Esc (EscapeClose), quando o lobo se afasta mais de 5 m
/// da banca, quando o jogo pausa (timeScale 0) e quando o inventario fecha
/// (o I ou o X da coluna). Fechar a loja fecha o inventario junto, e a dica
/// do rodape do inventario volta pra "Clique para equipar ou guardar".
///
/// Os botoes ficam apagados quando a acao nao da (sem ouro, cinto cheio,
/// nada pra vender, nada escolhido). O texto so e remontado ao abrir, no
/// clique e nos eventos do ouro, das joias, do cinto, da mochila e do
/// equipamento. Sem lixo por frame.
/// </summary>
public class ShopPanel : MonoBehaviour
{
    private enum Pick { None, Backpack, Equipped }

    [Header("Painel")]
    [Tooltip("O painel_loja. Liga e desliga com a loja.")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text goldText;

    [Header("Pocao e joias")]
    [SerializeField] private TMP_Text potionInfoText;
    [SerializeField] private Button buyPotionButton;
    [SerializeField] private TMP_Text jewelNameText;
    [SerializeField] private TMP_Text jewelInfoText;
    [SerializeField] private Button sellJewelsButton;

    [Header("Item escolhido")]
    [SerializeField] private Image selectedIcon;
    [Tooltip("A slot_item_moldura_branca, pintada com a cor da raridade.")]
    [SerializeField] private Image selectedFrame;
    [SerializeField] private TMP_Text selectedNameText;
    [SerializeField] private TMP_Text selectedInfoText;
    [SerializeField] private Button sellItemButton;
    [Tooltip("O slot_item_selecionado. Vai pra dentro do espaco escolhido no inventario.")]
    [SerializeField] private RectTransform selectionMarker;

    [Header("Mochila inteira")]
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private Button sellBackpackButton;

    [Header("Posicao (na tela de 1080)")]
    [Tooltip("Largura da loja na tela de 1080, colada na borda esquerda e da altura da tela.")]
    [SerializeField, Min(100f)] private float width = 520f;

    [Tooltip("Com o lobo mais longe que isto da banca, a loja fecha. O " +
             "clique abre a 4 m (PlayerInteractor), entao 5 da folga.")]
    [SerializeField, Min(1f)] private float closeDistance = 5f;

    private const string ShopHint = "Clique para escolher e vender";
    private const string NormalHint = "Clique para equipar ou guardar";

    private static readonly Color Muted = new Color(0.72f, 0.68f, 0.61f, 1f);
    private static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f, 1f);
    private static readonly Color Off = new Color(0.6f, 0.58f, 0.55f, 0.6f);
    private static readonly string[] SlotNames = { "Arma", "Armadura", "Anel" };
    private static readonly string[] EquippedNames = { "Arma equipada", "Armadura equipada", "Anel equipado" };

    // O painel da quest e um campo privado do QuestUI do Eduardo. So leio
    // por reflexao pra esconder com um CanvasGroup enquanto a loja esta
    // aberta; o arquivo dele fica como esta.
    private static readonly FieldInfo QuestPanelField =
        typeof(QuestUI).GetField("questPanel", BindingFlags.Instance | BindingFlags.NonPublic);

    // A loja aberta agora, pros cliques do inventario do Rogger.
    private static ShopPanel openShop;

    private readonly StringBuilder text = new StringBuilder(128);

    private HubShop shop;
    private GoldWallet wallet;
    private JewelPouch pouch;
    private PotionBelt belt;
    private CharacterEquipment equipment;
    private InventorySystem backpack;
    private InventoryColumn column;

    private InventoryUI[] inventories = new InventoryUI[0];
    private RectTransform panelRect;
    private CanvasGroup questGroup;
    private bool questHidden;
    private bool savedQuestBlocksRaycasts = true;
    private ShopVendor vendor;
    private bool open;
    private bool dirty = true;

    private Pick pick;
    private int pickIndex = -1;
    private EquipmentItem pickItem;

    /// <summary>Se a loja esta na tela. Os testes perguntam.</summary>
    public bool IsOpen => open;

    /// <summary>O espaco da mochila escolhido, ou -1.</summary>
    public int Selected => pick == Pick.Backpack ? pickIndex : -1;

    /// <summary>O slot equipado escolhido (0 arma, 1 armadura, 2 anel), ou -1.</summary>
    public int SelectedEquipped => pick == Pick.Equipped ? pickIndex : -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        openShop = null;
    }

    /// <summary>
    /// O clique num espaco da mochila do Rogger. Com a loja aberta so
    /// escolhe o item pra vender e devolve true, e o clique nao equipa.
    /// </summary>
    public static bool SelectBackpack(int indice)
    {
        if (openShop == null || !openShop.open)
            return false;

        openShop.Choose(Pick.Backpack, indice);
        return true;
    }

    /// <summary>O clique num equipado do Rogger. Igual: so escolhe, nao guarda.</summary>
    public static bool SelectEquipped(EquipmentSlot slot)
    {
        if (openShop == null || !openShop.open)
            return false;

        openShop.Choose(Pick.Equipped, (int)slot);
        return true;
    }

    private void Awake()
    {
        shop = GetComponentInParent<HubShop>();
        wallet = GetComponentInParent<GoldWallet>();
        pouch = GetComponentInParent<JewelPouch>();
        belt = GetComponentInParent<PotionBelt>();
        equipment = GetComponentInParent<CharacterEquipment>();
        backpack = GetComponentInParent<InventorySystem>();
        panelRect = panel != null ? panel.transform as RectTransform : null;

        if (panelRect == null || goldText == null || shop == null)
        {
            Debug.LogError("ShopPanel: falta ligar o painel no prefab, ou o Player nao tem HubShop.", this);
            enabled = false;
            return;
        }

        // Os listeners sao criados uma vez aqui, nunca por frame.
        closeButton.onClick.AddListener(Close);
        buyPotionButton.onClick.AddListener(() => Act(shop.BuyPotion()));
        sellJewelsButton.onClick.AddListener(() => Act(shop.SellJewels()));
        sellItemButton.onClick.AddListener(SellSelected);
        sellBackpackButton.onClick.AddListener(() =>
        {
            if (pick == Pick.Backpack)
                ClearPick();
            Act(shop.SellBackpack());
        });

        // O Esc fecha a loja e o inventario que ela abriu; a pausa so abre
        // no Esc seguinte.
        EscapeClose.Watch(panel, Close);
        panel.SetActive(false);

        if (selectionMarker != null)
            selectionMarker.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (wallet != null) wallet.OnChanged += MarkDirty;
        if (pouch != null) pouch.OnChanged += MarkDirty;
        if (belt != null) belt.OnChanged += MarkDirty;
        if (equipment != null) equipment.OnEquipmentChanged += MarkDirty;
        if (backpack != null) backpack.OnInventoryChanged += MarkDirty;

        // Se a loja desativou com um item escolhido, o marcador so foi
        // escondido no OnDisable; devolvo ele pra dentro da loja agora.
        if (!open)
            HideMarker(true);
    }

    private void OnDisable()
    {
        if (wallet != null) wallet.OnChanged -= MarkDirty;
        if (pouch != null) pouch.OnChanged -= MarkDirty;
        if (belt != null) belt.OnChanged -= MarkDirty;
        if (equipment != null) equipment.OnEquipmentChanged -= MarkDirty;
        if (backpack != null) backpack.OnInventoryChanged -= MarkDirty;
        Close();
    }

    private void OnDestroy()
    {
        // Garante que o painel da quest nao fique escondido na troca de cena.
        ShowQuest();
    }

    private void Start()
    {
        // O inventario e da cena, e o Player tambem: procurar uma vez basta.
        inventories = FindObjectsByType<InventoryUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        column = transform.parent != null ? transform.parent.GetComponentInChildren<InventoryColumn>(true) : null;
    }

    private void Update()
    {
        if (!open)
            return;

        // O inventario fechou (o I ou o X da coluna): a loja vai junto.
        if (Time.timeScale == 0f || TooFar() || !InventoryOpen())
        {
            Close();
            return;
        }

        if (dirty)
            Refresh();
    }

    /// <summary>Abre a loja e o inventario. O vendedor pode ser null num teste, e ai a distancia nao conta.</summary>
    public void Open(ShopVendor quem)
    {
        if (!enabled || Time.timeScale == 0f)
            return;

        vendor = quem;
        openShop = this;
        ClearPick();

        // O inventario primeiro e a loja depois: a loja fica em cima na
        // pilha do EscapeClose, e um Esc fecha os dois pelo Close.
        for (int i = 0; i < inventories.Length; i++)
        {
            if (inventories[i] != null)
                inventories[i].Open();
        }

        open = true;

        if (!panel.activeSelf)
            panel.SetActive(true);

        if (column != null && column.Hint != null)
            column.Hint.SetText(ShopHint);

        HideQuest();
        Refresh();
        Place();
    }

    /// <summary>Fecha a loja e o inventario que ela abriu.</summary>
    public void Close()
    {
        bool estava = open;
        open = false;
        vendor = null;
        pick = Pick.None;
        pickIndex = -1;
        pickItem = null;

        if (openShop == this)
            openShop = null;

        // Restaura a quest, o painel, a dica e o inventario antes de mexer no
        // marcador, pra nenhuma excecao de hierarquia no OnDisable deixar o
        // jogo preso sem quest ou com a dica errada.
        ShowQuest();

        if (panel != null && panel.activeSelf)
            panel.SetActive(false);

        if (estava)
        {
            if (column != null && column.Hint != null)
                column.Hint.SetText(NormalHint);

            for (int i = 0; i < inventories.Length; i++)
            {
                if (inventories[i] != null)
                    inventories[i].Close();
            }
        }

        HideMarker(gameObject.activeInHierarchy);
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

    private bool TooFar()
    {
        if (vendor == null)
            return false;

        Collider corpo = vendor.Body;
        Vector3 lobo = shop.transform.position;
        Vector3 perto = corpo != null ? corpo.ClosestPoint(lobo) : vendor.transform.position;
        perto.y = lobo.y;
        return (perto - lobo).sqrMagnitude > closeDistance * closeDistance;
    }

    /// <summary>
    /// Esconde o painel da quest com um CanvasGroup enquanto a loja esta
    /// aberta. Nao desligo o GameObject pra QuestUI continuar atualizando o
    /// texto por baixo e o QuestToast seguir normal.
    /// </summary>
    private void HideQuest()
    {
        if (QuestPanelField == null || QuestUI.Instance == null)
            return;

        var go = QuestPanelField.GetValue(QuestUI.Instance) as GameObject;
        if (go == null)
            return;

        var group = go.GetComponent<CanvasGroup>();
        if (group == null)
            group = go.AddComponent<CanvasGroup>();

        if (!questHidden || questGroup != group)
        {
            if (questHidden && questGroup != null)
                RestoreQuestGroup();

            questGroup = group;
            savedQuestBlocksRaycasts = questGroup.blocksRaycasts;
            questHidden = true;
        }

        questGroup.alpha = 0f;
        questGroup.blocksRaycasts = false;
    }

    private void ShowQuest()
    {
        if (!questHidden)
            return;

        RestoreQuestGroup();
        questHidden = false;
        questGroup = null;
    }

    private void RestoreQuestGroup()
    {
        if (questGroup == null)
            return;

        questGroup.alpha = 1f;
        questGroup.blocksRaycasts = savedQuestBlocksRaycasts;
    }

    /// <summary>
    /// Coluna da esquerda: colada na borda esquerda, de y 0 ate y 1080, sem
    /// margem. As ancoras em (0,0)-(0,1) acompanham qualquer resolucao sem
    /// precisar recalcular por frame.
    /// </summary>
    private void Place()
    {
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 0.5f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = new Vector2(width, 0f);
    }

    private void MarkDirty() => dirty = true;

    private void MarkDirty(int a, int b) => dirty = true;

    private void Act(bool fez)
    {
        if (fez)
            Refresh();
    }

    private EquipmentItem ItemAt(Pick tipo, int indice)
    {
        if (tipo == Pick.Backpack)
            return backpack != null ? backpack.GetItem(indice) : null;
        if (tipo == Pick.Equipped)
            return equipment != null ? equipment.GetItem((EquipmentSlot)indice) : null;
        return null;
    }

    /// <summary>Escolhe ou troca o item. Clique de novo no mesmo, ou num espaco vazio, desfaz.</summary>
    private void Choose(Pick tipo, int indice)
    {
        EquipmentItem item = ItemAt(tipo, indice);
        bool mesmo = pick == tipo && pickIndex == indice;

        if (item == null || mesmo)
        {
            ClearPick();
        }
        else
        {
            pick = tipo;
            pickIndex = indice;
            pickItem = item;
            ShowMarker();
        }

        Refresh();
    }

    private void ClearPick()
    {
        pick = Pick.None;
        pickIndex = -1;
        pickItem = null;
        HideMarker(gameObject.activeInHierarchy);
    }

    private void HideMarker(bool reparentar)
    {
        if (selectionMarker == null)
            return;

        if (selectionMarker.gameObject.activeSelf)
            selectionMarker.gameObject.SetActive(false);

        // Volta pra dentro da loja: o espaco e da cena e some na troca de cena.
        // Durante OnDisable a Unity nao deixa trocar o pai; deixo pro OnEnable.
        if (reparentar && selectionMarker.parent != transform)
            selectionMarker.SetParent(transform, false);
    }

    /// <summary>Poe o slot_item_selecionado em volta do espaco escolhido, 4 px pra fora da moldura de raridade.</summary>
    private void ShowMarker()
    {
        if (selectionMarker == null)
            return;

        Transform espaco = FindSlot();
        if (espaco == null)
        {
            selectionMarker.gameObject.SetActive(false);
            return;
        }

        selectionMarker.SetParent(espaco, false);
        selectionMarker.anchorMin = Vector2.zero;
        selectionMarker.anchorMax = Vector2.one;
        selectionMarker.offsetMin = new Vector2(-4f, -4f);
        selectionMarker.offsetMax = new Vector2(4f, 4f);
        selectionMarker.localScale = Vector3.one;
        selectionMarker.SetAsLastSibling();
        selectionMarker.gameObject.SetActive(true);
    }

    /// <summary>O espaco do item escolhido no inventario da cena. So no clique.</summary>
    private Transform FindSlot()
    {
        RectTransform painel = InventoryColumn.Panel;
        if (painel == null)
            return null;

        if (pick == Pick.Backpack)
        {
            var espacos = painel.GetComponentsInChildren<InventorySlotUI>(true);
            for (int i = 0; i < espacos.Length; i++)
            {
                if (espacos[i].SlotIndex == pickIndex)
                    return espacos[i].transform;
            }
            return null;
        }

        Component c = null;
        switch ((EquipmentSlot)pickIndex)
        {
            case EquipmentSlot.Weapon: c = painel.GetComponentInChildren<WeaponSlotUI>(true); break;
            case EquipmentSlot.Armor: c = painel.GetComponentInChildren<ArmorSlotUI>(true); break;
            case EquipmentSlot.Ring: c = painel.GetComponentInChildren<RingSlotUI>(true); break;
        }
        return c != null ? c.transform : null;
    }

    private void SellSelected()
    {
        Pick tipo = pick;
        int indice = pickIndex;
        ClearPick();

        if (tipo == Pick.Backpack)
            Act(shop.SellFromBackpack(indice));
        else if (tipo == Pick.Equipped)
            Act(shop.SellEquipped((EquipmentSlot)indice));
        else
            Refresh();
    }

    /// <summary>Remonta a tela. So ao abrir, no clique e nos eventos.</summary>
    private void Refresh()
    {
        dirty = false;

        // O item escolhido saiu do lugar (arraste, venda, equipou): desfaz.
        if (pick != Pick.None && ItemAt(pick, pickIndex) != pickItem)
            ClearPick();

        text.Clear();
        text.Append(wallet.Amount);
        goldText.SetText(text);

        // Pocao.
        text.Clear();
        text.Append(shop.PotionPrice).Append(" de ouro · cinto ").Append(belt.Count).Append('/').Append(belt.Capacity);
        potionInfoText.SetText(text);
        SetButton(buyPotionButton, !belt.IsFull && wallet.Amount >= shop.PotionPrice);

        // Joias.
        text.Clear();
        if (pouch.Count == 0)
            text.Append("Nenhuma joia");
        else
            text.Append(pouch.Count).Append(pouch.Count == 1 ? " joia" : " joias");
        jewelNameText.SetText(text);

        text.Clear();
        text.Append("valem ").Append(shop.JewelsValue).Append(" de ouro");
        jewelInfoText.SetText(text);
        SetButton(sellJewelsButton, pouch.Count > 0);

        // Item escolhido.
        EquipmentItem item = pickItem;
        bool tem = item != null;
        bool temIcone = tem && item.icon != null;
        if (selectedIcon.enabled != temIcone)
            selectedIcon.enabled = temIcone;
        if (temIcone)
            selectedIcon.sprite = item.icon;
        if (selectedFrame.enabled != tem)
            selectedFrame.enabled = tem;
        if (tem)
            selectedFrame.color = EquipmentItem.RarityColor(item.Rarity);

        text.Clear();
        if (tem)
        {
            text.Append(item.ItemName);
            selectedNameText.color = EquipmentItem.RarityColor(item.Rarity);
        }
        else
        {
            text.Append("Nenhum item escolhido");
            selectedNameText.color = Muted;
        }
        selectedNameText.SetText(text);

        text.Clear();
        if (tem)
        {
            int s = (int)item.Slot;
            text.Append(pick == Pick.Equipped ? EquippedNames[s] : SlotNames[s]);
            text.Append(" · ").Append(shop.SellPrice(item)).Append(" de ouro");
        }
        else
        {
            text.Append("Clique num item do inventário");
        }
        selectedInfoText.SetText(text);
        SetButton(sellItemButton, tem);

        // Mochila inteira.
        text.Clear();
        text.Append("Mochila inteira: ").Append(shop.BackpackValue).Append(" de ouro");
        totalText.SetText(text);
        SetButton(sellBackpackButton, shop.BackpackCount > 0);
    }

    /// <summary>
    /// Apaga o botao e o texto dele. O SpriteSwap so troca o fundo, e o
    /// texto claro em cima do botao cinza ainda parecia clicavel.
    /// </summary>
    private static void SetButton(Button botao, bool ativo)
    {
        if (botao.interactable != ativo)
            botao.interactable = ativo;

        var rotulo = botao.GetComponentInChildren<TMP_Text>(true);
        if (rotulo != null)
            rotulo.color = ativo ? Cream : Off;
    }
}
