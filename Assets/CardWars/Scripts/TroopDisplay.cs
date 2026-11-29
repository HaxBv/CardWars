
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;

public class TroopDisplay : MonoBehaviour
{
    [Header("COMPONENTS")]
    public SpriteRenderer TroopRenderer;
    public Animator TroopAnimator;

    [Header("OUTLINE")]
    [SerializeField] private Color outlineColor = Color.yellow;
    [SerializeField] private float outlineThickness = 5f;

    private MaterialPropertyBlock outlineBlock;

    private static readonly int OutlineEnabledID =
        Shader.PropertyToID("_OutlineEnabled");

    private static readonly int OutlineColorID =
        Shader.PropertyToID("_OutlineColor");

    private static readonly int OutlineThicknessID =
        Shader.PropertyToID("_OutlineThickness");

    [Header("DATA")]
    public TroopCardData CardData;
    public bool IsAlly;

    [Header("STATS UI")]
    public TextMeshProUGUI AttackText;
    public TextMeshProUGUI HealthText;

    [Header("STAT FEEDBACK COLORS")]

    [SerializeField]
    private Color increasedStatColor =
    new Color32(101, 229, 138, 255);

    [SerializeField]
    private Color decreasedStatColor =
        new Color32(255, 98, 107, 255);

    [SerializeField]
    private Color missingStatColor =
        new Color32(160, 160, 160, 255);

    private Color normalAttackColor;
    private Color normalHealthColor;

    [Header("MAIN ICONS")]
    [SerializeField] private Image attackIcon;
    [SerializeField] private Image healthIcon;

    [Header("ICON DATABASE")]
    [SerializeField] private TroopIconDatabase iconDatabase;

    [Header("EXTRA STATS")]
    [SerializeField] private TroopStatIndicator overstrikeIndicator;
    [SerializeField] private TroopStatIndicator shieldIndicator;
    [SerializeField] private TroopStatIndicator armorIndicator;
    [SerializeField] private TroopStatIndicator burnIndicator;

    [Header("SHIELD SPRITES")]
    [SerializeField] private Sprite normalShieldSprite;
    [SerializeField] private Sprite armoredShieldSprite;

    private bool impactTriggered;
    public bool ImpactTriggered => impactTriggered;

    public bool attackFinished;
    public bool AttackFinished => attackFinished;

    public event Action OnAttackImpact;

    private bool abilityImpactTriggered;
    private bool abilityFinished;

    public bool AbilityImpactTriggered =>
        abilityImpactTriggered;

    public bool AbilityFinished =>
        abilityFinished;

   


    private void Awake()
    {
        if (AttackText != null)
            normalAttackColor = AttackText.color;

        if (HealthText != null)
            normalHealthColor = HealthText.color;
    }


    // =====================================================
    // INITIALIZE
    // =====================================================

    public void Initialize(TroopCardData data, bool isAlly)
    {
        if (data == null)
        {
            Debug.LogWarning("No se asignó TroopCardData.");
            return;
        }

        CardData = data;
        IsAlly = isAlly;

        // SPRITE
        if (TroopRenderer != null)
        {
            TroopRenderer.sprite = data.ImgCharInGame;
            TroopRenderer.flipX = !isAlly;
        }

        // ANIMACIÓN
        if (TroopAnimator != null && data.Anim != null)
        {
            TroopAnimator.runtimeAnimatorController = data.Anim;
        }

        // ESTADÍSTICAS
        RefreshStats(data.Attack, data.Health);

        // Evitar mostrar indicadores de una tropa anterior
        // cuando se reutiliza el prefab desde la pool.
        ClearExtraStats();

        HideOutline();
    }

    private void OnDisable()
    {
        HideOutline();
    }
    // =====================================================
    // STATS
    // =====================================================

    public void RefreshStats(
     int attack,
     int health,
     int maxHealth = -1)
    {
        if (CardData == null)
            return;

        if (AttackText != null)
        {
            AttackText.text = attack.ToString();

            AttackText.color = ResolveStatColor(
                attack,
                CardData.Attack,
                normalAttackColor);
        }

        if (HealthText != null)
        {
            HealthText.text = health.ToString();

            HealthText.color = ResolveStatColor(
                health,
                CardData.Health,
                normalHealthColor,
                maxHealth);
        }
    }
    private Color ResolveStatColor(
    int currentValue,
    int baseValue,
    Color normalColor,
    int maxValue = -1)
    {
        // FALTANTE
        if (maxValue >= 0 &&
            currentValue < maxValue)
        {
            return missingStatColor;
        }

        int comparisonValue = maxValue >= 0
            ? maxValue
            : currentValue;

        // AUMENTO
        if (comparisonValue > baseValue)
            return increasedStatColor;

        // REDUCCIÓN
        if (comparisonValue < baseValue)
            return decreasedStatColor;

        // NORMAL
        return normalColor;
    }
    // =====================================================
    // MAIN ICONS
    // =====================================================

    public void RefreshPassiveIcons(
        IReadOnlyList<AbilityPassive> passives)
    {
        if (iconDatabase == null)
            return;

        SetIcon(
            attackIcon,
            iconDatabase.ResolveIcon(
                passives,
                TroopIconCategory.Offensive
            )
        );

        SetIcon(
            healthIcon,
            iconDatabase.ResolveIcon(
                passives,
                TroopIconCategory.Defensive
            )
        );
    }

