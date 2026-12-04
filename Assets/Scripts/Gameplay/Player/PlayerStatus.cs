using UnityEngine;
using System;
using System.Collections;

public class PlayerStatus : MonoBehaviour
{
    [Header("Máu (Hệ thống 3 Trái Tim / HP)")]
    public int maxHealth = 3;
    public float currentHealth = 3f;
    [SerializeField] private float invincibilityDuration = 1.0f;

    [Header("Năng lượng & Tốc độ")]
    public int maxEnergy = 100;
    public int currentEnergy;
    public float speed = 3.8f;

    [Header("Kinh nghiệm & Cấp độ")]
    public int currentExperience = 0;
    public int experienceToNextLevel = 100;
    public int currentLevel = 1;

    [Header("Trạng thái")]
    public bool isDead = false;

    private bool isHitInvincible = false;
    private bool isDashInvincible = false;

    // Chỉ số bổ trợ từ Upgrade (Thành viên 2 gọi vào)
    private float moveSpeedBonusPercent = 0f;
    private float healthRegenPerSecond = 0f;
    private float regenTimer = 0f;
    private PlayerStatsContainer statsContainer;

    public bool IsInvincible
    {
        get => isHitInvincible || isDashInvincible;
        set => isDashInvincible = value;
    }

    public float EffectiveSpeed => (statsContainer != null ? statsContainer.GetValue(StatType.MoveSpeed) : speed) * (1f + moveSpeedBonusPercent);

    // Events kết nối với UI (Thành viên 3) và GameManager (Thành viên 2)
    public event Action<float, float> OnHealthChanged;
    public event Action<int, int> OnExperienceChanged;
    public event Action<int> OnLevelUp;
    public event Action OnPlayerDied;
    public event Action OnDied; // Giữ tương thích ngược cho Audio, HUD, GameOver UI

    private void Awake()
    {
        statsContainer = GetComponent<PlayerStatsContainer>();
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        currentLevel = Mathf.Max(1, currentLevel);
        experienceToNextLevel = Mathf.Max(1, experienceToNextLevel);
    }

    private void Update()
    {
        if (isDead) return;

        // Hồi máu theo giây từ Upgrade nếu có
        if (healthRegenPerSecond > 0f && currentHealth < maxHealth)
        {
            regenTimer += Time.deltaTime;
            if (regenTimer >= 1f)
            {
                regenTimer = 0f;
                Heal(healthRegenPerSecond);
            }
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead || IsInvincible || damage <= 0) return;

        int heartsLost = 1;
        currentHealth -= heartsLost;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        CombatEventBus.RaiseTakeDamage(new PlayerDamageEventContext(gameObject, null, heartsLost, currentHealth, maxHealth));

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            TriggerInvincibility(invincibilityDuration);
        }
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;
        float beforeHealth = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        float actualHealed = currentHealth - beforeHealth;
        if (actualHealed > 0f)
        {
            CombatEventBus.RaiseHeal(new PlayerHealEventContext(gameObject, actualHealed, currentHealth, maxHealth));
        }
    }

    public void SyncMaxHealthFromStat(int newMaxHp, bool healIncrease = true)
    {
        int clampedMax = Mathf.Max(1, newMaxHp);
        int delta = clampedMax - maxHealth;
        if (delta == 0) return;

        maxHealth = clampedMax;
        if (healIncrease && delta > 0)
        {
            currentHealth = Mathf.Min(maxHealth, currentHealth + delta);
        }
        else
        {
            currentHealth = Mathf.Min(currentHealth, maxHealth);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void GainExperience(int amount)
    {
        if (isDead || amount <= 0) return;
        currentExperience += amount;
        OnExperienceChanged?.Invoke(currentExperience, experienceToNextLevel);

        while (currentExperience >= experienceToNextLevel)
        {
            LevelUp();
        }
    }

    private void LevelUp()
    {
        currentExperience -= experienceToNextLevel;
        currentLevel++;
        experienceToNextLevel = Mathf.RoundToInt(experienceToNextLevel * 1.35f);

        OnLevelUp?.Invoke(currentLevel);
        OnExperienceChanged?.Invoke(currentExperience, experienceToNextLevel);
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        OnPlayerDied?.Invoke();
        OnDied?.Invoke();
    }

    public void TriggerInvincibility(float duration)
    {
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(HitInvincibilityRoutine(duration));
        }
    }

    private IEnumerator HitInvincibilityRoutine(float duration)
    {
        isHitInvincible = true;
        SpriteRenderer sr = GetComponent<SpriteRenderer>();

        float elapsed = 0f;
        float blinkRate = 0.1f;

        while (elapsed < duration)
        {
            if (sr != null) sr.enabled = !sr.enabled;
            yield return new WaitForSeconds(blinkRate);
            elapsed += blinkRate;
        }

        if (sr != null) sr.enabled = true;
        isHitInvincible = false;
    }

    // ==========================================
    // CÁC HÀM NHẬN BUFF TỪ UPGRADE (THÀNH VIÊN 2)
    // ==========================================
    public void ApplyStatUpgrade(float speedBonusPercent, int maxHpBonus, float regenRate)
    {
        moveSpeedBonusPercent += speedBonusPercent;
        if (maxHpBonus > 0)
        {
            maxHealth += maxHpBonus;
            currentHealth += maxHpBonus;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }
        healthRegenPerSecond += regenRate;
    }
}
