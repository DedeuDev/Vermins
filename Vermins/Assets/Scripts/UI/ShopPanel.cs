using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A tela da loja da HUB. A conta continua na HubShop (no Player); aqui so
/// mostro e chamo. Antes a loja so existia no F2 do painel de debug.
///
/// Abre pelo ShopVendor (clique na banca) e fecha no botao, quando o lobo
/// se afasta mais de 5 m da banca, quando o jogo pausa (timeScale 0; a
/// pausa da HUB tem a mesma ordem do Canvas de menus) e quando o
/// inventario do Rogger abre. A loja e o inventario ficam os dois no
/// centro da tela, entao nunca aparecem juntos: abrir a loja fecha o
/// inventario (e a ficha vai junto), e o I com a loja aberta fecha a loja
/// e deixa o inventario abrir. Fecho na subida do IsOpen, e nao enquanto
/// ele estiver true, pra loja nao fechar no frame em que abre.
///
/// Na mochila, o clique so escolhe o item; quem vende e o botao "Vender
/// item". Venda nao tem volta, entao um clique so nao vende nada.
///
/// Os botoes ficam apagados quando a acao nao da (sem ouro, cinto cheio,
/// nada pra vender, nada escolhido). O texto so e remontado ao abrir, no
/// clique e nos eventos do ouro, das joias, do cinto, da mochila e do
/// equipamento. No Update so entra comparacao de numero e de bool.
/// </summary>
public class ShopPanel : MonoBehaviour
{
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

    [Header("Equipado (arma, armadura, anel)")]
    [SerializeField] private Image[] equippedIcons = new Image[3];
    [SerializeField] private Image[] equippedFrames = new Image[3];
    [SerializeField] private TMP_Text[] equippedNames = new TMP_Text[3];
    [SerializeField] private TMP_Text[] equippedInfos = new TMP_Text[3];
    [SerializeField] private Button[] sellEquippedButtons = new Button[3];

    [Header("Mochila")]
    [SerializeField] private TMP_Text backpackCountText;
    [Tooltip("Os 12 espacos da grade, cada um com Button.")]
    [SerializeField] private Button[] backpackSlots = new Button[InventorySystem.SlotCount];
    [SerializeField] private Image[] backpackIcons = new Image[InventorySystem.SlotCount];
    [SerializeField] private GameObject[] backpackSelected = new GameObject[InventorySystem.SlotCount];
    [SerializeField] private TMP_Text selectedText;
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private Button sellItemButton;
    [SerializeField] private Button sellBackpackButton;

    [Header("Outros")]
    [Tooltip("A caixa de detalhe da Tela 2. Poe a moldura e o mouse em cima na grade.")]
    [SerializeField] private ItemTooltip tooltip;

    [Tooltip("Com o lobo mais longe que isto da banca, a loja fecha. O " +
             "clique abre a 4 m (PlayerInteractor), entao 5 da folga.")]
    [SerializeField, Min(1f)] private float closeDistance = 5f;

