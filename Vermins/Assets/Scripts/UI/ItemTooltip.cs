using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Caixa de detalhe do item e moldura de raridade nos espacos do
/// inventario. Antes cada espaco mostrava so o icone: sem nome, sem
/// raridade e sem os pontos, e o jogador nao sabia se o item que pegou
/// era melhor que o equipado.
///
/// Fica no Canvas de menus do GameHUD (aninhado, sortingOrder 2, acima do
/// inventario). O inventario e de cada cena e eu nao queria mexer nas 5,
/// entao no Start acho os 12 InventorySlotUI e os 3 espacos do
/// equipamento (inclusive os desligados) e ponho em cada um um
/// ItemSlotHover e uma Image filha com a moldura branca, atras do icone.
///
/// A moldura e pintada com a cor da raridade (a mesma do nome no chao) e
/// some com o espaco vazio. Ela so muda no OnInventoryChanged e no
/// OnEquipmentChanged, nunca por frame.
///
/// A caixa abre com o mouse em cima, do lado do espaco, sem seguir o
/// mouse: nome na cor da raridade, tipo, pontos, preco na loja e, nos
/// itens da mochila, a diferenca pro equipado do mesmo tipo. O texto so e
/// montado quando o mouse entra ou o item do espaco muda. No Update so
/// entra conferir se o espaco ainda esta na tela e se o jogo nao pausou.
///
/// Com o jogo pausado (timeScale 0) a caixa some: a pausa da HUB tem
/// sortingOrder 2, o mesmo dos menus, e os dois nao podem aparecer juntos.
/// </summary>
public class ItemTooltip : MonoBehaviour
{
    [Header("Caixa")]
    [Tooltip("O painel_tooltip em Sliced. A altura vem do texto (ContentSizeFitter).")]
    [SerializeField] private RectTransform box;

    [SerializeField] private TMP_Text nameText;

    [Tooltip("Tipo, pontos, comparacao e preco, com rich text.")]
    [SerializeField] private TMP_Text bodyText;

    [Tooltip("Distancia entre a caixa e o espaco, na tela de 1080.")]
    [SerializeField, Min(0f)] private float gap = 8f;

    [Header("Moldura de raridade")]
    [Tooltip("A slot_item_moldura_branca. O Unity pinta com a cor da raridade.")]
    [SerializeField] private Sprite rarityFrame;

    [Header("Player (vazio procura no pai)")]
    [SerializeField] private InventorySystem inventory;
    [SerializeField] private CharacterEquipment equipment;
    [SerializeField] private HubShop shop;

    // Cores do texto: o tipo em cinza, e a comparacao em verde e vermelho.
    private const string TypeColor = "#B8AE9C";
    private const string BetterColor = "#7CD67C";
    private const string WorseColor = "#FF6B6B";

    private readonly List<ItemSlotHover> hovers = new List<ItemSlotHover>();
    private readonly StringBuilder text = new StringBuilder(256);
    private readonly Vector3[] corners = new Vector3[4];

    private RectTransform area;
    private Canvas hudCanvas;
    private ItemSlotHover shown;

    // Comeca sujo: a primeira pintura das molduras espera o primeiro
    // Update, quando a InventoryUI ja numerou os espacos no Start dela.
    private bool framesDirty = true;

    /// <summary>Se a caixa esta na tela. Os testes e a loja perguntam.</summary>
    public bool IsShowing => shown != null;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponentInParent<InventorySystem>();
        if (equipment == null) equipment = GetComponentInParent<CharacterEquipment>();
        if (shop == null) shop = GetComponentInParent<HubShop>();

        area = box != null ? box.parent as RectTransform : null;
        var c = GetComponentInParent<Canvas>();
        hudCanvas = c != null ? c.rootCanvas : null;

        if (box == null || nameText == null || bodyText == null || area == null)
        {
            Debug.LogError("ItemTooltip: falta ligar a caixa ou os textos no prefab.", this);
            enabled = false;
            return;
        }

