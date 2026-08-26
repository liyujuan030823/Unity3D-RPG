using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Invector.vCharacterController;
using Invector.vCharacterController.AI;
using Invector.vMelee;

/// <summary>
/// 敌人状态
/// </summary>
public enum EnemyState { Alive, Dead, Corpse, Respawning }

/// <summary>
/// 敌人重生控制：死亡 → 尸体残留（corpseDuration 秒后隐藏模型）→ respawnDelay 秒后在初始生成点重生。
/// Boss（canRespawn=false）死亡后尸体消失且不再重生。
/// 与 GameTask 击杀计数互不冲突：各自监听 onDead，重生时调用 GameTask.ResetKilledEnemy 清除计数记录。
/// </summary>
public class EnemyRespawn : MonoBehaviour
{
    [Tooltip("尸体残留时间（秒），到点后隐藏模型")]
    public float corpseDuration = 20f;
    [Tooltip("死亡到重生总时间（秒）")]
    public float respawnDelay = 30f;
    [Tooltip("是否允许重生（Boss 设为 false）")]
    public bool canRespawn = true;

    private EnemyState currentState = EnemyState.Alive;
    private float deathTime;
    private Vector3 spawnPosition;   // 初始生成点
    private Quaternion spawnRotation;
    private v_AIController aiController;
    private NavMeshAgent agent;
    private Collider[] colliders;
    private Renderer[] renderers;
    private v_SpriteHealth healthBar; // 头顶血条不是 Renderer，需要单独隐藏
    private Canvas healthCanvas;      // 血条整体所在的 Canvas（EnemyCanvas），整组隐藏/显示
    private Animator animator;
    private int maxHealth;           // 初始最大血量，用于重生重置

