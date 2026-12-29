using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Charge elements with Q/E/R, which cast the three elements of the active set.
/// The mouse wheel switches between sets. Left-click fires what the notes add up to:
/// WheelResolver decides (combos and the element table) and AttackCaster carries it out.
/// Put this on the Player (same object as PlayerController and PlayerAttack).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class ElementCaster : MonoBehaviour
{
    [Serializable]
    public class ElementSet
    {
        public string name;
        [Tooltip("One element per slot key (Q, E, R).")]
        public ElementType[] elements = new ElementType[3];
    }

    [Tooltip("Leave empty to use Assets/Resources/ElementLibrary (created automatically).")]
    [SerializeField] private ElementLibrary library;

    [Tooltip("Keys for the slots of the active set, in order.")]
    [SerializeField] private Key[] slotKeys = { Key.Q, Key.E, Key.R };

    [Tooltip("Sets of elements. The mouse wheel switches which set Q/E/R cast.")]
    [SerializeField] private ElementSet[] sets =
    {
        new ElementSet { name = "Set 1", elements = new[] { ElementType.Fire, ElementType.Earth, ElementType.Air } },
        new ElementSet { name = "Set 2", elements = new[] { ElementType.Water, ElementType.Life, ElementType.Electric } },
    };

    [Header("Switching sets")]
    [SerializeField] private bool scrollSwitchesSets = true;
    [SerializeField] private bool invertScroll = false;
    [Tooltip("Minimum seconds between switches, so one wheel notch = one switch.")]
    [SerializeField] private float scrollCooldown = 0.12f;

    [Tooltip("Clears all charged notes without firing.")]
    [SerializeField] private Key cancelKey = Key.X;
    [SerializeField] private int maxCharges = 6;
    [Tooltip("Delay between attacks when a full wheel is released.")]
    [SerializeField] private float timeBetweenAttacks = 0.22f;

    [Header("Where notes fire from if there is no staff")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.25f);
    [SerializeField] private int sortingOrder = 420;

    /// <summary>Currently charged elements, in order.</summary>
    public IReadOnlyList<ElementType> Charges => charges;
    public int MaxCharges => maxCharges;
    public ElementLibrary Library => library;
    public IReadOnlyList<ElementSet> Sets => sets;
    public IReadOnlyList<Key> SlotKeys => slotKeys;
    /// <summary>Index of the set Q/E/R currently cast.</summary>
    public int ActiveSet { get; private set; }

    /// <summary>(new set index) when the mouse wheel switches sets.</summary>
    public event Action<int> OnSetChanged;
    /// <summary>(set index, slot index) when a slot key is pressed.</summary>
    public event Action<int, int> OnSlotPressed;

    /// <summary>(index, element) when a new note is charged.</summary>
    public event Action<int, ElementType> OnChargeAdded;
    /// <summary>Charges were cleared without firing.</summary>
    public event Action OnChargesCancelled;
    /// <summary>A charge is being released; the list is the order they'll fire in.</summary>
    public event Action<IReadOnlyList<ElementType>> OnReleaseStarted;
    /// <summary>The notes on the wheel now add up to something else (null = wheel is empty).</summary>
    public event Action<WheelPlan> OnPlanChanged;
    /// <summary>(index in the released list) each time a note leaves.</summary>
    public event Action<int> OnNoteFired;
    /// <summary>Tried to charge but the staff is full.</summary>
    public event Action OnChargeRejected;

    /// <summary>Optional: returns the world position a released note should fire from (set by ChargeStaffUI).</summary>
    public Func<int, Vector2?> FiringOriginProvider;

    /// <summary>True while the basic lyre shot should be held back (notes charged, or this click released them).</summary>
    public bool BlocksBasicAttack => charges.Count > 0 || suppressUntilRelease;

    private readonly List<ElementType> charges = new();
    private PlayerController controller;
    private PlayerAttack basicAttack;
    private Health health;
    private AttackCaster attackCaster;
    private bool wasAttacking, suppressUntilRelease;
    private float nextScrollTime;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        basicAttack = GetComponent<PlayerAttack>();
        health = GetComponentInParent<Health>();
        if (library == null) library = Resources.Load<ElementLibrary>("ElementLibrary");
        if (library == null)
        {
            Debug.LogWarning("ElementCaster: no ElementLibrary found in Resources; using defaults without sprites.", this);
            library = ElementLibrary.CreateRuntimeDefault();
        }
        attackCaster = new AttackCaster(this, library, controller, sortingOrder);
    }

    private void Update()
    {
        if (health != null && health.IsDead) return;

        var kb = Keyboard.current;
        if (kb != null && sets != null && sets.Length > 0)
        {
            var set = sets[ActiveSet];
            for (int slot = 0; slot < slotKeys.Length; slot++)
            {
                if (slotKeys[slot] == Key.None || !kb[slotKeys[slot]].wasPressedThisFrame) continue;
                if (set.elements == null || slot >= set.elements.Length) continue;
                OnSlotPressed?.Invoke(ActiveSet, slot);
                AddCharge(set.elements[slot]);
            }
            if (cancelKey != Key.None && kb[cancelKey].wasPressedThisFrame) Cancel();
        }

        var mouse = Mouse.current;
        if (scrollSwitchesSets && mouse != null && sets != null && sets.Length > 1 && Time.time >= nextScrollTime)
        {
            float y = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(y) > 0.01f)
            {
                int step = y > 0f ? -1 : 1;
                if (invertScroll) step = -step;
                SetActiveSet((ActiveSet + step + sets.Length) % sets.Length);
                nextScrollTime = Time.time + scrollCooldown;
            }
        }

        bool attacking = controller.IsAttacking;
        if (attacking && !wasAttacking && charges.Count > 0) Release();
        if (!attacking) suppressUntilRelease = false;
        wasAttacking = attacking;
    }

    public void SetActiveSet(int index)
    {
        if (sets == null || sets.Length == 0) return;
        index = Mathf.Clamp(index, 0, sets.Length - 1);
        if (index == ActiveSet) return;
        ActiveSet = index;
        OnSetChanged?.Invoke(ActiveSet);
    }

    public void AddCharge(ElementType element)
    {
        if (charges.Count >= maxCharges) { OnChargeRejected?.Invoke(); return; }
        charges.Add(element);
        OnChargeAdded?.Invoke(charges.Count - 1, element);
        OnPlanChanged?.Invoke(WheelResolver.Resolve(charges));
    }

    public void Cancel()
    {
        if (charges.Count == 0) return;
        charges.Clear();
        OnChargesCancelled?.Invoke();
        OnPlanChanged?.Invoke(null);
    }

    public void Release()
    {
        if (charges.Count == 0) return;
        var sequence = new List<ElementType>(charges);
        charges.Clear();
        suppressUntilRelease = true;
        OnReleaseStarted?.Invoke(sequence);
        OnPlanChanged?.Invoke(null);
        StartCoroutine(FirePlan(WheelResolver.Resolve(sequence)));
    }

    private IEnumerator FirePlan(WheelPlan plan)
    {
        LayerMask hitLayers = basicAttack != null ? basicAttack.HitLayers : (LayerMask)~0;

        // notes that cancelled out just leave the staff
        for (int n = 0; n < plan.attackOfNote.Length; n++)
            if (plan.attackOfNote[n] < 0) OnNoteFired?.Invoke(n);

        for (int i = 0; i < plan.attacks.Count; i++)
        {
            if (health != null && health.IsDead) yield break;
            var attack = plan.attacks[i];
            // fire from the last note of the attack (the one that completed it)
            Vector2 origin = FiringOriginProvider?.Invoke(attack.notes[attack.notes.Count - 1])
                             ?? (Vector2)transform.position + muzzleOffset;
            attackCaster.Cast(attack, origin, hitLayers);
            foreach (int n in attack.notes) OnNoteFired?.Invoke(n);
            if (i < plan.attacks.Count - 1) yield return new WaitForSeconds(timeBetweenAttacks);
        }
    }
}
