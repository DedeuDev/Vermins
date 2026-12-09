using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Mouse em cima de um espaco de item: avisa o ItemTooltip pra abrir ou
/// fechar a caixa de detalhe. Quem poe este componente nos espacos e o
/// proprio ItemTooltip, no Start, pra nao mexer nas 5 cenas.
///
/// O espaco e da mochila (le o indice do InventorySlotUI na hora, porque
/// a InventoryUI so numera os espacos no Start dela) ou um dos 3 do
/// equipamento.
///
/// O IBeginDragHandler fecha a caixa quando o arraste do Rogger comeca: o
/// arraste so existe nos espacos da mochila, e nos do equipamento este
/// metodo nunca e chamado.
/// </summary>
public class ItemSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler
{
    private ItemTooltip tooltip;
    private InventorySlotUI backpackSlot;
    private int fixedIndex = -1;

    public bool IsEquipped { get; private set; }
    public EquipmentSlot EquippedSlot { get; private set; }

    /// <summary>A moldura de raridade, atras do icone.</summary>
    public Image Frame { get; private set; }

    /// <summary>O indice na mochila, ou -1 nos espacos do equipamento.</summary>
    public int BackpackIndex =>
        IsEquipped ? -1 : backpackSlot != null ? backpackSlot.SlotIndex : fixedIndex;

    /// <summary>Espaco da mochila do inventario do Rogger.</summary>
    public void SetupBackpack(ItemTooltip dono, Image moldura, InventorySlotUI espaco)
    {
        tooltip = dono;
        Frame = moldura;
        backpackSlot = espaco;
        IsEquipped = false;
    }

    /// <summary>Espaco da mochila com indice fixo (a grade da loja).</summary>
    public void SetupBackpack(ItemTooltip dono, Image moldura, int indice)
    {
        tooltip = dono;
        Frame = moldura;
        fixedIndex = indice;
        IsEquipped = false;
    }

    /// <summary>Um dos 3 espacos do equipamento.</summary>
    public void SetupEquipped(ItemTooltip dono, Image moldura, EquipmentSlot slot)
    {
        tooltip = dono;
        Frame = moldura;
        EquippedSlot = slot;
        IsEquipped = true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // Durante o arraste, a caixa atrapalharia ver onde o item vai cair.
        if (tooltip != null && !eventData.dragging)
            tooltip.Show(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (tooltip != null)
            tooltip.Hide(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (tooltip != null)
            tooltip.Hide(this);
    }
}