    private void Start()
    {
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;

        aiController = GetComponent<v_AIController>();
        if (aiController == null)
        {
            Debug.LogWarning("EnemyRespawn: " + name + " 未找到 v_AIController，组件停用（请把本组件挂在 v_AIController 同一物体上）");
            enabled = false;
            return;
        }

        agent = GetComponent<NavMeshAgent>();
        colliders = GetComponentsInChildren<Collider>(true);
        renderers = GetComponentsInChildren<Renderer>(true);
        healthBar = GetComponentInChildren<v_SpriteHealth>(true);
        // 血条 UI 整体在 EnemyCanvas 下（含 Background/subhealth/主条），整组开关最可靠
        Canvas[] canvases = GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] == null) { continue; }
            if (canvases[i].name.Contains("Health") || canvases[i].name.Contains("Enemy") || canvases[i].name.Contains("Bar"))
            {
                healthCanvas = canvases[i];
                break;
            }
        }
        if (healthCanvas == null && canvases.Length > 0) { healthCanvas = canvases[0]; }
        animator = GetComponentInChildren<Animator>();
        maxHealth = aiController.maxHealth; // vHealthController.maxHealth（public int）

        // 关闭 Invector 的"死亡动画播完后销毁组件"（vCharacter.removeComponentsAfterDie）：
        // 该值为 true 时，死亡动画播完且身体贴近地面（groundDistance<=0.15）会调用 RemoveComponents()，
        // 把包括 EnemyRespawn 在内的所有 MonoBehaviour 全部销毁，重生逻辑随之失效。
        // 之前尸体沉地时反而"能重生"，正是因为尸体离地高度大于 0.15 让 RemoveComponents 永不触发。
        aiController.removeComponentsAfterDie = false;

        // 幂等监听：GameTask.Start 也会统一接管 onDead 并重新接线，这里先移除再添加避免重复
        aiController.onDead.RemoveListener(OnInvectorDeath);
        aiController.onDead.AddListener(OnInvectorDeath);

        currentState = EnemyState.Alive;
    }

    private void Update()
    {
        switch (currentState)
        {
            case EnemyState.Alive:
                break;
            case EnemyState.Dead:
                // 死亡动画由 Invector 播放（isDead 动画参数），下一帧进入尸体状态
                currentState = EnemyState.Corpse;
                break;
            case EnemyState.Corpse:
                if (Time.time - deathTime >= corpseDuration)
                {
                    HideCorpse();
                    currentState = EnemyState.Respawning;
                }
                break;
            case EnemyState.Respawning:
                // Boss（canRespawn=false）到点后保持隐藏，不重生
                if (canRespawn && Time.time - deathTime >= respawnDelay)
                {
                    Respawn();
                }
                break;
        }
    }

    /// <summary>
    /// Invector onDead 事件回调（GameTask 统一接线时也调用本方法）
    /// </summary>
    public void OnInvectorDeath(GameObject go)
    {
        // 只处理本敌人的死亡（onDead 传的 go 就是 v_AIController 所在物体）
        if (go == null || aiController == null || go.transform != aiController.transform) { return; }
        OnDeath();
    }

    /// <summary>
    /// 死亡处理：禁用 Agent 与所有碰撞，尸体留在原地（不销毁、不隐藏）
    /// </summary>
    public void OnDeath()
    {
        if (currentState != EnemyState.Alive) { return; } // 防重复触发
        currentState = EnemyState.Dead;
        deathTime = Time.time;

        // 头顶血条：死亡时禁用 v_SpriteHealth 并隐藏血条。
        // 关键：v_SpriteHealth 在 healthBar 引用为空时，Update 会在死亡后把自己 Destroy，
        // 导致重生后没有任何血条。禁用组件可阻止这个自毁（重生时再启用并重置）。
        SetHealthBarVisible(false);
        if (healthBar != null) { healthBar.enabled = false; }

        // 关闭敌人自带攻击 hitbox：死亡时若正处攻击动画中，动画事件中断会让 hitbox 残留开启，
        // 尸体被玩家武器命中时也会重复触发命中音效。
        DisableMeleeHitBoxes();


        // 注意：不直接禁用 aiController —— Invector 的状态协程（StateRoutine/FindTarget/
        // DestinationBehaviour）只在 Start() 启动一次，禁用组件再启用不会重启，复活后 AI 会"植物人"。
        // 保持组件启用：AI 自身状态协程在 currentHealth<=0 时会自行等待，
        // 复活恢复血量后自然恢复巡逻/追击，死亡动画（isDead）也能继续播放。
        //
        // 同时不再禁用 NavMeshAgent / Collider：
        // 之前禁用所有 Collider 导致非 kinematic 刚体失去地面支撑，死亡动画播完后尸体被重力拉入地底。
        // 恢复 Invector 原生表现，尸体靠胶囊碰撞体支撑躺在原地。
        // 尸体本身已经"不可被攻击/锁定"：v_AIMotor.TakeDamage 在 currentHealth<=0 时直接 return，
        // LockOnSystem.IsTargetAlive 按 currentHealth<=0 判定死亡并自动解除锁定，无需禁用碰撞体。

    }

    private void HideCorpse()
    {
        foreach (Renderer r in renderers)
        {
            if (r != null) { r.enabled = false; }
        }
        SetHealthBarVisible(false); // 头顶血条是 Canvas UI，不是 Renderer，需单独隐藏
    }

    private void Respawn()
    {
        // 1) 归位到初始生成点
        transform.position = spawnPosition;
        transform.rotation = spawnRotation;

        // 2) 重置 NavMeshAgent（Warp 传送到生成点，需在 agent 启用后调用）
        if (agent != null)
        {
            agent.enabled = true;
            agent.ResetPath();
            agent.isStopped = false;
            if (!agent.Warp(spawnPosition))
            {
                Debug.LogWarning("EnemyRespawn: " + name + " Warp 到生成点失败（位置可能不在 NavMesh 上）");
            }
        }

        // 3) 重置血量：vHealthController.currentHealth 的 setter 是 protected，外部不能直接赋值。
        //    兼容写法：先用公开的 isDead=false 清死亡标记，再用 ChangeHealth(差值) 回满血。
        //    用差值可以覆盖溢伤死亡时 currentHealth 为负数的情况，ChangeHealth 内部会 Clamp 到 maxHealth。
        aiController.isDead = false;
        aiController.ChangeHealth(maxHealth - (int)aiController.currentHealth);

        // 4) 重置 Animator（清掉死亡/受击状态，回到默认 Idle）
        if (animator != null)
        {
            animator.enabled = true;
            animator.Rebind();
            animator.Update(0f);
        }

        // 5) 重新启用渲染、头顶血条、碰撞
        foreach (Renderer r in renderers)
        {
            if (r != null) { r.enabled = true; }
        }
        if (healthBar != null) { healthBar.enabled = true; }
        ResetHealthBarToFull(); // 激活血条并把滑条重置回满血

        // 重置敌人自带攻击 hitbox：敌人死亡时若正处攻击中，动画事件中断可能让 hitbox 碰撞体残留开启，
        // 玩家武器同一刀会同时命中根胶囊体和残留 hitbox → 受击音效/伤害各触发两次。
        DisableMeleeHitBoxes();

        foreach (Collider col in colliders)
        {
            if (col != null) { col.enabled = true; }
        }

        // 6) 清除仇恨/目标，回到待机（AI 会自动重新索敌/巡逻）
        ClearAggro();

        currentState = EnemyState.Alive;

        // 7) 通知 GameTask 清除该敌人的击杀记录，保证重生后再次死亡能计数
        if (GameTask.Instance != null)
        {
            GameTask.Instance.ResetKilledEnemy(gameObject);
        }

    }

    /// <summary>
    /// 关闭敌人自带的攻击 hitbox 碰撞体（vHitBox）。
    /// vMeleeAttackObject.OnHit 的去重按"hitBox + 碰撞体所属 GameObject"做，
    /// 根胶囊体和子级 hitbox 属于不同 GameObject，同一刀同时命中两者会触发两次
    /// onDamageHit（受击音效）和两次伤害。正常时 hitbox 只在敌人攻击时开启，
    /// 但死亡会中断攻击动画、导致 hitbox 残留开启，因此重生时必须复位。
    /// </summary>
    private void DisableMeleeHitBoxes()
    {
        try
        {
            vMeleeAttackObject[] attackObjects = GetComponentsInChildren<vMeleeAttackObject>(true);
            for (int i = 0; i < attackObjects.Length; i++)
            {
                if (attackObjects[i] != null) { attackObjects[i].SetActiveDamage(false); }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EnemyRespawn: 重置攻击 hitbox 失败（不影响重生）" + e.Message);
        }
    }

    /// <summary>
    /// 设置血条 GameObject 显隐。v_SpriteHealth.healthBar 是 protected，用反射访问；
    /// 不直接禁用 v_SpriteHealth 组件，避免中断其 DamageDelay 协程导致 inDelay 状态卡死。
    /// </summary>
    private void SetHealthBarVisible(bool visible)
    {
        // 优先整组开关血条 Canvas：主条 healthBar、延迟条 subhealth、Background 全部一起隐藏，
        // 避免只隐藏主滑条导致"血条背景/残留条还挂在尸体上"。
        if (healthCanvas != null)
        {
            healthCanvas.gameObject.SetActive(visible);
        }

        if (healthBar == null) { return; }
        try
        {
            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

            // 方式1：v_SpriteHealth.healthBar 指定的血条 GameObject
            System.Reflection.FieldInfo barField = typeof(v_SpriteHealth).GetField("healthBar", flags);
            if (barField != null)
            {
                GameObject barGo = barField.GetValue(healthBar) as GameObject;
                if (barGo != null) { barGo.SetActive(visible); }
            }

            // 方式2：healthBar 引用为空时（"精灵模式"），一直显示的血条其实是 _healthSlider，
            // 也要一起开关，否则死亡后血条会残留在尸体上。
            System.Reflection.FieldInfo sliderField = typeof(v_SpriteHealth).GetField("_healthSlider", flags);
            if (sliderField != null)
            {
                Slider slider = sliderField.GetValue(healthBar) as Slider;
                if (slider != null && slider.gameObject != null) { slider.gameObject.SetActive(visible); }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EnemyRespawn: 设置血条显隐失败（不影响重生）" + e.Message);
        }
    }

    /// <summary>
    /// 重生后把血条重置为满血并显示。v_SpriteHealth 的 healthBar/_healthSlider/_damageDelay
    /// 等字段都是 protected，用反射重置；否则滑条值停留在死亡时的 0、血条保持隐藏，
    /// 就会出现"有的敌人重生后有血条、有的没有"（取决于死亡前血条是否还亮着）。
    /// </summary>
    private void ResetHealthBarToFull()
    {
        // 先把血条 Canvas 整组显示出来
        if (healthCanvas != null)
        {
            healthCanvas.gameObject.SetActive(true);
        }

        if (healthBar == null) { return; }
        try
        {
            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            System.Reflection.FieldInfo sliderField = typeof(v_SpriteHealth).GetField("_healthSlider", flags);
            System.Reflection.FieldInfo delayField = typeof(v_SpriteHealth).GetField("_damageDelay", flags);
            System.Reflection.FieldInfo barField = typeof(v_SpriteHealth).GetField("healthBar", flags);
            System.Reflection.FieldInfo counterField = typeof(v_SpriteHealth).GetField("_damageCounter", flags);
            System.Reflection.FieldInfo inDelayField = typeof(v_SpriteHealth).GetField("inDelay", flags);
            System.Reflection.FieldInfo damageField = typeof(v_SpriteHealth).GetField("damage", flags);

            if (sliderField != null)
            {
                Slider slider = sliderField.GetValue(healthBar) as Slider;
                if (slider != null)
                {
                    slider.maxValue = maxHealth;
                    slider.value = maxHealth;
                    if (slider.gameObject != null) { slider.gameObject.SetActive(true); }
                }
            }
            if (delayField != null)
            {
                Slider delay = delayField.GetValue(healthBar) as Slider;
                if (delay != null) { delay.maxValue = maxHealth; delay.value = maxHealth; }
            }
            if (counterField != null)
            {
                Text counter = counterField.GetValue(healthBar) as Text;
                if (counter != null) { counter.text = string.Empty; }
            }
            // 防御性重置：避免异常中断的协程把状态卡住
            if (inDelayField != null) { inDelayField.SetValue(healthBar, false); }
            if (damageField != null) { damageField.SetValue(healthBar, 0f); }
            if (barField != null)
            {
                GameObject barGo = barField.GetValue(healthBar) as GameObject;
                if (barGo != null) { barGo.SetActive(true); }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EnemyRespawn: 重置血条失败（不影响重生）" + e.Message);
        }
    }

    /// <summary>
    /// 清除仇恨/目标。
    /// v_AIMotor.target 是 protected 字段，外部无法直接访问，用反射沿继承链查找并置空（失败不影响重生）。
    /// currentState 是 public 字段，可直接切回 Idle。
    /// </summary>
    private void ClearAggro()
    {
        if (aiController == null) { return; }

        try
        {
            aiController.currentState = v_AIMotor.AIStates.Idle;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EnemyRespawn: 重置 AI 状态失败（不影响重生）" + e.Message);
        }

        try
        {
            System.Reflection.FieldInfo field = null;
            System.Type type = aiController.GetType();
            while (type != null && field == null)
            {
                field = type.GetField("target",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Public);
                type = type.BaseType;
            }
            if (field != null) { field.SetValue(aiController, null); }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EnemyRespawn: 清除 target 失败（不影响重生）" + e.Message);
        }
    }

    private void OnDestroy()
    {
        // 移除监听，避免敌人销毁后事件仍引用本组件
        if (aiController != null)
        {
            aiController.onDead.RemoveListener(OnInvectorDeath);
        }
    }
}
