
using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using UnityEngine;

public class TroopInGame : MonoBehaviour
{
    [Header("DATA")]
    public TroopCardData CardData { get; private set; }
    public TroopCardInstance CardInstance { get; private set; }
    public bool IsAlly { get; private set; }

    [Header("CURRENT STATS")]
    [SerializeField] private int currentAttack;
    [SerializeField] private int currentHealth;
    [SerializeField] private int maxHealth;
    [SerializeField] private int currentArmor;
    [SerializeField] private int currentShield;
    [SerializeField] private int maxShield;
    [SerializeField] private int currentShieldArmor;
    [SerializeField] private int currentBurn;
    [SerializeField] private int currentOverstrike;

    // ==========================================
    // CURRENT ATTRIBUTES
    // ==========================================

    [ShowInInspector, ReadOnly]
    public int CurrentCost =>
        CardInstance?.CurrentCost ?? 0;

    [ShowInInspector, ReadOnly]
    public CardRarity CurrentRarity =>
        CardInstance?.CurrentRarity ?? default;

    [ShowInInspector, ReadOnly]
    public IReadOnlyList<CardFamily> CurrentFamilies =>
        CardInstance?.CurrentFamilies
        ?? Array.Empty<CardFamily>();

    public bool HasFamily(CardFamily family)
    {
        return CardInstance?.HasFamily(family) == true;
    }

    public int CurrentAttack => currentAttack;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public int CurrentArmor => currentArmor;
    public int CurrentShield => currentShield;
    public int MaxShield => maxShield;
    public int CurrentShieldArmor => currentShieldArmor;
    public int CurrentBurn => currentBurn;
    public int CurrentOverstrike => currentOverstrike;

    public bool IsAlive => currentHealth > 0;
    public bool HasAttackOpportunity { get; private set; }
    public TroopInGame Killer { get; private set; }
    public TroopDeathType DeathType { get; private set; }

    [Header("STATUS MARKS")]
    [SerializeField] private bool isStunned;
    [SerializeField, Range(0, 3)] private int frostLevel;
    [SerializeField, Min(0)] private int burnMark;
    [SerializeField, Min(0)] private int poisonRemainingPeriods;
    [SerializeField] private bool isBleeding;

    public bool IsStunned => isStunned || frostLevel > 0;
    public int FrostLevel => frostLevel;
    public int BurnMark => burnMark;
    public int PoisonRemainingPeriods => poisonRemainingPeriods;
    public bool IsPoisoned => poisonRemainingPeriods > 0;
    public bool IsBleeding => isBleeding;

    // Se consulta al preparar los ataques del carril.
    public bool CanAttack => CardInstance != null && IsAlive && CurrentAttack > 0 && !deathProcessed;

    private TroopDisplay troopDisplay;

    private bool deployed;
    private bool deathProcessed;
    private bool deferDeathDuringCombat;

    // Eventos reservados para futuras habilidades.
    public event Action<TroopInGame> OnDeploy;
    public event Action<TroopInGame, int, TroopInGame> OnDamaged;
    public event Action<TroopInGame, TroopInGame> OnKill;
    public event Action<TroopInGame> OnDeath;

    [Header("CURRENT PASSIVES")]
    [SerializeField] private List<AbilityPassive> currentPassives = new();

    public IReadOnlyList<AbilityPassive> CurrentPassives => currentPassives;

    public bool HasPassive(AbilityPassive passive)
    {
        return currentPassives.Contains(passive);
    }

    [Button]
    public void AddPassive(AbilityPassive passive)
    {
        if (passive == AbilityPassive.None ||
            currentPassives.Contains(passive))
            return;

        currentPassives.Add(passive);

        if (deployed)
            RefreshDisplay();
    }

    public void RemovePassive(AbilityPassive passive)
    {
        if (!currentPassives.Remove(passive))
            return;

        if (deployed)
            RefreshDisplay();
    }

    public void GrantAttackOpportunity()
    {
        HasAttackOpportunity = true;
    }

