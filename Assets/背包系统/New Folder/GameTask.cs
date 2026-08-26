using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Doublsb.Dialog;
using Invector.vItemManager;
using Invector.vCharacterController;
using Invector.vCharacterController.AI;
public class GameTask : MonoBehaviour
{
    public List<GameObject> point;
    public static GameTask Instance;

    private BoxCollider boxCollider;
    public int task1 = 0;
    public DialogManager DialogManager;

    public List<GameObject> Players;

    public static int CharacterPointer = 1;

    public GameObject Player;
    public List<DialogData> dialog1 = new List<DialogData>();
    public bool isrun = false;
    public Text taskTest;
    public List<string> taskString;
    public Camera mapCamera;
    public int Robotdeath = 0;
    //已经计过数的敌人实例 ID（防止 onDead 被多次触发/重复监听导致击杀数翻倍）
    private readonly HashSet<int> countedEnemyIds = new HashSet<int>();
    [SerializeField] private int killCoinReward = 50; // 击杀金币奖励（接管原 Inspector onDead→AddGoldCoin 的 50）
    [Header("金币掉落")]
    public GameObject coinPrefab;        // 金币预制体（拖入 Assets/Prefabs/Coin.prefab）
    public int coinCountPerKill = 3;     // 每击杀爆出的金币数量
    public GameObject Boss;
    public vAddItemByID vAddItemByID;

    private void Awake()
    {
        //单例保护：场景中只能有一个 GameTask，避免重复监听敌人死亡事件导致击杀计数翻倍
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("GameTask: 检测到重复实例，销毁 " + gameObject.name + "（保留 " + Instance.gameObject.name + "）");
            Destroy(gameObject);
            return;
        }
        Instance = this;

        boxCollider = GetComponent<BoxCollider>();
        dialog1 = new List<DialogData>();
        dialog1.Add(new DialogData("你好，我是这里的村民", "Li"));
        dialog1.Add(new DialogData("这里来了很多不速之客", "Li"));
        dialog1.Add(new DialogData("他们夺走了走了我们的守护神剑", "Li"));