    private void SetIcon(Image image, Sprite sprite)
    {
        if (image == null)
            return;

        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    // =====================================================
    // EXTRA STATS
    // =====================================================


public void RefreshExtraStats(
    int overstrike,
    int shield,
    int shieldArmor,
    int armor)
{
    if (overstrikeIndicator != null)
        overstrikeIndicator.SetValue(overstrike);

    if (shieldIndicator != null)
    {
        Sprite shieldSprite = shield <= 0
            ? null
            : shieldArmor > 0
                ? armoredShieldSprite
                : normalShieldSprite;

        shieldIndicator.SetIcon(shieldSprite);
        shieldIndicator.SetValue(shield);
        shieldIndicator.SetSecondaryValue(
            shield > 0 ? shieldArmor : 0
        );
    }

    if (armorIndicator != null)
        armorIndicator.SetValue(armor);
}

    private void ClearExtraStats()
    {
        RefreshExtraStats(0, 0, 0, 0);
    }

    // =====================================================
    // ATTACK ANIMATION
    // =====================================================

 public void PlayAttack()
{
    if (TroopAnimator == null)
        return;

    impactTriggered = false;
    attackFinished = false;

    TroopAnimator.SetTrigger("Attack");
}

    // Animation Event: frame del impacto.
    public void AttackImpact()
    {
        impactTriggered = true;

        OnAttackImpact?.Invoke();
    }

    // Animation Event: final del ataque.
    public void AttackEnd()
    {
        attackFinished = true;
    }

    // Animation Event: frame del impacto de la habilidad especial.
    public void AbilityImpact()
    {
        abilityImpactTriggered = true;
    }

    // Animation Event: final de la habilidad especial.
    public void AbilityEnd()
    {
        abilityFinished = true;
    }

    public void PlayHurt()
    {
        if (TroopAnimator != null)
            TroopAnimator.SetTrigger("Hurt");
    }
    public void PlayOverstrike()
    {
        if (TroopAnimator == null)
            return;

        impactTriggered = false;
        attackFinished = false;

        TroopAnimator.ResetTrigger("Attack");

        bool hasOverstrikeTrigger = false;

        foreach (AnimatorControllerParameter parameter
                 in TroopAnimator.parameters)
        {
            if (parameter.name == "Overstrike" &&
                parameter.type == AnimatorControllerParameterType.Trigger)
            {
                hasOverstrikeTrigger = true;
                break;
            }
        }

        if (hasOverstrikeTrigger)
            TroopAnimator.SetTrigger("Overstrike");
        else
            TroopAnimator.SetTrigger("Attack");
    }
    public void PlayDoubleAttack()
    {
        if (TroopAnimator == null)
            return;

        // Reiniciar los eventos del ataque anterior.
        impactTriggered = false;
        attackFinished = false;

        // Evitar triggers pendientes.
        TroopAnimator.ResetTrigger("Attack");

        bool hasDoubleAttack = false;

        foreach (AnimatorControllerParameter parameter
                 in TroopAnimator.parameters)
        {
            if (parameter.name == "DoubleAttack" &&
                parameter.type == AnimatorControllerParameterType.Trigger)
            {
                hasDoubleAttack = true;
                break;
            }
        }

        if (hasDoubleAttack)
        {
            TroopAnimator.SetTrigger("DoubleAttack");
        }
        else
        {
            TroopAnimator.SetTrigger("Attack");
        }
    }
    // =====================================================
    // OUTLINE
    // =====================================================

    [Button("Show Outline")]
    public void ShowOutline()
    {
        SetOutline(true);
    }

    [Button("Hide Outline")]
    public void HideOutline()
    {
        SetOutline(false);
    }

    private void SetOutline(bool enabled)
    {
        if (TroopRenderer == null)
            return;

        outlineBlock ??= new MaterialPropertyBlock();

        TroopRenderer.GetPropertyBlock(outlineBlock);

        outlineBlock.SetFloat(
            OutlineEnabledID, enabled ? 1f : 0f);

        outlineBlock.SetColor(
            OutlineColorID, outlineColor);

        outlineBlock.SetFloat(
            OutlineThicknessID, outlineThickness);

        TroopRenderer.SetPropertyBlock(outlineBlock);
    }

    public bool HasAnimationTrigger(string triggerName)
    {
        if (TroopAnimator == null ||
            !TroopAnimator.isActiveAndEnabled ||
            TroopAnimator.runtimeAnimatorController == null)
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter
                 in TroopAnimator.parameters)
        {
            if (parameter.name == triggerName &&
                parameter.type ==
                AnimatorControllerParameterType.Trigger)
            {
                return true;
            }
        }

        return false;
    }
    private bool TryPlayAnimation(string triggerName)
    {
        if (!HasAnimationTrigger(triggerName))
            return false;

        abilityImpactTriggered = false;
        abilityFinished = false;

        TroopAnimator.ResetTrigger(triggerName);
        TroopAnimator.SetTrigger(triggerName);

        return true;
    }

    public bool PlaySpecialAbility()
    {
        return TryPlayAnimation("SpecialAbility");
    }

    public bool PlayDestroyNear()
    {
        return TryPlayAnimation("DestroyNear");
    }

    public bool PlayDestroyFar()
    {
        return TryPlayAnimation("DestroyFar");
    }

}