        box.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (inventory != null) inventory.OnInventoryChanged += MarkChanged;
        if (equipment != null) equipment.OnEquipmentChanged += MarkChanged;
        framesDirty = true;
    }

    private void OnDisable()
    {
        if (inventory != null) inventory.OnInventoryChanged -= MarkChanged;
        if (equipment != null) equipment.OnEquipmentChanged -= MarkChanged;
        HideNow();
    }

    private void Start()
    {
        // Uma vez por cena. O inventario e da cena e o Player tambem, entao
        // na troca de cena os dois nascem de novo e isto roda outra vez.
        foreach (var s in FindObjectsByType<InventorySlotUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            ItemSlotHover h = AddHover(s.gameObject);
            if (h != null) h.SetupBackpack(this, h.Frame, s);
        }

        foreach (var s in FindObjectsByType<WeaponSlotUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            AddEquipped(s.gameObject, EquipmentSlot.Weapon);

        foreach (var s in FindObjectsByType<ArmorSlotUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            AddEquipped(s.gameObject, EquipmentSlot.Armor);

        foreach (var s in FindObjectsByType<RingSlotUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            AddEquipped(s.gameObject, EquipmentSlot.Ring);
    }

    private void Update()
    {
        if (framesDirty)
        {
            RefreshFrames();

            // O item do espaco mudou com o mouse em cima (clicou pra
            // equipar, por exemplo): remonta a caixa ou fecha.
            if (shown != null)
                Show(shown);
        }

        // Fecha se o inventario fechou com o mouse em cima (o espaco
        // desligou junto) ou se o jogo pausou.
        if (shown != null && (!shown.isActiveAndEnabled || Time.timeScale == 0f))
            HideNow();
    }

    /// <summary>
    /// Poe o mouse em cima e a moldura num espaco da mochila com indice
    /// fixo. Era da grade da loja, que saiu em 09/12 (a loja escolhe no
    /// proprio inventario); ficou pra um espaco fora do inventario da cena.
    /// Devolve o ItemSlotHover criado.
    /// </summary>
    public ItemSlotHover RegisterBackpackSlot(GameObject espaco, int indice)
    {
        ItemSlotHover h = AddHover(espaco);
        if (h != null) h.SetupBackpack(this, h.Frame, indice);
        framesDirty = true;
        return h;
    }

    private void AddEquipped(GameObject espaco, EquipmentSlot slot)
    {
        ItemSlotHover h = AddHover(espaco);
        if (h != null) h.SetupEquipped(this, h.Frame, slot);
    }

    private ItemSlotHover AddHover(GameObject espaco)
    {
        if (espaco.GetComponent<ItemSlotHover>() != null)
            return null;

        // A moldura vai atras do icone e na frente do fundo do espaco: o
        // fundo e a Image do proprio espaco, e o icone e filho dele.
        var go = new GameObject("MolduraRaridade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = espaco.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(espaco.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetSiblingIndex(0);

        var moldura = go.GetComponent<Image>();
        moldura.sprite = rarityFrame;
        moldura.raycastTarget = false;
        moldura.enabled = false;

        var h = espaco.AddComponent<ItemSlotHover>();
        h.SetupBackpack(this, moldura, -1);
        hovers.Add(h);
        return h;
    }

    private void MarkChanged() => framesDirty = true;

    private void RefreshFrames()
    {
        framesDirty = false;

        for (int i = 0; i < hovers.Count; i++)
        {
            ItemSlotHover h = hovers[i];

            if (h == null || h.Frame == null)
                continue;

            EquipmentItem item = ItemOf(h);
            h.Frame.enabled = item != null;

            if (item != null)
                h.Frame.color = EquipmentItem.RarityColor(item.Rarity);
        }
    }

    private EquipmentItem ItemOf(ItemSlotHover h)
    {
        if (h.IsEquipped)
            return equipment != null ? equipment.GetItem(h.EquippedSlot) : null;

        int indice = h.BackpackIndex;
        return inventory != null && inventory.IsValidIndex(indice) ? inventory.GetItem(indice) : null;
    }

    /// <summary>Abre a caixa do lado do espaco. Espaco vazio fecha.</summary>
    public void Show(ItemSlotHover h)
    {
        if (!enabled || h == null || Time.timeScale == 0f)
            return;

        EquipmentItem item = ItemOf(h);

        if (item == null)
        {
            if (shown == h)
                HideNow();
            return;
        }

        shown = h;

        nameText.text = item.ItemName;
        nameText.color = EquipmentItem.RarityColor(item.Rarity);

        BuildBody(item, h.IsEquipped);
        bodyText.SetText(text);

        if (!box.gameObject.activeSelf)
            box.gameObject.SetActive(true);

        // A altura vem do texto: refaco o layout agora pra posicionar
        // com a altura certa, e nao a do item anterior.
        LayoutRebuilder.ForceRebuildLayoutImmediate(box);
        Place((RectTransform)h.transform);
    }

    /// <summary>Fecha a caixa, se ela for deste espaco.</summary>
    public void Hide(ItemSlotHover h)
    {
        if (shown == h)
            HideNow();
    }

    private void HideNow()
    {
        shown = null;

        if (box != null && box.gameObject.activeSelf)
            box.gameObject.SetActive(false);
    }

    private void BuildBody(EquipmentItem item, bool equipado)
    {
        text.Clear();
        text.Append("<color=").Append(TypeColor).Append('>').Append(SlotName(item.Slot)).Append("</color>\n");

        BonusPoints b = item.Bonus;
        int antes = text.Length;
        AppendPoints("Poder", b.Power);
        AppendPoints("Celeridade", b.Haste);
        AppendPoints("Vitalidade", b.Vitality);
        if (text.Length == antes)
            text.Append("Sem pontos");
        text.Append('\n');

        if (!equipado)
            AppendComparison(item);

        int preco = shop != null ? shop.SellPrice(item) : 0;
        text.Append("Vende por ").Append(preco).Append(" de ouro");
    }

    private void AppendPoints(string nome, int pontos)
    {
        if (pontos == 0)
            return;

        if (text.Length > 0 && text[text.Length - 1] != '\n')
            text.Append("   ");

        text.Append(nome).Append(" +").Append(pontos);
    }

    private void AppendComparison(EquipmentItem item)
    {
        EquipmentItem atual = equipment != null ? equipment.GetItem(item.Slot) : null;

        if (atual == null)
        {
            text.Append("Nada equipado nesse espaço\n");
            return;
        }

        BonusPoints novo = item.Bonus;
        BonusPoints velho = atual.Bonus;
        int antes = text.Length;
        AppendDifference("Poder", novo.Power - velho.Power);
        AppendDifference("Celeridade", novo.Haste - velho.Haste);
        AppendDifference("Vitalidade", novo.Vitality - velho.Vitality);

        if (text.Length == antes)
            text.Append("Igual ao equipado\n");
        else
            text.Append(" em relação ao equipado\n");
    }

    private void AppendDifference(string nome, int diferenca)
    {
        if (diferenca == 0)
            return;

        if (text[text.Length - 1] != '\n')
            text.Append(", ");

        text.Append("<color=").Append(diferenca > 0 ? BetterColor : WorseColor).Append('>');
        text.Append(diferenca > 0 ? "+" : "-").Append(Mathf.Abs(diferenca)).Append(' ').Append(nome).Append("</color>");
    }

    private static string SlotName(EquipmentSlot slot)
    {
        switch (slot)
        {
            case EquipmentSlot.Weapon: return "Arma";
            case EquipmentSlot.Armor: return "Armadura";
            default: return "Anel";
        }
    }

    /// <summary>
    /// Converte pixels de tela para coordenadas locais da area usando so o
    /// scaleFactor do Canvas do GameHUD. Nao uso ScreenPointToLocalPointInRectangle
    /// porque o GameHUD e filho do Player: enquanto o lobo gira, a matriz de
    /// mundo da area fica suja ate o Canvas desenhar.
    /// </summary>
    private Vector2 ScreenToArea(Vector2 screenPos)
    {
        float scale = hudCanvas != null && hudCanvas.scaleFactor > 0f ? hudCanvas.scaleFactor : 1f;
        Rect r = area.rect;
        return new Vector2(r.xMin + screenPos.x / scale, r.yMin + screenPos.y / scale);
    }

    /// <summary>
    /// Do lado direito do espaco, com o topo alinhado. Se nao couber na
    /// direita, vai pra esquerda; se passar de baixo da tela, sobe. Espaco
    /// do inventario da coluna da direita abre a esquerda da coluna, pra
    /// nao cobrir os outros espacos.
    /// </summary>
    private void Place(RectTransform espaco)
    {
        // O inventario fica num Canvas Overlay proprio da cena (nao gira com o
        // Player), entao os cantos dele ja estao em pixels de tela.
        espaco.GetWorldCorners(corners);
        Vector2 direita = ScreenToArea(corners[2]);
        Vector2 esquerda = ScreenToArea(corners[1]);

        Rect r = area.rect;
        float largura = box.rect.width;
        float altura = box.rect.height;
        bool cabeNaDireita = direita.x + gap + largura <= r.xMax;

        RectTransform coluna = InventoryColumn.Panel;
        if (coluna != null && espaco.IsChildOf(coluna))
        {
            esquerda.x = r.xMax - InventoryColumn.Width;
            cabeNaDireita = false;
        }

        box.pivot = new Vector2(cabeNaDireita ? 0f : 1f, 1f);
        float x = cabeNaDireita ? direita.x + gap : esquerda.x - gap;
        float y = Mathf.Clamp(direita.y, r.yMin + altura, r.yMax);
        box.localPosition = new Vector3(x, y, 0f);
    }
}