    public void RemoveAttackOpportunity()
    {
        HasAttackOpportunity = false;

        // Si estaba esperando para morir, solicitar su muerte.
        if (CurrentHealth <= 0)
        {
            GameManager.Instance?.Resolver?.RequestDeath(this);
        }
    }
    public void Initialize(TroopCardInstance card, bool isAlly)
    {
        if (card == null)
        {
            Debug.LogError("No se puede inicializar una tropa sin CardInstance.");
            return;
        }

        CardInstance = card;
        CardData = card.CardData as TroopCardData;
        IsAlly = isAlly;

        if (CardData == null)
        {
            Debug.LogError("La instancia no contiene un TroopCardData válido.");
            CardInstance = null;
            return;
        }

        // ==========================================
        // CURRENT STATS
        // ==========================================

        currentAttack = card.CurrentAttack;

        maxHealth = card.CurrentHealth;
        currentHealth = maxHealth;

        currentArmor = card.CurrentArmor;
        maxShield = card.CurrentShield;
        currentShield = maxShield;
        currentShieldArmor = card.CurrentShieldArmor;

        currentBurn = card.CurrentBurn;
        currentOverstrike = card.CurrentOverstrike;

        // ==========================================
        // CURRENT PASSIVES
        // ==========================================

        currentPassives.Clear();

        foreach (AbilityPassive passive in card.CurrentPassives)
        {
            AddPassive(passive);
        }

        // ==========================================
        // RESET STATUS MARKS
        // ==========================================

        isStunned = false;
        frostLevel = 0;
        burnMark = 0;
        poisonRemainingPeriods = 0;
        isBleeding = false;

        // ==========================================
        // RESET DEPLOYMENT STATE
        // ==========================================

        deployed = false;
        deathProcessed = false;

        // ==========================================
        // RESET ANIMATOR
        // ==========================================

        Animator animator = GetComponentInChildren<Animator>(true);

        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }

        // ==========================================
        // TROOP DISPLAY
        // ==========================================

        troopDisplay = GetComponentInChildren<TroopDisplay>(true);

        if (troopDisplay != null)
        {
            troopDisplay.Initialize(CardData, isAlly);
            RefreshDisplay();
        }

