using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;
using Invector.vCharacterController;

/// <summary>
/// 商店开关控制：玩家进入触发器打开商店，ESC键或关闭按钮关闭。
/// 打开时锁定玩家动作输入并显示鼠标光标，关闭时恢复。
/// </summary>
public class ShopOpen : MonoBehaviour
{
    public static ShopOpen Instance;

    [Tooltip("商店窗口对象")]
    public GameObject Shop;

    [Tooltip("离开触发区域时是否自动关闭商店")]
    public bool closeOnExit = false;

    private bool isShopOpen = false;
    private Coroutine _stopCoroutine;
    private bool _justClosed = false;      // 关闭后短时间内的重开冷却标志
    private float _closeCooldown = 0.5f;   // 关闭后多少秒内不允许重新打开

    private void Awake()
    {
        // 单例保护：场景中只保留一个 ShopOpen
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        // 确保商店初始关闭
        if (Shop != null && Shop.activeSelf)
        {
            Shop.SetActive(false);
        }

        // 自动把关闭按钮（X）绑定到 CloseShop，避免场景里漏绑导致商店关不掉
        BindCloseButton();

        // 确保商店 UI 可被点击（GraphicRaycaster + EventSystem + 世界空间事件相机）
        EnsureShopClickable();
    }

    private void Update()
    {
        // 商店打开时按 ESC 关闭
        if (isShopOpen && !_justClosed && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseShop();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // 刚刚关闭（冷却中）时不再重新打开，避免"关掉又立刻弹回"
        if (!_justClosed && other.gameObject.CompareTag("Player"))
        {
            OpenShop();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (closeOnExit && other.gameObject.CompareTag("Player"))
        {
            CloseShop();
        }
    }

    /// <summary>
    /// 打开商店：显示窗口、锁定玩家输入、显示鼠标光标
    /// </summary>
    public void OpenShop()
    {
        if (isShopOpen) { return; } // 已经打开了，不重复执行
        if (Shop == null)
        {
            Debug.LogError("ShopOpen: Shop 窗口未赋值！");
            return;
        }

        Shop.SetActive(true);
        isShopOpen = true;

        // 锁定玩家动作输入（移动、跳跃等）
        SetPlayerInputLock(true);

        // 显示鼠标光标，方便点击购买按钮
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

    }

    /// <summary>
    /// 关闭商店：隐藏窗口、恢复玩家输入、隐藏鼠标光标
    /// 可绑定到关闭按钮（X）的 OnClick 事件
    /// </summary>
    public void CloseShop()
    {
        if (Shop != null)
        {
            Shop.SetActive(false);
        }
        isShopOpen = false;

        // 恢复玩家动作输入
        SetPlayerInputLock(false);

        // 隐藏鼠标光标，回到游戏控制
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        // 关闭冷却：0.5 秒内不允许重新打开，防止控制器重新启用时再次触发 OnTriggerEnter
        _justClosed = true;
        Invoke(nameof(ResetCloseFlag), _closeCooldown);
    }

    private void ResetCloseFlag()
    {
        _justClosed = false;
    }

    /// <summary>
    /// 商店是否处于打开状态
    /// </summary>
    public static bool IsShopOpen()
    {
        return Instance != null && Instance.isShopOpen;
    }

    /// <summary>
    /// 自动查找并绑定关闭按钮（名字含 Close/X/关闭/Exit），绑定到 CloseShop。
    /// 已绑定时重复绑定也无害（CloseShop 幂等）。
    /// </summary>
    private void BindCloseButton()
    {
        if (Shop == null) { return; }

        Button[] buttons = Shop.GetComponentsInChildren<Button>(true);
        foreach (Button btn in buttons)
        {
            if (btn == null) { continue; }
            string n = btn.name;
            if (n.Contains("Close") || n.Contains("X") || n.Contains("关闭") || n.Contains("Exit"))
            {
                btn.onClick.AddListener(CloseShop);
                return;
            }
        }

        Debug.LogWarning("ShopOpen: 未找到关闭按钮（名字应含 Close/X/关闭/Exit）。" +
            "请手动把商店右上角 X 按钮的 OnClick 绑定到 ShopOpen.CloseShop。");
    }

    /// <summary>
    /// 确保商店 UI 能被鼠标点击：
    /// - Canvas 有 GraphicRaycaster（否则按钮收不到点击）
    /// - WorldSpace Canvas 设置了事件相机（否则点击坐标无法映射）
    /// - 场景有 EventSystem（否则点击事件不派发）
    /// </summary>
    private void EnsureShopClickable()
    {
        if (Shop == null) { return; }

        Canvas[] canvases = Shop.GetComponentsInChildren<Canvas>(true);
        foreach (Canvas c in canvases)
        {
            if (c == null) { continue; }
            if (c.GetComponent<GraphicRaycaster>() == null)
            {
                c.gameObject.AddComponent<GraphicRaycaster>();
            }
            if (c.renderMode == RenderMode.WorldSpace && c.worldCamera == null && Camera.main != null)
            {
                c.worldCamera = Camera.main;
            }
        }

        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    // 锁定/解锁玩家的动作输入
    private void SetPlayerInputLock(bool locked)
    {
        GameObject player = GetActivePlayer();
        if (player == null) return;

        // 组件可能挂在本体或子物体上，用 GetComponentInChildren 兜底
        vThirdPersonController cc = player.GetComponent<vThirdPersonController>();
        if (cc == null) { cc = player.GetComponentInChildren<vThirdPersonController>(true); }
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb == null) { rb = player.GetComponentInChildren<Rigidbody>(true); }
        CharacterController charCtrl = player.GetComponent<CharacterController>();
        Animator animator = player.GetComponent<Animator>();
        if (animator == null) { animator = player.GetComponentInChildren<Animator>(true); }

        // 诊断：确认锁的是哪个玩家、组件是否找到
        Debug.Log("ShopOpen.SetPlayerInputLock locked=" + locked + " player=" + player.name +
            " cc=" + (cc != null ? "有" : "无") +
            " rb=" + (rb != null ? "有" : "无") +
            " animator=" + (animator != null ? "有" : "无"));

        vThirdPersonInput input = player.GetComponent<vThirdPersonInput>();
        if (input != null)
        {
            input.SetLockBasicInput(locked);
        }

        // 注意：不要禁用 vThirdPersonController！
        // 禁用后其 OnAnimatorMove 不再被调用，Unity 会自动应用 Animator 根运动到 transform，
        // 角色反而会继续滑行（根运动直接改 transform，isKinematic 管不住）。
        // 改为：清零输入/速度 + 冻结动画 + 冻结物理。
        if (cc != null)
        {
            cc.input = Vector2.zero;
            cc.speed = 0f;
            cc.direction = 0f;
            cc.velocity = 0f;
            cc.verticalVelocity = 0f;
        }

        // 清空刚体动量：锁定时物理完全静止（isKinematic），解锁时恢复
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = locked;
        }

        // 若用 CharacterController 移动，锁定时立即停止
        if (charCtrl != null)
        {
            charCtrl.Move(Vector3.zero);
        }

        // 冻结动画：跑动靠 Animator 根运动，speed=0 停止帧推进与根位移
        if (animator != null)
        {
            animator.speed = locked ? 0f : 1f;
        }

        // 与做任务/对话逻辑一致：同时禁用近战攻击输入，防止商店打开时还能攻击/翻滚
        vMeleeCombatInput melee = player.GetComponent<vMeleeCombatInput>();
        if (melee != null)
        {
            melee.enabled = !locked;
        }

        // 兜底：锁定时用协程持续 0.5 秒强制停止；解锁时立即停掉并恢复
        if (_stopCoroutine != null)
        {
            StopCoroutine(_stopCoroutine);
            _stopCoroutine = null;
        }
        if (locked)
        {
            _stopCoroutine = StartCoroutine(ForceStopMovement(cc, rb, animator));
        }
    }

    private IEnumerator ForceStopMovement(vThirdPersonController cc, Rigidbody rb, Animator animator)
    {
        if (rb != null) { rb.isKinematic = true; }
        if (animator != null) { animator.speed = 0f; }
        float timer = 0f;
        while (timer < 0.5f)
        {
            if (cc != null && cc.isActiveAndEnabled)
            {
                cc.input = Vector2.zero;
                cc.speed = 0f;
                cc.velocity = 0f;
            }
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            timer += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// 获取当前激活的玩家：优先用 GameTask.Player。
    /// Main 1 有两个玩家，直接用 FindGameObjectWithTag("Player") 可能返回未激活的那个，
    /// 导致锁的是错误玩家、角色停不下来。
    /// </summary>
    private GameObject GetActivePlayer()
    {
        if (GameTask.Instance != null && GameTask.Instance.Player != null)
        {
            return GameTask.Instance.Player;
        }
        return GameObject.FindGameObjectWithTag("Player");
    }
}