    private const string MutedColor = "#B8AE9C";
    private static readonly Color Muted = new Color(0.72f, 0.68f, 0.61f, 1f);
    private static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f, 1f);
    private static readonly Color Off = new Color(0.6f, 0.58f, 0.55f, 0.6f);
    private static readonly string[] SlotNames = { "Arma", "Armadura", "Anel" };

    private readonly StringBuilder text = new StringBuilder(128);

    private HubShop shop;
    private GoldWallet wallet;
    private JewelPouch pouch;
    private PotionBelt belt;
    private CharacterEquipment equipment;
    private InventorySystem backpack;

    private InventoryUI[] inventories = new InventoryUI[0];
    private ShopVendor vendor;
    private bool open;
    private bool dirty = true;
    private bool inventoryWasOpen;
    private int selected = -1;

    /// <summary>Se a loja esta na tela. Os testes perguntam.</summary>
    public bool IsOpen => open;

    /// <summary>O espaco da mochila escolhido, ou -1.</summary>
    public int Selected => selected;

    private void Awake()
    {
        shop = GetComponentInParent<HubShop>();
        wallet = GetComponentInParent<GoldWallet>();
        pouch = GetComponentInParent<JewelPouch>();
        belt = GetComponentInParent<PotionBelt>();
        equipment = GetComponentInParent<CharacterEquipment>();
        backpack = GetComponentInParent<InventorySystem>();

        if (panel == null || goldText == null || shop == null)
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
            selected = -1;
            Act(shop.SellBackpack());
        });

        for (int i = 0; i < sellEquippedButtons.Length; i++)
        {
            var slot = (EquipmentSlot)i;
            sellEquippedButtons[i].onClick.AddListener(() => Act(shop.SellEquipped(slot)));
        }

        for (int i = 0; i < backpackSlots.Length; i++)
        {
            int indice = i;
            backpackSlots[i].onClick.AddListener(() => Select(indice));
        }

        // O Esc fecha so a loja; a pausa so abre no Esc seguinte.
        EscapeClose.Watch(panel, Close);
        panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (wallet != null) wallet.OnChanged += MarkDirty;
        if (pouch != null) pouch.OnChanged += MarkDirty;
        if (belt != null) belt.OnChanged += MarkDirty;
        if (equipment != null) equipment.OnEquipmentChanged += MarkDirty;
        if (backpack != null) backpack.OnInventoryChanged += MarkDirty;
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

    private void Start()
    {
        // O inventario e da cena, e o Player tambem: procurar uma vez basta.
        inventories = FindObjectsByType<InventoryUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (tooltip != null)
        {
            for (int i = 0; i < backpackSlots.Length; i++)
                tooltip.RegisterBackpackSlot(backpackSlots[i].gameObject, i);
        }
    }

    private void Update()
    {
        if (!open)
            return;

        if (Time.timeScale == 0f || TooFar())
        {
            Close();
            return;
        }

        // O I com a loja aberta: o inventario do Rogger abre sozinho, e eu
        // fecho a loja na subida.
        bool inventarioAberto = InventoryOpen();
        if (inventarioAberto && !inventoryWasOpen)
        {
            inventoryWasOpen = true;
            Close();
            return;
        }
        inventoryWasOpen = inventarioAberto;

        if (dirty)
            Refresh();
    }

    /// <summary>Abre a loja. O vendedor pode ser null num teste, e ai a distancia nao conta.</summary>
    public void Open(ShopVendor quem)
    {
        if (!enabled || Time.timeScale == 0f)
            return;

        vendor = quem;

        for (int i = 0; i < inventories.Length; i++)
        {
            if (inventories[i] != null)
                inventories[i].Close();
        }
        inventoryWasOpen = false;

        open = true;
        selected = -1;

        if (!panel.activeSelf)
            panel.SetActive(true);

        Refresh();
    }

    public void Close()
    {
        open = false;
        vendor = null;
        selected = -1;

        if (panel != null && panel.activeSelf)
            panel.SetActive(false);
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

    private void MarkDirty() => dirty = true;

    private void MarkDirty(int a, int b) => dirty = true;

    private void Act(bool fez)
    {
        if (fez)
            Refresh();
    }

    private void Select(int indice)
    {
        bool temItem = backpack != null && backpack.GetItem(indice) != null;
        selected = temItem && selected != indice ? indice : -1;
        Refresh();
    }

    private void SellSelected()
    {
        if (selected < 0)
            return;

        int indice = selected;
        selected = -1;
        Act(shop.SellFromBackpack(indice));
    }

    /// <summary>Remonta a tela. So ao abrir, no clique e nos eventos.</summary>
    private void Refresh()
    {
        dirty = false;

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

        // Equipado.
        for (int i = 0; i < SlotNames.Length; i++)
        {
            EquipmentItem item = equipment != null ? equipment.GetItem((EquipmentSlot)i) : null;
            SetItemImage(equippedIcons[i], equippedFrames[i], item);

            text.Clear();
            if (item == null)
            {
                text.Append("Nada equipado");
                equippedNames[i].color = Muted;
            }
            else
            {
                text.Append(item.ItemName);
                equippedNames[i].color = EquipmentItem.RarityColor(item.Rarity);
            }
            equippedNames[i].SetText(text);

            text.Clear();
            text.Append(SlotNames[i]);
            if (item != null)
                text.Append(" · ").Append(shop.SellPrice(item)).Append(" de ouro");
            equippedInfos[i].SetText(text);

            SetButton(sellEquippedButtons[i], item != null);
        }

        // Mochila.
        int quantos = 0;
        for (int i = 0; i < backpackSlots.Length; i++)
        {
            EquipmentItem item = backpack != null ? backpack.GetItem(i) : null;
            if (item != null)
                quantos++;

            Image icone = backpackIcons[i];
            bool temIcone = item != null && item.icon != null;
            if (icone.enabled != temIcone)
                icone.enabled = temIcone;
            if (temIcone)
                icone.sprite = item.icon;

            if (item == null && selected == i)
                selected = -1;
        }

        for (int i = 0; i < backpackSelected.Length; i++)
        {
            bool marcado = i == selected;
            if (backpackSelected[i].activeSelf != marcado)
                backpackSelected[i].SetActive(marcado);
        }

        text.Clear();
        text.Append(quantos).Append('/').Append(InventorySystem.SlotCount);
        backpackCountText.SetText(text);

        text.Clear();
        EquipmentItem escolhido = selected >= 0 ? backpack.GetItem(selected) : null;
        if (escolhido == null)
        {
            text.Append("<color=").Append(MutedColor).Append(">Clique num item para escolher</color>");
        }
        else
        {
            text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(EquipmentItem.RarityColor(escolhido.Rarity))).Append('>');
            text.Append(escolhido.ItemName).Append("</color> · ").Append(shop.SellPrice(escolhido)).Append(" de ouro");
        }
        selectedText.SetText(text);

        text.Clear();
        text.Append("Mochila inteira: ").Append(shop.BackpackValue).Append(" de ouro");
        totalText.SetText(text);

        SetButton(sellItemButton, escolhido != null);
        SetButton(sellBackpackButton, quantos > 0);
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

    private static void SetItemImage(Image icone, Image moldura, EquipmentItem item)
    {
        bool tem = item != null;

        if (icone != null)
        {
            bool temIcone = tem && item.icon != null;
            icone.enabled = temIcone;
            if (temIcone)
                icone.sprite = item.icon;
        }

        if (moldura != null)
        {
            moldura.enabled = tem;
            if (tem)
                moldura.color = EquipmentItem.RarityColor(item.Rarity);
        }
    }
}
