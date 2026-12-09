using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Arquivo do Ian. Poe o inventario do Rogger na coluna da direita, como
/// no Diablo 4 e no Path of Exile 2: a ficha em cima (CharacterSheet) e o
/// inventario embaixo, os dois com a mesma largura, colados na borda
/// direita, e o meio da tela livre pro lobo. Antes o inventario abria no
/// centro, por cima do lobo, num painel cinza sem a arte do Eduardo.
///
/// O inventario e de cada cena (HUB, as 3 dungeons e a Sandbox), e a
/// Sandbox tem outro desenho. Em vez de salvar as 5 cenas, arrumo em
/// runtime, uma vez no Start: troco o sprite do painel pelo
/// painel_inventario, ponho uma caixa "Coluna" dentro dele e passo pra ela
/// os 3 espacos do equipamento e a grade da mochila, nas posicoes novas.
/// O resto que era do painel (a secao do equipamento, o titulo e a dica
/// da Sandbox) eu desligo. Os objetos continuam no mesmo Canvas: o
/// arraste do Rogger guarda o Canvas no Setup.
///
/// Tudo e medido na tela de 1080 do GameHUD (largura 472, altura 606,
/// margem 24). O Canvas do inventario e outro, entao multiplico pela razao
/// entre os dois fatores de escala, e a Coluna leva a mesma escala: assim
/// a ficha, que fica no Canvas do GameHUD, encosta certinho em cima.
///
/// Os textos (contas, ouro e joias) so sao remontados nos eventos, com o
/// inventario aberto. No LateUpdate so entra conferir se a escala mudou.
/// </summary>
public class InventoryColumn : MonoBehaviour
{
    /// <summary>Largura da coluna, na tela de 1080.</summary>
    public const float Width = 472f;

    /// <summary>Altura da parte do inventario, na tela de 1080.</summary>
    public const float Height = 606f;

    /// <summary>Distancia da coluna ate a borda da tela.</summary>
    public const float Margin = 24f;

    private const float Pad = 24f;
    private const float Cell = 88f;
    private const float GridGapX = 24f;
    private const float GridGapY = 16f;
    private const float IconInset = 8f;

    [Header("Arte do Eduardo")]
    [SerializeField] private Sprite panelSprite;
    [SerializeField] private Sprite slotSprite;

    [Tooltip("A slot_item_moldura: a borda do espaco vazio. A de raridade desenha por cima.")]
    [SerializeField] private Sprite emptyFrameSprite;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private Sprite jewelSprite;

    [Header("Fonte")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Material fontMaterial;

    private static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f, 1f);
    private static readonly Color Muted = new Color(0.72f, 0.68f, 0.61f, 1f);
    private static readonly Color LineColor = new Color(0.72f, 0.68f, 0.61f, 0.25f);
    private static readonly Color GoldColor = new Color(1f, 0.85f, 0.3f, 1f);
    private static readonly Color JewelColor = new Color(0.45f, 0.85f, 1f, 1f);

    private static readonly string[] SlotNames = { "Arma", "Armadura", "Anel" };

    /// <summary>
    /// O painel do inventario da cena, ja arrumado na coluna. A ficha encosta
    /// nele, e a caixa de detalhe abre a esquerda dele. Null antes do Start.
    /// </summary>
    public static RectTransform Panel { get; private set; }

    /// <summary>
    /// Se a coluna esta na tela. O PlayerDebugHUD (OnGUI, que desenha por
    /// cima de tudo) pergunta pra nao cobrir o topo da ficha.
    /// </summary>
    public static bool IsOpen => Panel != null && Panel.gameObject.activeInHierarchy;

    private readonly StringBuilder text = new StringBuilder(32);

    private GoldWallet wallet;
    private JewelPouch pouch;
    private InventorySystem backpack;
    private CharacterEquipment equipment;

    private RectTransform panel;
    private RectTransform column;
    private Canvas panelCanvas;
    private Canvas hudCanvas;

    private TMP_Text equippedCount;
    private TMP_Text backpackCount;
    private TMP_Text goldText;
    private TMP_Text jewelText;
    private TMP_Text hintText;

    private readonly List<RectTransform> slots = new List<RectTransform>(16);

    private float appliedScale = -1f;
    private bool dirty = true;
    private bool framesOrdered;

