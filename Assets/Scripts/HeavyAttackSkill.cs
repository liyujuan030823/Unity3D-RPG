using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Invector.vCharacterController;
using Invector.vMelee;

/// <summary>
/// 重击技能强化：给 Invector 的强攻击（数字1键 strongAttackInput）加冷却、冷却UI、
/// 挥砍/命中特效音效、以及更大更红的伤害飘字。不修改 Invector 源码。
/// </summary>
public class HeavyAttackSkill : MonoBehaviour
{
    [Header("冷却")]
    public float cooldownTime = 3f;            // 冷却时间（秒）

    [Header("伤害")]
    public float damageMultiplier = 2f;        // 有武器时重击实际伤害倍率
    public float fistDamageMultiplier = 1.3f;  // 空手时重击伤害倍率（比空手普通攻击高30%）

    [Header("UI引用")]
    public Image cooldownMask;                 // HeavyAttackSkillUI/CooldownMask
    public Text cooldownText;                  // HeavyAttackSkillUI/CooldownText

    [Header("特效（可选，留空不报错）")]
    public GameObject slashEffectPrefab;       // 挥砍特效
    public GameObject hitEffectPrefab;         // 命中特效
    public Transform weaponMount;              // 武器挂点（留空自动找 vMeleeManager.rightWeapon）

    [Header("音效（可选，留空不报错）")]
    public AudioClip slashSound;               // 挥砍音效
    public AudioClip hitSound;                 // 命中音效
    public AudioSource audioSource;            // 留空自动获取/添加

    [Header("挥砍拖尾")]
    public bool enableSlashTrail = true;       // 是否自动创建蓝色拖尾
    public float trailTime = 0.3f;             // 拖尾存活时间
    public float trailStartWidth = 0.4f;       // 起始宽度
    public float trailEndWidth = 0f;           // 结束宽度（收尾到0）
    public Color trailColor = new Color(0.2f, 0.5f, 1.0f); // 默认蓝色

    private vMeleeCombatInput combatInput;
    private vMeleeManager meleeManager;

    private float cooldownTimer;
    private bool isHeavyAttack;                // 当前攻击是否为重击（用于命中区分）
    private bool _blockStrongNextFrame;        // 下一帧再禁用强攻击输入，避免吞掉触发那一下
    private GenericInput originalStrongInput;
    private GenericInput disabledStrongInput;
    // 被临时提升伤害的攻击对象（有武器=武器，空手=身体部位 attackObject）及其原始伤害
    private readonly List<vMeleeAttackObject> _boostedAttackObjects = new List<vMeleeAttackObject>();
    private readonly List<int> _boostedOriginalDamage = new List<int>();
    private bool damageBoosted = false;        // 当前是否处于"伤害已临时提升"状态
    private TrailRenderer weaponTrail;         // 武器上的拖尾
    private Material _trailMaterial;           // 运行时创建的拖尾材质（OnDestroy 清理）
    private Coroutine _trailCoroutine;         // 拖尾自动关闭协程

    private bool isCooling { get { return cooldownTimer > 0f; } }