        dialog1.Add(new DialogData("能帮我们拿回来吗？", "Li", () =>
        {
            task1++;
            GameStateSaveLoad.RefreshState(Player, this); // 任务阶段变化立即同步到存档缓存
            isrun = false;
            SetPlayerInputLock(false); // 对话结束，恢复玩家输入
            if (boxCollider != null)
            {
                boxCollider.enabled = false;
            }

            if (vAddItemByID != null)
            {
                vAddItemByID.gameObject.SetActive(true);
                vAddItemByID.onAddItem.AddListener((itam) =>
                {
                    if (itam == 3)
                    {
                        task1++;
                        GameStateSaveLoad.RefreshState(Player, this); // 任务进度变化同步到存档缓存
                    }
                });
            }
        }));
    }

    public void LoadSence(int vlue)
    {
        SceneManager.LoadScene(vlue);
    }

    public void Start()
    {
        //快捷栏、名字绑定、击杀计数都不依赖角色列表，先执行
        EnsureQuickBar();
        BindPlayerNameDisplay();
        SubscribeEnemyDeaths();
        EnsureMinimap();

        if (Players == null || Players.Count == 0)
        {
            Debug.LogError("GameTask: 未配置角色列表 Players");
            return;
        }

        int index = (UserMainGame.user != null && UserMainGame.user.currentUser != null)
            ? UserMainGame.user.currentUser.CharacterID
            : CharacterPointer;

        if (index < 0 || index >= Players.Count)
        {
            index = 0;
        }

        Player = Players[index];

        foreach (var item in Players)
        {
            if (item != null)
            {
                item.gameObject.SetActive(item == Player);
            }
        }

        //挂载锁敌系统（中键锁定，重复挂载自动跳过）
        if (Player != null && Player.GetComponent<LockOnSystem>() == null)
        {
            Player.AddComponent<LockOnSystem>();
        }

        //挂载武器转轮菜单（按住G呼出，鼠标选择武器）
        if (Player != null && Player.GetComponent<WeaponWheelUI>() == null)
        {
            Player.AddComponent<WeaponWheelUI>();
        }

        //禁用 Invector 自带锁敌（Tab/X/Z），避免与中键锁敌冲突
        if (Player != null)
        {
            vLockOn invectorLock = Player.GetComponent<vLockOn>();
            if (invectorLock != null)
            {
                invectorLock.enabled = false;
            }
        }

        // 读档恢复：等一帧让 Player 的 vItemManager 完成 items 初始化，再恢复背包/装备/任务，
        // 全部恢复完成后再订阅变化事件（避免 vItemManager 启动时加入 startItems 的事件覆盖已读取的存档状态）
        StartCoroutine(LoadAndBindSavedGameState());

    }

    //接管所有 Invector AI 敌人的死亡事件。原 onDead 在 Inspector 里同时绑定了
    //GameTask.RobotDeath() 与 GamePlayer.AddGoldCoin()，导致每个敌人死亡计数 +2。
    //这里用 RemoveAllListeners() 清掉 Inspector 持久回调，统一由 OnEnemyDead 处理计数 + 金币，
    //这样以后新增的 v_AIController 敌人也能自动统计，不依赖手动在 Inspector 里挂回调。
    private void SubscribeEnemyDeaths()
    {
        // true：把未激活的敌人也纳入（Boss 在 100 杀前是隐藏的，也需要挂重生组件/监听）
        v_AIController[] ais = FindObjectsOfType<v_AIController>(true);
        foreach (v_AIController ai in ais)
        {
            if (ai == null) { continue; }

            // 自动挂载重生组件（场景里没手动挂也会生效）；Boss 默认不重生
            EnemyRespawn respawn = ai.GetComponent<EnemyRespawn>();
            if (respawn == null)
            {
                respawn = ai.gameObject.AddComponent<EnemyRespawn>();
            }
            if (IsBossEnemy(ai))
            {
                respawn.canRespawn = false;
            }

            // 清掉 Inspector 里的 onDead 持久回调（原 RobotDeath/AddGoldCoin 导致计数 +2），
            // 统一由代码接线：GameTask 负责计数+金币，EnemyRespawn 负责重生
            ai.onDead.RemoveAllListeners();
            ai.onDead.RemoveListener(OnEnemyDead);
            ai.onDead.AddListener(OnEnemyDead);
            ai.onDead.RemoveListener(respawn.OnInvectorDeath);
            ai.onDead.AddListener(respawn.OnInvectorDeath);
        }
    }

    /// <summary>
    /// 判断敌人是否为 Boss（不重生）：优先用 GameTask.Boss 引用判断，其次按名字兜底
    /// </summary>
    private bool IsBossEnemy(v_AIController ai)
    {
        if (ai == null) { return false; }

        if (Boss != null)
        {
            Transform bossT = Boss.transform;
            Transform aiT = ai.transform;
            if (bossT == aiT || aiT.IsChildOf(bossT) || bossT.IsChildOf(aiT))
            {
                return true;
            }
        }

        // 兜底按名字判断（场景中 EnemyAI_D 是 Boss）
        string n = ai.gameObject.name;
        return n.Contains("EnemyAI_D") || n.Contains("Boss");
    }

    private void OnEnemyDead(GameObject enemy)
    {
        //同一个敌人只计一次。用"敌人本体根节点"作为去重键：
        //向上找到最近的 v_AIController（即敌人本体）就停下，而不是一直跑到场景最顶层。
        //此前 while(root.parent != null) 一路到场景根，导致同一父节点(如 Enemies 容器)下的
        //多个敌人共用同一个 InstanceID，于是只有第一个敌人能计数、后续击杀数不再增加。
        if (enemy == null) { return; }
        Transform root = enemy.transform;
        while (root != null && root.GetComponent<v_AIController>() == null)
        {
            root = root.parent;
        }
        if (root == null) { root = enemy.transform; }
        int rootId = root.GetInstanceID();
        if (!countedEnemyIds.Add(rootId)) { return; }
        RobotDeath();
        GameStateSaveLoad.RefreshState(Player, this); // 击杀数变化立即同步到存档缓存
        GiveKillReward(enemy);
    }

    /// <summary>
    /// 敌人重生后清除击杀记录，保证同一敌人再次死亡能正常 +1。
    /// 去重键必须与 OnEnemyDead 一致（最近的 v_AIController 根节点），不能一路跑到场景根，
    /// 否则多个敌人会共用同一个"Enemies 容器"ID，导致只有第一个敌人能计数。
    /// </summary>
    public void ResetKilledEnemy(GameObject enemy)
    {
        if (enemy == null) { return; }
        Transform root = enemy.transform;
        while (root != null && root.GetComponent<v_AIController>() == null)
        {
            root = root.parent;
        }
        if (root == null) { root = enemy.transform; }
        bool removed = countedEnemyIds.Remove(root.GetInstanceID());
    }

    //击杀金币奖励：原 Inspector onDead→GamePlayer.AddGoldCoin(50) 被 RemoveAllListeners 清掉后，改由代码统一发放。
    //若配置了 coinPrefab，则在敌人位置生成金币 -> 飞向玩家 -> 到达后调用 GamePlayer.AddGoldCoin（带视觉/音效反馈）；
    //未配置时回退为直接加金币，保证不报错。
    private void GiveKillReward(GameObject enemy)
    {
        // 回退：没有金币预制体时直接加金币
        if (coinPrefab == null)
        {
            GamePlayer gp = FindObjectOfType<GamePlayer>();
            if (gp != null) { gp.AddGoldCoin(killCoinReward); }
            else { GameInfo.SetCoin(GameInfo.GetCoin() + killCoinReward); }
            return;
        }

        // 生成位置：优先敌人死亡点，其次玩家，最后自身
        Vector3 spawnPos = enemy != null
            ? enemy.transform.position + Vector3.up * 0.5f
            : Player != null ? Player.transform.position : transform.position;

        int count = Mathf.Max(1, coinCountPerKill); // 防止除以 0
        int perCoin = killCoinReward / count;
        int remainder = killCoinReward % count;

        for (int i = 0; i < count; i++)
        {
            GameObject coin = Instantiate(coinPrefab, spawnPos, Quaternion.identity);
            CoinPickup pickup = coin != null ? coin.GetComponent<CoinPickup>() : null;
            if (pickup != null)
            {
                // 第 1 枚补上余数，保证总价值 = killCoinReward
                pickup.SetValue(perCoin + (i == 0 ? remainder : 0));
            }
        }
    }

    //自动挂载小地图控制器到 Panel_Map（找不到就跳过）
    private void EnsureMinimap()
    {
        Transform panelMap = FindInScene("Panel_Map");
        if (panelMap == null)
        {
            Debug.LogWarning("GameTask: 未找到 Panel_Map，小地图控制器未挂载");
            return;
        }
        if (panelMap.GetComponent<MinimapController>() == null)
        {
            panelMap.gameObject.AddComponent<MinimapController>();
        }
    }

    //确保快捷栏存在（场景里没挂 InventorySystem 时自动创建）
    private void EnsureQuickBar()
    {
        //先用 FindObjectOfType 查找场景中已有的 InventorySystem，避免重复创建
        InventorySystem existing = FindObjectOfType<InventorySystem>();
        if (existing != null)
        {
            existing.EnsureInitialized();
        }
        else if (InventorySystem.API != null)
        {
            InventorySystem.API.EnsureInitialized();
        }
        else
        {
            //宿主改名，避免被 InventorySystem 的旧物品栏清理逻辑误删（旧清理名单里有 QuickBarHost）
            GameObject quickBarHost = new GameObject("InventorySystemHost");
            quickBarHost.AddComponent<InventorySystem>();
        }
    }

    //把 PlayerNameDisplay 挂到场景里的名字文本上（找不到时打警告）
    private void BindPlayerNameDisplay()
    {
        Transform nameTransform = FindInScene("PlayerName");
        if (nameTransform == null)
        {
            Debug.LogWarning("GameTask: 未找到名为 PlayerName 的文本对象，左上角名字未绑定");
            return;
        }

        GameObject nameObj = nameTransform.gameObject;
        if (nameObj.GetComponent<PlayerNameDisplay>() == null)
        {
            nameObj.AddComponent<PlayerNameDisplay>();
        }
    }

    private static Transform FindInScene(string name)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Transform t = FindInChildren(root.transform, name);
            if (t != null) { return t; }
        }
        return null;
    }

    private static Transform FindInChildren(Transform parent, string name)
    {
        if (parent.name == name) { return parent; }
        foreach (Transform child in parent)
        {
            Transform t = FindInChildren(child, name);
            if (t != null) { return t; }
        }
        return null;
    }

    public void Update()
    {
        if (Player == null)
        {
            return;
        }

        if (taskTest != null && taskString != null && task1 >= 0 && task1 < taskString.Count)
        {
            taskTest.text = (task1 == 2)
                ? taskString[task1] + $"(已经杀死{Robotdeath})"
                : taskString[task1];
        }

        if (Robotdeath >= 100)
        {
            if (Boss != null)
            {
                Boss.gameObject.SetActive(true);
            }
            task1 = 3;
        }

        if (isrun)
        {
            if (Input.GetKeyDown(KeyCode.Space) && DialogManager != null)
            {
                DialogManager.Click_Window();
            }
        }

        if (mapCamera != null && Player.transform.childCount > 0)
        {
            Transform root = Player.transform.GetChild(0);
            mapCamera.transform.position = new Vector3(root.position.x, mapCamera.transform.position.y, root.position.z);
        }
    }

    public void RobotDeath()
    {
        Robotdeath++;
    }

    public void RunTask()
    {
        // 任务已经进行到后续阶段，不再触发初始对话，也不锁定输入
        //（否则会出现"输入被锁住但没有对话显示"的卡死）
        if (task1 != 0) { return; }

        isrun = true;
        SetPlayerInputLock(true); // 对话开始，锁定玩家动作输入（避免空格同时触发跳跃）

        if (DialogManager != null)
        {
            DialogManager.Show(dialog1);
        }
    }

    //锁定/解锁玩家的动作输入（移动、跳跃、翻滚等），对话期间调用
    private void SetPlayerInputLock(bool locked)
    {
        if (Player == null) return;
        vThirdPersonInput input = Player.GetComponent<vThirdPersonInput>();
        if (input != null)
        {
            input.SetLockBasicInput(locked);
        }
    }

    public void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Player")
        {
            // 只有初始任务阶段且未在对话中时才触发初始对话；后续阶段不再锁定输入
            if (!isrun && task1 == 0)
            {
                RunTask();
            }
        }
    }

    // ===================== 存档扩展：背包 / 装备 / 任务 =====================

    /// <summary>
    /// 绑定玩家身上的物品/装备事件，变化时刷新 SaveManager.Data（保证任何一次 Save() 都包含最新状态）。
    /// </summary>
    private void BindSaveStateEvents()
    {
        if (Player == null) { return; }

        vItemManager itemManager = Player.GetComponent<vItemManager>();
        if (itemManager != null)
        {
            itemManager.onAddItem.RemoveListener(OnGameStateChanged);
            itemManager.onAddItem.AddListener(OnGameStateChanged);
            itemManager.onChangeItemAmount.RemoveListener(OnGameStateChanged);
            itemManager.onChangeItemAmount.AddListener(OnGameStateChanged);
            itemManager.onUseItem.RemoveListener(OnGameStateChanged);
            itemManager.onUseItem.AddListener(OnGameStateChanged);
        }

        vEquipArea[] equipAreas = Player.GetComponentsInChildren<vEquipArea>(true);
        foreach (vEquipArea area in equipAreas)
        {
            if (area == null) { continue; }
            area.onEquipItem.RemoveListener(OnEquipChanged);
            area.onEquipItem.AddListener(OnEquipChanged);
            area.onUnequipItem.RemoveListener(OnEquipChanged);
            area.onUnequipItem.AddListener(OnEquipChanged);
        }
    }

    private void OnGameStateChanged(vItem item)
    {
        GameStateSaveLoad.RefreshState(Player, this);
    }

    private void OnEquipChanged(vEquipArea area, vItem item)
    {
        GameStateSaveLoad.RefreshState(Player, this);
    }

    /// <summary>
    /// 等一帧再读档：让玩家身上的 vItemManager.Start 完成 items 初始化，避免被其重置/重复加入 startItems。
    /// 读档完成后才订阅物品/装备事件，之后的变化才会刷新到存档缓存。
    /// </summary>
    private IEnumerator LoadAndBindSavedGameState()
    {
        yield return null;
        if (Player != null)
        {
            GameStateSaveLoad.LoadState(Player, this);
            BindSaveStateEvents();
            GameStateSaveLoad.RefreshState(Player, this); // 让缓存与恢复后的运行状态一致
        }
    }

    /// <summary>
    /// 退出游戏时保存一次，防止进度丢失。
    /// </summary>
    private void OnApplicationQuit()
    {
        if (Player != null)
        {
            GameStateSaveLoad.SaveSnapshot(Player, this);
        }
    }
}