        // ==========================================
        // RESET KILLER AND ATTACK OPPORTUNITY
        // ==========================================
        Killer = null;
        HasAttackOpportunity = false;
        DeathType = TroopDeathType.Normal;
    }


    public void NotifyDeploy()
    {
        if (deployed || CardData == null)
            return;

        deployed = true;
        OnDeploy?.Invoke(this);
    }


    // =====================================================
    // ATTACK
    // =====================================================
    [Button]
    public void Attack()
    {
        GameManager.Instance?.Resolver?.RequestAttack(this);
    }

    // =====================================================
    // DAMAGE
    // =====================================================


    [Button]
    public DamageResult TakeDamage(int damage, TroopInGame attacker = null, bool trueDamage = false, bool triggersBurn = true)
    {
        if (damage <= 0 || deathProcessed || !IsAlive)
            return new DamageResult(0, 0, 0, false);

        // BURN
        if (triggersBurn)
        {
            int burnDamage = ConsumeBurn();

            if (burnDamage > 0)
            {
                damage += burnDamage;

                Debug.Log(
                    $"BURN - {CardData.CardName} received " +
                    $"{burnDamage} additional damage."
                );
            }
        }

        bool hasBreak = attacker != null &&
            attacker.HasPassive(AbilityPassive.Break);

        int healthBefore = currentHealth;
        int shieldBefore = currentShield;

        int healthDamage = 0;
        int shieldDamage = 0;
        int blockedDamage = 0;

        if (trueDamage)
        {
            // True Damage ignora todas las protecciones.
            healthDamage = Mathf.Min(currentHealth, damage);

            currentHealth -= healthDamage;
        }
        else if (currentShield > 0)
        {
            if (hasBreak)
            {
                // Break destruye todo el escudo.
                currentShield = 0;
                shieldDamage = shieldBefore;

                // Solo el daño sobrante pasa al HP.
                int excessDamage = Mathf.Max(
                    0,
                    damage - shieldBefore
                );

                healthDamage = Mathf.Min(
                    currentHealth,
                    excessDamage
                );

                currentHealth -= healthDamage;
            }
            else
            {
                // El escudo utiliza Shield Armor.
                int effectiveDamage = Mathf.Max(
                    0,
                    damage - currentShieldArmor
                );

                blockedDamage = damage - effectiveDamage;

                shieldDamage = Mathf.Min(
                    currentShield,
                    effectiveDamage
                );

                currentShield -= shieldDamage;

                // Sin Break, el exceso no llega al HP.
            }
        }
        else
        {
            // Break ignora ARMOR.
            int effectiveDamage = hasBreak
                ? damage
                : Mathf.Max(0, damage - currentArmor);

            blockedDamage = damage - effectiveDamage;

            healthDamage = Mathf.Min(
                currentHealth,
                effectiveDamage
            );

            currentHealth -= healthDamage;
        }

        bool shieldDestroyed =
            shieldBefore > 0 && currentShield == 0;

        if (healthDamage > 0 || shieldDamage > 0)
        {
            RefreshDisplay();

            if (troopDisplay != null)
                troopDisplay.PlayHurt();
        }
        if (healthDamage > 0)
        {
            if (healthBefore > 0 && currentHealth <= 0)
            {
                Killer = attacker;
            }

            OnDamaged?.Invoke(this, healthDamage, attacker);

            if (currentHealth <= 0)
            {
                GameManager.Instance?.Resolver?.RequestDeath(this);
            }
        }

        return new DamageResult(
            healthDamage,
            shieldDamage,
            blockedDamage,
            shieldDestroyed
        );
    }



    // =====================================================
    // HEAL
    // =====================================================

    public void Heal(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        currentHealth = Mathf.Min(
            currentHealth + amount,
            maxHealth
        );

        RefreshDisplay();
    }
    // =====================================================
    // CALCULATE MODIFIED VALUE
    // =====================================================
    private int CalculateModifiedValue(
    int currentValue,
    ModifyType modify,
    int amount)
    {
        int result = modify switch
        {
            ModifyType.Increase => currentValue + amount,
            ModifyType.Decrease => currentValue - amount,
            ModifyType.Multiply => currentValue * amount,
            ModifyType.Divide => amount > 0
                ? currentValue / amount
                : currentValue,
            ModifyType.Set => amount,
            _ => currentValue
        };

        return Mathf.Max(0, result);
    }

    // ====================================================
    // MODIFY STATS
    // ====================================================
    [Button]
    public bool ModifyStat(
    EffectType effectType,
    ModifyType modify,
    int amount)
    {
        if (!IsAlive || deathProcessed)
            return false;

        if (modify == ModifyType.None || amount < 0)
            return false;

        if (modify == ModifyType.Divide && amount == 0)
            return false;

        switch (effectType)
        {
            case EffectType.ModifyAttack:

                currentAttack = CalculateModifiedValue(
                    currentAttack, modify, amount);
                break;

            case EffectType.ModifyHealth:

                maxHealth = CalculateModifiedValue(
                    maxHealth, modify, amount);

                currentHealth = CalculateModifiedValue(
                    currentHealth, modify, amount);

                currentHealth = Mathf.Min(
                    currentHealth, maxHealth);
                break;

            case EffectType.ModifyArmor:

                currentArmor = CalculateModifiedValue(
                    currentArmor, modify, amount);
                break;

            case EffectType.ModifyShield:

                maxShield = CalculateModifiedValue(
                    maxShield, modify, amount);

                currentShield = CalculateModifiedValue(
                    currentShield, modify, amount);

                currentShield = Mathf.Min(
                    currentShield, maxShield);

                break;

            case EffectType.ModifyShieldArmor:

                currentShieldArmor = CalculateModifiedValue(
                    currentShieldArmor, modify, amount);
                break;

            case EffectType.ModifyBurn:

                currentBurn = CalculateModifiedValue(
                    currentBurn, modify, amount);
                break;

            case EffectType.ModifyOverstrike:

                currentOverstrike = CalculateModifiedValue(
                    currentOverstrike, modify, amount);
                break;

            default:
                return false;
        }

        RefreshDisplay();

        // Una reducción de HP puede provocar la muerte.
        if (currentHealth <= 0)
        {
            Killer = null;

            GameManager.Instance?.Resolver?.RequestDeath(this);
        }

        return true;
    }
    // =====================================================
    // DEATH
    // =====================================================

    public bool ConfirmDeath()
    {
        if (deathProcessed || CurrentHealth > 0 || HasAttackOpportunity)
            return false;

        deathProcessed = true;

        OnDeath?.Invoke(this);

        if (Killer != null && Killer != this)
        {
            Killer.OnKill?.Invoke(Killer, this);
        }

        return true;
    }

    public void DestroyTroop(TroopInGame attacker = null)
    {
        DefeatImmediately(TroopDeathType.Destroy, attacker);
    }

    public void Execute(TroopInGame attacker = null)
    {
        DefeatImmediately(TroopDeathType.Execute, attacker);
    }

    private void DefeatImmediately(
        TroopDeathType type,
        TroopInGame attacker)
    {
        if (deathProcessed)
            return;

        // Evitar procesar otra derrota especial pendiente.
        if (currentHealth <= 0 &&
            DeathType != TroopDeathType.Normal)
            return;

        DeathType = type;
        Killer = attacker;

        // Ignorar salud, escudos y armadura.
        currentHealth = 0;

        // Cancelar cualquier oportunidad pendiente.
        HasAttackOpportunity = false;

        RefreshDisplay();

        // Solicitar la derrota al BattleResolver.
        GameManager.Instance?.Resolver?.RequestDeath(this);
    }
    [Button("DESTROY")]
    private void TestDestroyTroop()
    {
        DestroyTroop();
    }

    [Button("EXECUTE")]
    private void TestExecuteTroop()
    {
        Execute();
    }
    // =====================================================
    // DISPLAY
    // =====================================================

    [Button]
    private void RefreshDisplay()
    {
        if (troopDisplay == null)
            return;

        troopDisplay.RefreshStats(
        CurrentAttack,
        CurrentHealth,
        MaxHealth);

        troopDisplay.RefreshPassiveIcons(
            CurrentPassives
        );

        troopDisplay.RefreshExtraStats(
            CurrentOverstrike,
            CurrentShield,
            CurrentShieldArmor,
            CurrentArmor
        );
    }

    public bool TransformInto(TroopCardData newData)
    {
        if (!IsAlive ||
            deathProcessed ||
            CardInstance == null ||
            newData == null ||
            newData == CardData)
        {
            return false;
        }

        BattleResolver resolver =
            GameManager.Instance?.Resolver;

        if (resolver == null)
            return false;

        TroopCardInstance previousInstance =
            CardInstance;

        TroopCardInstance newInstance =
            new TroopCardInstance(newData);

        // Conservar las habilidades permanentes.
        newInstance.CopyPermanentAbilitiesFrom(
            previousInstance
        );

        bool previousDeploymentState = deployed;

        // Retirar las habilidades de la forma anterior.
        resolver.AbilityRegistry.UnregisterTroop(this);

        // Aplicar la nueva forma.
        Initialize(newInstance, IsAlly);

        // Transform no cuenta como un despliegue.
        deployed = previousDeploymentState;

        // Registrar las habilidades de la nueva forma.
        resolver.AbilityRegistry.RegisterTroop(this);
        // La nueva forma cuenta como una aparición.
        resolver.NotifyTroopAppearance(this);
        Debug.Log(
            $"TRANSFORM - " +
            $"{previousInstance.CardData.CardName} -> " +
            $"{CardData.CardName}"
        );

        return true;
    }

    #region STATUS MARKS

    // STUN: no acumulable.
    public void ApplyStun()
    {
        if (!IsAlive || deathProcessed || frostLevel > 0)
            return;

        isStunned = true;
    }

    // FROST: acumulable hasta nivel 3.
    public void ApplyFrost(int amount = 1)
    {
        if (!IsAlive || deathProcessed || amount <= 0)
            return;

        // Frost reemplaza al Stun básico.
        isStunned = false;

        frostLevel = Mathf.Clamp(frostLevel + amount, 0, 3);
    }

    // Cancela el siguiente ataque.
    public bool ConsumeStun()
    {
        if (frostLevel > 0)
        {
            frostLevel--;
            return true;
        }

        if (isStunned)
        {
            isStunned = false;
            return true;
        }

        return false;
    }

    // BURN: almacena el daño adicional pendiente.
    public void ApplyBurn(int amount)
    {
        if (!IsAlive || deathProcessed || amount <= 0)
            return;

        burnMark = amount;
    }

    public int ConsumeBurn()
    {
        int amount = burnMark;
        burnMark = 0;
        return amount;
    }

    // POISON: la duración se acumula.
    public void ApplyPoison(int duration)
    {
        if (!IsAlive || deathProcessed || duration <= 0)
            return;

        poisonRemainingPeriods =
            Mathf.Min(10, poisonRemainingPeriods + duration);
    }

    public bool ConsumePoisonPeriod()
    {
        if (poisonRemainingPeriods <= 0)
            return false;

        poisonRemainingPeriods--;
        return true;
    }

    // BLEEDING: marca de un solo uso.
    public void ApplyBleeding()
    {
        if (!IsAlive || deathProcessed)
            return;

        isBleeding = true;
    }

    public bool ConsumeBleeding()
    {
        if (!isBleeding)
            return false;

        isBleeding = false;
        return true;
    }

    #endregion

}