    private void Start()
    {
        combatInput = GetComponent<vMeleeCombatInput>();
        meleeManager = GetComponent<vMeleeManager>();

        if (combatInput != null && combatInput.strongAttackInput != null)
        {
            originalStrongInput = combatInput.strongAttackInput;
            // "None" 键永远不被按下，用它代替即可在冷却期间禁用重击输入
            disabledStrongInput = new GenericInput("None", false, "None", false, "None", false);
        }

        // 武器挂点：留空自动从右手武器获取
        if (weaponMount == null && meleeManager != null && meleeManager.rightWeapon != null)
        {
            weaponMount = meleeManager.rightWeapon.transform;
        }
        SetupTrailRenderer();

        if (audioSource == null) { audioSource = GetComponent<AudioSource>(); }
        if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); }

        // 监听命中（区分普通攻击与重击）
        if (meleeManager != null)
        {
            meleeManager.onDamageHit.AddListener(OnAttackHit);
        }

        // 初始化冷却 UI
        if (cooldownMask != null) { cooldownMask.fillAmount = 0f; }
        if (cooldownText != null) { cooldownText.text = ""; }
    }

    private void OnDestroy()
    {
        RestoreDamage(); // 防止冷却/重击中被销毁导致伤害没恢复

        // 清理拖尾协程与运行时材质，防止内存泄漏
        if (_trailCoroutine != null) { StopCoroutine(_trailCoroutine); }
        if (_trailMaterial != null) { Destroy(_trailMaterial); }

        if (meleeManager != null)
        {
            meleeManager.onDamageHit.RemoveListener(OnAttackHit);
        }
        // 若在冷却中被销毁，恢复强攻击输入
        if (combatInput != null && originalStrongInput != null)
        {
            combatInput.strongAttackInput = originalStrongInput;
        }
    }

    private void Update()
    {
        // 动态检测武器变化：捡到武器后自动更新挂点（不要在 Start 里只取一次）
        if (weaponMount == null && meleeManager != null && meleeManager.rightWeapon != null)
        {
            weaponMount = meleeManager.rightWeapon.transform;
        }
        // 拖尾同样兜底：武器后期才出现时再补创建
        if (weaponTrail == null && enableSlashTrail)
        {
            SetupTrailRenderer();
        }

        // 若上一帧检测到重击，从本帧起禁用强攻击输入（Invector 触发那一下已在本帧之前完成）
        if (_blockStrongNextFrame)
        {
            if (combatInput != null && disabledStrongInput != null)
            {
                combatInput.strongAttackInput = disabledStrongInput;
            }
            _blockStrongNextFrame = false;
        }

        // 冷却计时
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f)
            {
                cooldownTimer = 0f;
                isHeavyAttack = false;
                // 冷却结束恢复强攻击输入
                if (combatInput != null && originalStrongInput != null)
                {
                    combatInput.strongAttackInput = originalStrongInput;
                }
            }
            UpdateCooldownUI();
        }

        // 检测重击按下（非冷却时）：开始冷却，并播放挥砍特效/音效
        if (!isCooling && combatInput != null && combatInput.strongAttackInput != null &&
            combatInput.strongAttackInput.GetButtonDown())
        {
            BeginHeavyAttack();
        }
    }

    private void BeginHeavyAttack()
    {
        isHeavyAttack = true;
        bool armed = meleeManager != null && meleeManager.rightWeapon != null;
        cooldownTimer = cooldownTime;
        _blockStrongNextFrame = true; // 下一帧禁用强攻击输入，不吞掉当前这次触发

        // 提升伤害：有武器 ×damageMultiplier(2)，空手 ×fistDamageMultiplier(1.3)
        // 都在"命中前"把 Invector 将要应用的伤害对象翻倍，使其在**一次** TakeDamage 里打出总伤害，
        // 敌人血条只会出现一个数字（不会像方案A那样弹两次）。
        if (meleeManager != null)
        {
            float multiplier = armed ? damageMultiplier : fistDamageMultiplier;
            ApplyDamageBoost(multiplier);
            if (damageBoosted)
            {
                StartCoroutine(RestoreDamageAfterDelay(1.5f)); // 超时兜底恢复
            }
        }

        // 只有有武器时才有蓝色拖尾（空手没武器可拖）
        if (armed) { EnableTrail(); }

        PlaySlashEffect();
        PlaySlashSound();
        UpdateCooldownUI();
    }

    // 命中回调：若当前为重击，播放命中特效/音效，并立即恢复伤害
    private void OnAttackHit(vHitInfo hitInfo)
    {
        if (!isHeavyAttack) { return; }

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, hitInfo.hitPoint, Quaternion.identity);
        }
        PlayHitSound();

        // 命中后立即恢复伤害（有武器恢复武器伤害，空手恢复 attackObject 伤害）——此时 Invector 已打过一次 ×倍率
        RestoreDamage();

        isHeavyAttack = false;
    }

    private IEnumerator RestoreDamageAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        RestoreDamage();
    }

    private void RestoreDamage()
    {
        if (!damageBoosted) { return; }
        for (int i = 0; i < _boostedAttackObjects.Count && i < _boostedOriginalDamage.Count; i++)
        {
            vMeleeAttackObject ao = _boostedAttackObjects[i];
            if (ao != null && ao.damage != null)
            {
                ao.damage.damageValue = _boostedOriginalDamage[i];
            }
        }
        _boostedAttackObjects.Clear();
        _boostedOriginalDamage.Clear();
        damageBoosted = false;
    }

    /// <summary>
    /// 命中前提升伤害对象：
    /// - 有武器：提升 meleeManager.rightWeapon.damage（Invector 用武器 vDamage 打伤害）
    /// - 空手：提升所有身体部位 attackObject 的伤害（Invector 徒手伤害来源 = defaultDamage → attackObject）
    /// 记录原始值以便命中后/超时恢复。
    /// </summary>
    private void ApplyDamageBoost(float multiplier)
    {
        if (damageBoosted) { return; }
        if (meleeManager == null) { return; }

        if (meleeManager.rightWeapon != null && meleeManager.rightWeapon.damage != null)
        {
            // 有武器：提升武器自身造成的伤害
            _boostedAttackObjects.Add(meleeManager.rightWeapon);
            _boostedOriginalDamage.Add(meleeManager.rightWeapon.damage.damageValue);
            meleeManager.rightWeapon.damage.damageValue = Mathf.RoundToInt(meleeManager.rightWeapon.damage.damageValue * multiplier);
            damageBoosted = true;
        }
        else
        {
            // 空手：所有身体部位 attackObject 都提升（哪个命中都会是 ×倍率）
            for (int i = 0; i < meleeManager.Members.Count; i++)
            {
                vBodyMember member = meleeManager.Members[i];
                vMeleeAttackObject ao = member != null ? member.attackObject : null;
                if (ao == null || ao.damage == null) { continue; }
                _boostedAttackObjects.Add(ao);
                _boostedOriginalDamage.Add(ao.damage.damageValue);
                ao.damage.damageValue = Mathf.RoundToInt(ao.damage.damageValue * multiplier);
            }
            if (_boostedAttackObjects.Count > 0) { damageBoosted = true; }
        }
    }

    private void PlaySlashEffect()
    {
        if (slashEffectPrefab == null) { return; }

        // 动态获取武器挂点（每次都取，不要只依赖 Start 里缓存的）
        Transform mount = weaponMount;
        if (mount == null && meleeManager != null && meleeManager.rightWeapon != null)
        {
            mount = meleeManager.rightWeapon.transform;
            weaponMount = mount; // 缓存下来，下次直接用
        }

        Vector3 pos;
        Quaternion rot;
        if (mount != null)
        {
            pos = mount.position;
            rot = mount.rotation;
        }
        else
        {
            // 没有武器时的备用位置：玩家前方 1 米 + 高度一半
            pos = transform.position + transform.forward * 1f + Vector3.up * 0.8f;
            rot = transform.rotation;
        }

        Debug.Log("HeavyAttackSkill: 生成挥砍特效，位置=" + pos + "，mount=" +
            (mount != null ? mount.name : "null(备用位置)"));
        Instantiate(slashEffectPrefab, pos, rot);
    }

    /// <summary>
    /// 自动为右手武器创建蓝色拖尾（Trail Renderer）。已存在则不重复添加；武器为空跳过。
    /// </summary>
    private void SetupTrailRenderer()
    {
        if (!enableSlashTrail || meleeManager == null || meleeManager.rightWeapon == null) { return; }

        GameObject weaponGo = meleeManager.rightWeapon.gameObject;
        weaponTrail = weaponGo.GetComponent<TrailRenderer>();
        if (weaponTrail == null)
        {
            weaponTrail = weaponGo.AddComponent<TrailRenderer>();
            Debug.Log("HeavyAttackSkill: 已为武器 " + weaponGo.name + " 自动添加 TrailRenderer");
        }

        // 参数
        weaponTrail.time = trailTime;
        weaponTrail.startWidth = trailStartWidth;
        weaponTrail.endWidth = trailEndWidth;
        weaponTrail.minVertexDistance = 0.01f;
        weaponTrail.emitting = false; // 默认关闭，只有重击时开启
        weaponTrail.colorGradient = CreateTrailGradient(trailColor);

        // 材质：Particles/Standard Unlit（找不到则用 Unlit/Color），颜色设为蓝色
        if (_trailMaterial == null)
        {
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) { shader = Shader.Find("Unlit/Color"); }
            if (shader != null)
            {
                _trailMaterial = new Material(shader);
                _trailMaterial.color = trailColor;
                weaponTrail.sharedMaterial = _trailMaterial;
            }
        }
    }

    private Gradient CreateTrailGradient(Color color)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        return g;
    }

    /// <summary>重击时开启拖尾，持续 0.6 秒后自动关闭。</summary>
    private void EnableTrail()
    {
        if (!enableSlashTrail || weaponTrail == null) { return; }

        // 暂固定 0.6 秒（若场景里组件此前把旧字段序列化成 0.3，读字段会被旧值覆盖，
        // 所以这里直接用固定值，保证一致）
        float duration = 0.6f;
        Debug.Log("HeavyAttackSkill: 重击拖尾持续时间：" + duration + " 秒");

        weaponTrail.emitting = true;
        if (_trailCoroutine != null) { StopCoroutine(_trailCoroutine); }
        _trailCoroutine = StartCoroutine(DisableTrailAfterDelay(duration));
    }

    private IEnumerator DisableTrailAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (weaponTrail != null)
        {
            weaponTrail.emitting = false;
        }
    }

    private void PlaySlashSound()
    {
        if (audioSource != null && slashSound != null)
        {
            audioSource.PlayOneShot(slashSound);
        }
    }

    private void PlayHitSound()
    {
        if (audioSource != null && hitSound != null)
        {
            audioSource.PlayOneShot(hitSound);
        }
    }

    private void UpdateCooldownUI()
    {
        float ratio = cooldownTime > 0f ? Mathf.Clamp01(cooldownTimer / cooldownTime) : 0f;
        if (cooldownMask != null)
        {
            cooldownMask.fillAmount = ratio; // 冷却中从 1 降到 0
        }
        if (cooldownText != null)
        {
            cooldownText.text = cooldownTimer > 0f ? cooldownTimer.ToString("0.0") : "";
        }
    }
}