    /// <summary>A dica do rodape. A loja troca enquanto esta aberta.</summary>
    public TMP_Text Hint => hintText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Panel = null;
    }

    private void Awake()
    {
        wallet = GetComponentInParent<GoldWallet>();
        pouch = GetComponentInParent<JewelPouch>();
        backpack = GetComponentInParent<InventorySystem>();
        equipment = GetComponentInParent<CharacterEquipment>();
        var c = GetComponentInParent<Canvas>();
        hudCanvas = c != null ? c.rootCanvas : null;
    }

    private void OnEnable()
    {
        if (wallet != null) wallet.OnChanged += MarkDirty;
        if (pouch != null) pouch.OnChanged += MarkDirty;
        if (backpack != null) backpack.OnInventoryChanged += MarkDirty;
        if (equipment != null) equipment.OnEquipmentChanged += MarkDirty;
        dirty = true;
    }

    private void OnDisable()
    {
        if (wallet != null) wallet.OnChanged -= MarkDirty;
        if (pouch != null) pouch.OnChanged -= MarkDirty;
        if (backpack != null) backpack.OnInventoryChanged -= MarkDirty;
        if (equipment != null) equipment.OnEquipmentChanged -= MarkDirty;
    }

    private void OnDestroy()
    {
        if (Panel == panel)
            Panel = null;
    }

    private void Start()
    {
        // O painel e o avo do espaco da mochila nas 5 cenas (o espaco fica
        // no SlotGrid, filho do painel).
        var espaco = FindFirstObjectByType<InventorySlotUI>(FindObjectsInactive.Include);
        if (espaco == null || espaco.transform.parent == null || espaco.transform.parent.parent == null)
            return;

        var grid = (RectTransform)espaco.transform.parent;
        panel = grid.parent as RectTransform;
        if (panel == null || hudCanvas == null)
            return;

        var pc = panel.GetComponentInParent<Canvas>(true);
        panelCanvas = pc != null ? pc.rootCanvas : null;
        if (panelCanvas == null)
            return;

        Build(grid);
        Panel = panel;
        Apply();
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.gameObject.activeInHierarchy)
            return;

        // A escala do Canvas muda com a resolucao. So reposiciono quando ela
        // muda, e e so comparar dois floats.
        if (!Mathf.Approximately(ScaleRatio(), appliedScale))
            Apply();

        if (!framesOrdered)
            OrderFrames();

        if (dirty)
            Refresh();
    }

    /// <summary>
    /// A borda do vazio vai no fundo e a de raridade (do ItemTooltip) logo
    /// acima, pra cor aparecer. O Start do ItemTooltip pode rodar antes ou
    /// depois do meu, entao acerto a ordem uma vez, na primeira abertura.
    /// </summary>
    private void OrderFrames()
    {
        framesOrdered = true;
        for (int i = 0; i < slots.Count; i++)
        {
            var vazia = slots[i].Find("MolduraVazia");
            var raridade = slots[i].Find("MolduraRaridade");
            if (vazia != null) vazia.SetSiblingIndex(0);
            if (raridade != null) raridade.SetSiblingIndex(1);
        }
    }

    private void MarkDirty(int a, int b) => dirty = true;

    private void MarkDirty() => dirty = true;

    private float ScaleRatio()
    {
        float p = panelCanvas.scaleFactor;
        return p > 0f ? hudCanvas.scaleFactor / p : 1f;
    }

    /// <summary>Tamanho e lugar do painel, no Canvas dele.</summary>
    private void Apply()
    {
        float k = ScaleRatio();
        appliedScale = k;

        panel.localScale = Vector3.one;
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 0f);
        panel.pivot = new Vector2(1f, 0f);
        panel.anchoredPosition = new Vector2(-Margin * k, Margin * k);
        panel.sizeDelta = new Vector2(Width * k, Height * k);

        column.localScale = new Vector3(k, k, 1f);
    }

    private void Refresh()
    {
        dirty = false;

        int equipados = 0;
        if (equipment != null)
        {
            if (equipment.GetItem(EquipmentSlot.Weapon) != null) equipados++;
            if (equipment.GetItem(EquipmentSlot.Armor) != null) equipados++;
            if (equipment.GetItem(EquipmentSlot.Ring) != null) equipados++;
        }

        int naMochila = 0;
        if (backpack != null)
        {
            for (int i = 0; i < InventorySystem.SlotCount; i++)
                if (backpack.GetItem(i) != null) naMochila++;
        }

        text.Clear();
        text.Append(equipados).Append("/3");
        equippedCount.SetText(text);

        text.Clear();
        text.Append(naMochila).Append('/').Append(InventorySystem.SlotCount);
        backpackCount.SetText(text);

        text.Clear();
        text.Append(wallet != null ? wallet.Amount : 0);
        goldText.SetText(text);

        text.Clear();
        text.Append(pouch != null ? pouch.Count : 0);
        jewelText.SetText(text);
    }

    // ---------------------------------------------------------------
    // Montagem, uma vez so
    // ---------------------------------------------------------------

    private void Build(RectTransform grid)
    {
        // O que ja era filho do painel, antes de eu mexer: desligo no fim.
        var antigos = new List<GameObject>();
        foreach (Transform t in panel)
            antigos.Add(t.gameObject);

        var img = panel.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = panelSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = true;
        }

        column = Node("Coluna", panel);
        column.anchorMin = new Vector2(0.5f, 0.5f);
        column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.anchoredPosition = Vector2.zero;
        column.sizeDelta = new Vector2(Width, Height);

        // ---- equipado ----
        Label("RotuloEquipado", Pad, -18f, 200f, 24f, "Equipado", 17f, TextAlignmentOptions.MidlineLeft, Muted);
        equippedCount = Label("ContaEquipado", Width - Pad - 100f, -18f, 100f, 24f, "0/3", 17f, TextAlignmentOptions.MidlineRight, Muted);

        var equipados = new RectTransform[3];
        var w = panel.GetComponentInChildren<WeaponSlotUI>(true);
        var a = panel.GetComponentInChildren<ArmorSlotUI>(true);
        var r = panel.GetComponentInChildren<RingSlotUI>(true);
        equipados[0] = w != null ? (RectTransform)w.transform : null;
        equipados[1] = a != null ? (RectTransform)a.transform : null;
        equipados[2] = r != null ? (RectTransform)r.transform : null;

        float passo = (Width - 2f * Pad) / 3f;
        for (int i = 0; i < 3; i++)
        {
            float x = Pad + passo * (i + 0.5f) - Cell * 0.5f;
            RectTransform espaco = equipados[i];

            // A Sandbox so tem a arma: no lugar dos outros ponho um espaco
            // vazio, pra coluna ficar igual a do jogo.
            if (espaco == null)
            {
                espaco = Node(SlotNames[i] + "Vazio", column);
                var fundo = espaco.gameObject.AddComponent<Image>();
                fundo.sprite = slotSprite;
                fundo.raycastTarget = false;
            }

            PlaceSlot(espaco, x, -48f);
            Label("Nome" + SlotNames[i], x - 15f, -48f - Cell - 4f, Cell + 30f, 22f, SlotNames[i], 15f, TextAlignmentOptions.Midline, Muted);
        }

        Line(-186f);

        // ---- mochila ----
        Label("RotuloMochila", Pad, -198f, 200f, 24f, "Mochila", 17f, TextAlignmentOptions.MidlineLeft, Muted);
        backpackCount = Label("ContaMochila", Width - Pad - 100f, -198f, 100f, 24f, "0/12", 17f, TextAlignmentOptions.MidlineRight, Muted);

        grid.SetParent(column, false);
        grid.localScale = Vector3.one;
        grid.anchorMin = new Vector2(0f, 1f);
        grid.anchorMax = new Vector2(0f, 1f);
        grid.pivot = new Vector2(0f, 1f);
        grid.anchoredPosition = new Vector2(Pad, -230f);
        grid.sizeDelta = new Vector2(4f * Cell + 3f * GridGapX, 3f * Cell + 2f * GridGapY);

        // O Rogger usa GridLayoutGroup nas 4 cenas; a Sandbox poe na mao.
        // Desligo o layout e ponho cada espaco no lugar, na ordem da
        // InventoryUI (a ordem dos filhos).
        foreach (var lg in grid.GetComponents<LayoutGroup>())
            lg.enabled = false;

        var espacos = grid.GetComponentsInChildren<InventorySlotUI>(true);
        for (int i = 0; i < espacos.Length; i++)
        {
            int col = i % 4;
            int lin = i / 4;
            var rt = (RectTransform)espacos[i].transform;
            rt.SetParent(grid, false);
            PlaceSlotIn(rt, col * (Cell + GridGapX), -lin * (Cell + GridGapY));
        }

        Line(-544f);

        // ---- rodape ----
        hintText = Label("Dica", Pad, -556f, 230f, 32f, "Clique para equipar ou guardar", 15f, TextAlignmentOptions.MidlineLeft, Muted);
        Icon("IconeOuro", coinSprite, Width - Pad - 172f, -560f, 24f);
        goldText = Label("Ouro", Width - Pad - 144f, -556f, 76f, 32f, "0", 19f, TextAlignmentOptions.MidlineLeft, GoldColor);
        Icon("IconeJoia", jewelSprite, Width - Pad - 62f, -560f, 24f);
        jewelText = Label("Joias", Width - Pad - 34f, -556f, 34f, 32f, "0", 19f, TextAlignmentOptions.MidlineLeft, JewelColor);

        // A grade e os espacos ja vieram pra Coluna: so desligo o que
        // ficou pra tras.
        foreach (var go in antigos)
        {
            if (go != null && !go.transform.IsChildOf(column))
                go.SetActive(false);
        }

        column.SetAsLastSibling();
    }

    private void PlaceSlot(RectTransform espaco, float x, float y)
    {
        espaco.SetParent(column, false);
        PlaceSlotIn(espaco, x, y);
    }

    /// <summary>
    /// Espaco de 88 com o fundo do Eduardo e o icone 8 px pra dentro. Texto
    /// dentro do espaco (o numero da Sandbox) some.
    /// </summary>
    private void PlaceSlotIn(RectTransform espaco, float x, float y)
    {
        espaco.localScale = Vector3.one;
        espaco.anchorMin = new Vector2(0f, 1f);
        espaco.anchorMax = new Vector2(0f, 1f);
        espaco.pivot = new Vector2(0f, 1f);
        espaco.anchoredPosition = new Vector2(x, y);
        espaco.sizeDelta = new Vector2(Cell, Cell);

        var fundo = espaco.GetComponent<Image>();
        if (fundo != null)
        {
            fundo.sprite = slotSprite;
            fundo.type = Image.Type.Simple;
            fundo.color = Color.white;
        }

        if (espaco.Find("MolduraVazia") == null)
        {
            var borda = Node("MolduraVazia", espaco);
            borda.anchorMin = Vector2.zero;
            borda.anchorMax = Vector2.one;
            borda.offsetMin = Vector2.zero;
            borda.offsetMax = Vector2.zero;
            borda.SetSiblingIndex(0);
            var bimg = borda.gameObject.AddComponent<Image>();
            bimg.sprite = emptyFrameSprite;
            bimg.raycastTarget = false;
        }
        slots.Add(espaco);

        foreach (Transform filho in espaco)
        {
            if (filho.GetComponent<Text>() != null || filho.GetComponent<TMP_Text>() != null)
            {
                filho.gameObject.SetActive(false);
                continue;
            }

            if (filho.name == "MolduraRaridade" || filho.name == "MolduraVazia" || filho.GetComponent<Image>() == null)
                continue;

            var rt = (RectTransform)filho;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(IconInset, IconInset);
            rt.offsetMax = new Vector2(-IconInset, -IconInset);
            filho.GetComponent<Image>().preserveAspect = true;
        }
    }

    private RectTransform Node(string nome, Transform pai)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        go.layer = pai.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        return rt;
    }

    private RectTransform At(string nome, float x, float y, float w, float h)
    {
        var rt = Node(nome, column);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    private TMP_Text Label(string nome, float x, float y, float w, float h, string valor, float size, TextAlignmentOptions align, Color cor)
    {
        var t = At(nome, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        if (fontMaterial != null) t.fontSharedMaterial = fontMaterial;
        t.text = valor;
        t.fontSize = size;
        t.alignment = align;
        t.color = cor;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    private void Icon(string nome, Sprite sprite, float x, float y, float size)
    {
        var i = At(nome, x, y, size, size).gameObject.AddComponent<Image>();
        i.sprite = sprite;
        i.preserveAspect = true;
        i.raycastTarget = false;
    }

    private void Line(float y)
    {
        var i = At("Linha", Pad, y, Width - 2f * Pad, 2f).gameObject.AddComponent<Image>();
        i.color = LineColor;
        i.raycastTarget = false;
    }
}
