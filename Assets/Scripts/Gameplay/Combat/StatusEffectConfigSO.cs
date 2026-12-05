using UnityEngine;

[CreateAssetMenu(fileName = "StatusEffectConfig_Alpha", menuName = "DarkMinutes/Status Effect Config")]
public class StatusEffectConfigSO : ScriptableObject
{
    [Header("Burn (Thiêu Đốt)")]
    [Min(0.1f)] public float burnDuration = 3.0f;
    [Min(0.1f)] public float burnTickInterval = 0.5f;
    [Min(0.1f)] public float burnBaseTickDamage = 4f;
    [Min(1)] public int burnMaxStacks = 5;
    public Color burnTint = new Color(1f, 0.58f, 0.32f, 1f);

    [Header("Freeze & Shatter (Đóng Băng & Nổ Vỡ)")]
    [Min(0.1f)] public float freezeDuration = 2.0f;
    [Range(0.1f, 1f)] public float bossFreezeDurationMultiplier = 0.45f;
    [Min(0f)] public float freezeImmunityDuration = 0.5f;
    [Min(0f)] public float eliteBossFreezeImmunityDuration = 2.5f;
    [Range(0.05f, 1f)] public float shatterDamageThresholdRatio = 0.20f;
    [Min(1f)] public float shatterMinThresholdDamage = 15f;
    [Range(0.01f, 1f)] public float shatterMaxHpPercent = 0.20f;
    [Range(0.01f, 0.5f)] public float bossShatterMaxHpPercent = 0.06f;
    [Min(0.5f)] public float shatterAoERadius = 2.2f;
    [Range(0.1f, 1f)] public float shatterAoEDamageMultiplier = 0.50f;
    public Color freezeTint = new Color(0.55f, 0.90f, 1f, 1f);
    public Color shatterTextColor = new Color(0.45f, 0.92f, 1f, 1f);

    [Header("Curse (Lời Nguyền)")]
    [Range(0.5f, 2f)] public float curseDelay = 0.85f;
    [Min(1f)] public float curseBaseDamage = 35f;
    [Min(0f)] public float curseWeaponDamageRatio = 1.5f;
    public Color curseTint = new Color(0.80f, 0.48f, 1f, 1f);
    public Color curseTextColor = new Color(0.85f, 0.42f, 1f, 1f);

    [Header("Lightning Chain (Sét Lan)")]
    [Min(1)] public int chainBaseBounces = 2;
    [Min(1f)] public float chainRadius = 5.5f;
    [Range(0.1f, 2f)] public float chainDamageRatio = 0.70f;
    [Min(0.04f)] public float chainArcDuration = 0.14f;
    public Color chainArcColor = new Color(0.55f, 0.92f, 1f, 1f);
}
