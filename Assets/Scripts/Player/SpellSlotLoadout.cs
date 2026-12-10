using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SpellType
{
    None = 0,
    Fireball = 1,
    IceWall = 2
}

public class SpellSlotLoadout : MonoBehaviour
{
    [SerializeField] private SpellType[] slotSpells = new SpellType[2]
    {
        SpellType.Fireball,
        SpellType.IceWall
    };

    [SerializeField] private int selectedSlotIndex = 0;

    public event Action<int, SpellType> OnActiveSpellChanged;

    public int SlotCount => slotSpells != null ? slotSpells.Length : 0;
    public int SelectedSlotIndex => selectedSlotIndex;
    public SpellType ActiveSpell => GetSpellInSlot(selectedSlotIndex);

    private void Awake()
    {
        if (slotSpells == null || slotSpells.Length < 2)
        {
            slotSpells = new SpellType[2]
            {
                SpellType.Fireball,
                SpellType.IceWall
            };
        }
    }

    public SpellType GetSpellInSlot(int slotIndex)
    {
        if (slotSpells == null || slotIndex < 0 || slotIndex >= slotSpells.Length)
            return SpellType.None;

        return slotSpells[slotIndex];
    }

    public void SelectSlot(int slotIndex)
    {
        if (slotSpells == null || slotIndex < 0 || slotIndex >= slotSpells.Length)
            return;

        selectedSlotIndex = slotIndex;
        OnActiveSpellChanged?.Invoke(selectedSlotIndex, ActiveSpell);
    }

    public void AssignSlot(int slotIndex, SpellType spell)
    {
        if (slotSpells == null || slotIndex < 0 || slotIndex >= slotSpells.Length)
            return;

        slotSpells[slotIndex] = spell;
        if (slotIndex == selectedSlotIndex)
        {
            OnActiveSpellChanged?.Invoke(selectedSlotIndex, ActiveSpell);
        }
    }

    public void HandleNumberKeySelection(Keyboard keyboard)
    {
        if (keyboard == null)
            return;

        if (keyboard.digit1Key.wasPressedThisFrame && SlotCount > 0)
        {
            SelectSlot(0);
        }
        else if (keyboard.digit2Key.wasPressedThisFrame && SlotCount > 1)
        {
            SelectSlot(1);
        }
    }
}