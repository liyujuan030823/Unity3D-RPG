using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Invector.vItemManager;
using TMPro;

[System.Serializable]
public class PropUI
{
    public GameObject Cell;
    public int Index; // 指向 vItemManager.items 中的索引
    public Color originalBgColor; // 格子背景原始颜色（用于选中高亮恢复）
    public Image highlightImg; // 独立的选中高亮层（运行时创建）
    public Image backgroundImg; // 物品栏背景 Image（用于选中变色）
    public vEquipmentDisplay equipDisplay; // Invector 装备显示组件引用（EquipmentDisplayWindow 下的槽位）

    public PropUI(GameObject _Cell, int _Index)
    {
        Cell = _Cell;
        Index = _Index;
        originalBgColor = Color.white;
        highlightImg = null;
        equipDisplay = null;
    }
}

public class InventorySystem : MonoBehaviour
{
    public static InventorySystem API; // 单例接口

    public bool Handsempty = true;
    public int WeaponUse = 0;

    /// <summary>
    /// 快捷栏格子列表（运行时自动创建或绑定场景中已有）
    /// </summary>
    public List<PropUI> InventoryObjects = new List<PropUI>();
    public Action<vItem> GetAction;

    //场景里没有可绑定的快捷栏格子时，是否运行时自动生成一个（左下角 4 格）
    public bool b_AutoCreateQuickBar = false;

    // 只有道具变化时才刷新格子，避免每帧重复设置 Sprite
    private bool b_NeedRefresh = true;
    private bool b_Initialized;
    private bool b_IsDuplicate; // 标记是否为重复实例（重复实例完全禁用）
    private vItemManager _itemManager;

    //场景里已有快捷栏时按这些名字自动查找并绑定（避免重复创建）
    private static readonly string[] QuickBarNames =
    {
        "InventorySystemQuickBar", "快捷栏", "QuickBar", "HotBar", "Hotbar", "物品栏", "ItemBar", "ShortcutBar", "SkillBar", "格子栏"
    };

    private void Awake()
    {
        //单例保护：如果已有其他 InventorySystem 实例，完全禁用自己，避免冲突
        if (API != null && API != this)
        {
            Debug.LogWarning("InventorySystem: 检测到多个实例，禁用重复的 " + gameObject.name + "（保留 " + API.gameObject.name + "）");
            b_IsDuplicate = true;
            this.enabled = false;
            return;
        }
        API = this;
    }

    private void Start()
    {
        if (b_IsDuplicate) { return; }
        EnsureInitialized();
    }

    //供外部（如 GameTask）确保快捷栏已就绪；重复调用安全
    public void EnsureInitialized()
    {
        //第二道单例检查：Awake可能因执行顺序没拦住重复实例，这里再确认一次
        if (API != null && API != this)
        {
            Debug.LogWarning("InventorySystem: EnsureInitialized 检测到重复实例，禁用 " + gameObject.name + "（保留 " + API.gameObject.name + "）");
            b_IsDuplicate = true;
            this.enabled = false;
            return;
        }
        if (b_IsDuplicate) { return; }
        if (b_Initialized) { return; }
        b_Initialized = true;

        //先删除场景中所有旧物品栏（有KeyText/左上角数字的旧版本），再绑定或创建
        RemoveConflictingQuickBars();

        //删除之前错误创建的 QuickBar 和 QuickBarHost（现在用 EquipmentDisplayWindow）
        DestroyOldQuickBarObjects();

        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            if (TryWireExistingQuickBar())
            {
            }
            else
            {
                Debug.LogWarning("InventorySystem: 未找到 EquipmentDisplayWindow 下的 vEquipmentDisplay，快捷栏功能不可用");
            }
        }

        // 优化格子视觉：vEquipmentDisplay 数字清晰化 + 选中高亮
        OptimizeSlotVisuals();

        BindItemManagerEvents();
        //初始把背包中已有物品填入空槽位
        SyncQuickBarFromInventory(null);
        b_NeedRefresh = true;

        //注册 Canvas 渲染前事件（最晚回调，在所有 Update/LateUpdate 之后执行），强制隐藏空槽位的白色 icon
        Canvas.willRenderCanvases -= OnWillRenderCanvases;
        Canvas.willRenderCanvases += OnWillRenderCanvases;
    }

    //Canvas 渲染前最后一刻：所有格子的最终视觉状态都在这里强制（在全部 Update/LateUpdate 之后执行，
    //是唯一不可能被 Invector/其他脚本覆盖的位置）。
    //空槽位：icon 透明+禁用；未选中：白色；选中：icon 金色 + 背景深金色。
    private void OnWillRenderCanvases()
    {
        if (b_IsDuplicate || InventoryObjects == null) return;

        for (int i = 0; i < InventoryObjects.Count; i++)
        {
            PropUI propUI = InventoryObjects[i];
            if (propUI == null || propUI.equipDisplay == null) continue;

            bool isSelected = !Handsempty && i == WeaponUse;

            if (propUI.equipDisplay.item == null)
            {
                //空槽位：强制 icon 完全透明 + 禁用 Image 组件
                if (propUI.equipDisplay.icon != null)
                {
                    propUI.equipDisplay.icon.color = Color.clear;
                    propUI.equipDisplay.icon.enabled = false;
                }
                if (propUI.backgroundImg != null)
                {
                    propUI.backgroundImg.color = propUI.originalBgColor;
                }
            }
            else
            {
                //有物品：渲染前强制最终颜色（选中金色 / 未选中白色）
                if (propUI.equipDisplay.icon != null)
                {
                    propUI.equipDisplay.icon.enabled = true;
                    propUI.equipDisplay.icon.color = isSelected
                        ? new Color(1f, 0.92f, 0.4f, 1f)
                        : Color.white;
                }
                if (propUI.backgroundImg != null)
                {
                    propUI.backgroundImg.color = isSelected
                        ? new Color(0.4f, 0.35f, 0.15f, 1f)
                        : propUI.originalBgColor;
                }
            }
        }
    }

    //优化快捷栏格子视觉：vEquipmentDisplay 用自带的 slotIdentifier，自定义格子创建数字标签和高亮层
    private void OptimizeSlotVisuals()
    {
        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            Debug.LogWarning("InventorySystem: OptimizeSlotVisuals 跳过，InventoryObjects 为空");
            return;
        }

        int equipDisplayCount = 0;
        int customSlotCount = 0;

        for (int i = 0; i < InventoryObjects.Count; i++)
        {
            PropUI propUI = InventoryObjects[i];
            if (propUI == null || propUI.Cell == null) continue;

            //===== vEquipmentDisplay：优化自带的 slotIdentifier 数字 =====
            if (propUI.equipDisplay != null)
            {
                equipDisplayCount++;
                //优化 slotIdentifier（数字标签）- 不要黑色描边，直接白色数字
                if (propUI.equipDisplay.slotIdentifier != null)
                {
                    propUI.equipDisplay.slotIdentifier.text = (i + 1).ToString();
                    propUI.equipDisplay.slotIdentifier.fontSize = 28;
                    propUI.equipDisplay.slotIdentifier.color = new Color(1f, 1f, 1f, 1f);
                    propUI.equipDisplay.slotIdentifier.fontStyle = FontStyle.Bold;
                    propUI.equipDisplay.slotIdentifier.supportRichText = false;
                    //移除黑色描边（如果有）
                    Outline outline = propUI.equipDisplay.slotIdentifier.GetComponent<Outline>();
                    if (outline != null) Destroy(outline);
                    propUI.equipDisplay.slotIdentifier.gameObject.SetActive(true);
                }
                //查找背景 Image（用于选中变色）
                Transform bgTf = propUI.equipDisplay.transform.Find("Background");
                if (bgTf != null)
                {
                    propUI.backgroundImg = bgTf.GetComponent<Image>();
                    if (propUI.backgroundImg != null)
                    {
                        propUI.originalBgColor = propUI.backgroundImg.color;
                    }
                }
                //确保 icon 初始为白色（显示/隐藏由 RefreshItemIcons 每帧处理，避免初始化时机问题）
                if (propUI.equipDisplay.icon != null)
                {
                    propUI.equipDisplay.icon.color = Color.white;
                }
                continue;
            }

            //===== 自定义格子：创建数字标签和高亮层 =====
            customSlotCount++;
            GameObject cell = propUI.Cell;

            Transform existingNum = cell.transform.Find("SlotNumber");
            Text numText;
            if (existingNum != null)
            {
                numText = existingNum.GetComponent<Text>();
                if (numText == null) numText = existingNum.gameObject.AddComponent<Text>();
            }
            else
            {
                GameObject numObj = new GameObject("SlotNumber", typeof(RectTransform), typeof(Text));
                numObj.transform.SetParent(cell.transform, false);
                RectTransform numRt = numObj.GetComponent<RectTransform>();
                numRt.anchorMin = new Vector2(0f, 1f);
                numRt.anchorMax = new Vector2(0f, 1f);
                numRt.pivot = new Vector2(0f, 1f);
                numRt.anchoredPosition = new Vector2(3f, -2f);
                numRt.sizeDelta = new Vector2(30f, 24f);
                numText = numObj.GetComponent<Text>();
            }

            numText.text = (i + 1).ToString();
            numText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            numText.fontSize = 24;
            numText.color = new Color(1f, 1f, 1f, 1f);
            numText.fontStyle = FontStyle.Bold;
            numText.alignment = TextAnchor.UpperLeft;
            numText.supportRichText = false;
            numText.raycastTarget = false;
            Outline outline2 = numText.GetComponent<Outline>();
            if (outline2 == null) outline2 = numText.gameObject.AddComponent<Outline>();
            outline2.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline2.effectDistance = new Vector2(2f, -2f);
            numText.gameObject.SetActive(true);
            numText.transform.SetAsLastSibling();

            if (propUI.highlightImg == null)
            {
                GameObject hlObj = new GameObject("SelectionHighlight", typeof(RectTransform), typeof(Image));
                hlObj.transform.SetParent(cell.transform, false);
                RectTransform hlRt = hlObj.GetComponent<RectTransform>();
                hlRt.anchorMin = Vector2.zero;
                hlRt.anchorMax = Vector2.one;
                hlRt.offsetMin = new Vector2(2, 2);
                hlRt.offsetMax = new Vector2(-2, -2);
                Image hlImg = hlObj.GetComponent<Image>();
                hlImg.color = new Color(1f, 0.9f, 0.4f, 0f);
                hlImg.raycastTarget = false;
                propUI.highlightImg = hlImg;
            }
            if (propUI.highlightImg != null)
            {
                propUI.highlightImg.transform.SetAsLastSibling();
            }
        }

    }

    //绑定 Invector 物品管理器的事件，物品变化时自动刷新快捷栏
    private void BindItemManagerEvents()
    {
        vItemManager target = ResolveItemManager();
        if (target == null) { return; }
        if (target == _itemManager) { return; }

        //换绑：移除旧管理器监听，绑定当前激活玩家的管理器
        if (_itemManager != null)
        {
            _itemManager.onAddItem.RemoveListener(OnItemChanged);
            _itemManager.onChangeItemAmount.RemoveListener(OnItemChanged);
            _itemManager.onUseItem.RemoveListener(OnItemUsed);
        }

        _itemManager = target;
        _itemManager.onAddItem.AddListener(OnItemChanged);
        _itemManager.onChangeItemAmount.AddListener(OnItemChanged);
        _itemManager.onUseItem.AddListener(OnItemUsed);
        //绑定成功后立即同步一次（覆盖延迟绑定场景）
        SyncQuickBarFromInventory(null);
    }

    //解析当前应绑定的 vItemManager：
    //优先取当前激活玩家的管理器（Main 1 有两个玩家，vItemManager.instance 可能指向未激活的那个）
    private vItemManager ResolveItemManager()
    {
        if (GameTask.Instance != null && GameTask.Instance.Player != null)
        {
            vItemManager playerManager = GameTask.Instance.Player.GetComponent<vItemManager>();
            if (playerManager != null)
            {
                return playerManager;
            }
        }
        return vItemManager.instance != null ? vItemManager.instance : FindObjectOfType<vItemManager>();
    }

    private void OnItemChanged(vItem item)
    {
        b_NeedRefresh = true;
        //购买/添加物品后，自动把新物品填入空的快捷栏槽位
        SyncQuickBarFromInventory(item);
    }

    private void OnItemUsed(vItem item)
    {
        b_NeedRefresh = true;
        GetAction?.Invoke(item);
        //消耗/使用后物品可能从背包移除，同步清理并重填快捷栏
        SyncQuickBarFromInventory(null);
    }

    //把 vItemManager 背包中的物品自动填充到空的快捷栏槽位（vEquipmentDisplay）
    private void SyncQuickBarFromInventory(vItem preferred)
    {
        if (InventoryObjects == null || _itemManager == null) { return; }
        List<vItem> items = _itemManager.items;
        if (items == null) { return; }

        //1) 清理失效槽位：物品已不在背包，或不是消耗品（武器等）时清空（不影响背包）
        foreach (PropUI propUI in InventoryObjects)
        {
            if (propUI == null || propUI.equipDisplay == null) { continue; }
            vItem slotItem = propUI.equipDisplay.item;
            if (slotItem != null && (!items.Contains(slotItem) || slotItem.type != vItemType.Consumable))
            {
                propUI.equipDisplay.RemoveItem();
            }
        }

        //2) 优先把刚购买/添加的消耗品放入第一个空槽位（武器类不放入快捷栏，走 G 键转轮）
        if (preferred != null && preferred.type == vItemType.Consumable &&
            preferred.amount > 0 && !IsItemDisplayed(preferred))
        {
            vEquipmentDisplay empty = FindFirstEmptySlot();
            if (empty != null)
            {
                empty.AddItem(preferred);
            }
        }

        //3) 其余空槽位按背包顺序填入尚未显示的物品（自动同步整条快捷栏）
        foreach (vItem item in items)
        {
            if (item == null || item.amount <= 0) { continue; }
            if (item.type != vItemType.Consumable) { continue; } //只放消耗品
            if (IsItemDisplayed(item)) { continue; }
            vEquipmentDisplay empty = FindFirstEmptySlot();
            if (empty == null) { break; }
            empty.AddItem(item);
        }
    }

    private bool IsItemDisplayed(vItem item)
    {
        if (InventoryObjects == null) { return false; }
        foreach (PropUI propUI in InventoryObjects)
        {
            if (propUI != null && propUI.equipDisplay != null && propUI.equipDisplay.item == item)
            {
                return true;
            }
        }
        return false;
    }

    private vEquipmentDisplay FindFirstEmptySlot()
    {
        if (InventoryObjects == null) { return null; }
        foreach (PropUI propUI in InventoryObjects)
        {
            if (propUI != null && propUI.equipDisplay != null && propUI.equipDisplay.item == null)
            {
                return propUI.equipDisplay;
            }
        }
        return null;
    }

    /// <summary>
    /// 强制重新同步快捷栏并校正选中状态（读档后由 GameStateSaveLoad 调用）。
    /// </summary>
    public void RefreshQuickBar()
    {
        b_NeedRefresh = true;
        // 确保已绑定当前玩家的 vItemManager（读档时可能因时序未绑定到 _itemManager）
        BindItemManagerEvents();
        SyncQuickBarFromInventory(null);
        ClampSelection();
    }

    // 确保 WeaponUse 指向一个有效且有物品的槽位；没有则复位
    private void ClampSelection()
    {
        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            WeaponUse = 0;
            return;
        }

        bool hasValid = WeaponUse >= 0 && WeaponUse < InventoryObjects.Count;
        PropUI current = hasValid ? InventoryObjects[WeaponUse] : null;
        bool currentHasItem = current != null && current.equipDisplay != null && current.equipDisplay.item != null;
        if (currentHasItem)
        {
            Handsempty = false;
            return;
        }

        // 当前选中无效，尝试选第一个有物品的槽位
        for (int i = 0; i < InventoryObjects.Count; i++)
        {
            PropUI p = InventoryObjects[i];
            if (p != null && p.equipDisplay != null && p.equipDisplay.item != null)
            {
                WeaponUse = i;
                Handsempty = false;
                return;
            }
        }

        WeaponUse = 0;
        Handsempty = true;
    }

    //===== 以下为旧版自定义道具系统的兼容接口（真实物品已由 vItemManager 管理）=====
    [Obsolete("真实物品由 Invector vItemManager 管理，此方法仅保留兼容")]
    public int AddProp(Prop propToAdd) { return -1; }

    [Obsolete("真实物品由 Invector vItemManager 管理，此方法仅保留兼容")]
    public void addPropAndUpdate(Prop newProp) { }

    [Obsolete("真实物品由 Invector vItemManager 管理，此方法仅保留兼容")]
    public void UpdateNewButtonProp(int index) { }

    public void SenceLoad()
    {
        SceneManager.LoadScene(2);
    }
    //===== 兼容接口结束 =====

    //尝试查找 EquipmentDisplayWindow 下的 vEquipmentDisplay 并绑定（Invector 自带的装备显示窗口，在 DontDestroyOnLoad 里）
    private bool TryWireExistingQuickBar()
    {
        //includeInactive=true：装备显示窗口可能挂在隐藏的背包 UI 下，默认查找会漏掉
        vEquipmentDisplay[] allDisplays = FindObjectsOfType<vEquipmentDisplay>(true);
        if (allDisplays == null || allDisplays.Length == 0)
        {
            Debug.LogWarning("InventorySystem: 未找到任何 vEquipmentDisplay");
            return false;
        }

        //优先取 EquipmentDisplayWindow/EquipmentWindow 下的装备显示（父节点名字匹配）
        List<vEquipmentDisplay> equipDisplays = new List<vEquipmentDisplay>();
        foreach (vEquipmentDisplay ed in allDisplays)
        {
            if (ed == null) continue;
            if (IsUnderEquipmentWindow(ed))
            {
                equipDisplays.Add(ed);
            }
        }

        //兜底：窗口名字不匹配时，把所有 vEquipmentDisplay 都作为快捷栏槽位
        if (equipDisplays.Count == 0)
        {
            equipDisplays.AddRange(allDisplays);
            Debug.LogWarning("InventorySystem: 未找到 EquipmentDisplayWindow 下的 vEquipmentDisplay，改为绑定全部 " + allDisplays.Length + " 个作为快捷栏槽位");
        }

        //按名字排序：Right, Left, Down（确保顺序一致）
        equipDisplays.Sort((a, b) => a.name.CompareTo(b.name));

        InventoryObjects = new List<PropUI>();
        foreach (vEquipmentDisplay ed in equipDisplays)
        {
            PropUI prop = new PropUI(ed.gameObject, -1);
            prop.equipDisplay = ed;
            InventoryObjects.Add(prop);
        }

        return true;
    }

    //判断 vEquipmentDisplay 是否在装备显示窗口（EquipmentDisplayWindow/EquipmentWindow/EquipDisplay）下
    private bool IsUnderEquipmentWindow(vEquipmentDisplay ed)
    {
        Transform parent = ed.transform.parent;
        while (parent != null)
        {
            if (parent.name.Contains("EquipmentDisplayWindow") ||
                parent.name.Contains("EquipmentWindow") ||
                parent.name.Contains("EquipDisplay"))
            {
                return true;
            }
            parent = parent.parent;
        }
        return false;
    }

    private bool TryFindExistingQuickBar(out Transform container)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            container = FindTransformByName(root.transform, QuickBarNames);
            if (container != null) { return true; }
        }
        container = null;
        return false;
    }

    private static Transform FindTransformByName(Transform parent, string[] names)
    {
        foreach (string name in names)
        {
            if (string.Equals(parent.name, name, System.StringComparison.OrdinalIgnoreCase))
            {
                return parent;
            }
        }
        foreach (Transform child in parent)
        {
            Transform t = FindTransformByName(child, names);
            if (t != null) { return t; }
        }
        return null;
    }

    //运行时在左下角生成一个 4 格快捷栏（Cell 结构：0=边框 1=内背景 2=图标 3=数量文本 4=选中高亮）
    private void AutoCreateQuickBar()
    {
        //先清理场景中已有的冲突物品栏（左下角、含多个格子的容器），避免双层重叠
        RemoveConflictingQuickBars();

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("QuickBarCanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        GameObject bar = new GameObject("QuickBar", typeof(RectTransform));
        bar.transform.SetParent(canvas.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = Vector2.zero;
        barRect.anchorMax = Vector2.zero;
        barRect.pivot = Vector2.zero;
        barRect.anchoredPosition = new Vector2(16, 16);
        barRect.sizeDelta = new Vector2(4 * 76 - 8, 76);

        InventoryObjects = new List<PropUI>();
        for (int i = 0; i < 4; i++)
        {
            GameObject cell = CreateSlot(bar.transform, i);
            InventoryObjects.Add(new PropUI(cell, -1));
        }
    }

    //删除之前错误创建的 QuickBar 和 QuickBarHost（现在统一用 EquipmentDisplayWindow）
    private void DestroyOldQuickBarObjects()
    {
        //遍历所有 Canvas 下的对象查找
        Canvas[] canvases = FindObjectsOfType<Canvas>();
        foreach (Canvas cv in canvases)
        {
            if (cv == null) continue;
            foreach (Transform child in cv.transform)
            {
                if (child == null) continue;
                if (child.name == "QuickBar" || child.name == "QuickBarHost" || child.name == "InventorySystemQuickBar")
                {
                    if (child.gameObject == gameObject) continue; //绝不删除自己
                    Destroy(child.gameObject);
                }
            }
        }

        //也检查场景根节点
        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root == null) continue;
            if (root.name == "QuickBar" || root.name == "QuickBarHost" || root.name == "InventorySystemQuickBar")
            {
                if (root == gameObject) continue; //绝不删除自己
                Destroy(root);
            }
        }
    }

    //查找并销毁场景中所有旧物品栏（递归检查，通过KeyText子节点识别旧版本）
    private void RemoveConflictingQuickBars()
    {
        Canvas[] canvases = FindObjectsOfType<Canvas>();
        foreach (Canvas cv in canvases)
        {
            if (cv == null) { continue; }
            if (cv.renderMode != RenderMode.ScreenSpaceOverlay &&
                cv.renderMode != RenderMode.ScreenSpaceCamera) { continue; }
            DestroyOldQuickBarsRecursive(cv.transform);
        }
    }

    //递归查找并删除旧物品栏（必须有KeyText子节点才删，避免误删Invector内置UI）
    private void DestroyOldQuickBarsRecursive(Transform parent)
    {
        // Invector内置UI和游戏核心UI，绝对不能删
        string[] protectedNames = {
            "InventoryWindow", "vInventoryWindow", "EquipDisplay_", "HUD",
            "商店", "Shop", "Selector", "Dialog", "对话", "Map", "地图",
            "Task", "任务", "Health", "Stamina", "Joystick", "摇杆",
            "ItemCollectionDisplay", "Panel_", "Canvas"
        };

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child == null) continue;

            // 明确保留：用户指定的 InventorySystemQuickBar 和代码自动创建的 QuickBar
            if (child.name == "QuickBar" || child.name == "InventorySystemQuickBar") continue;

            // 跳过受保护的 Invector 内置 UI
            bool isProtected = false;
            foreach (string p in protectedNames)
            {
                if (child.name.Contains(p)) { isProtected = true; break; }
            }
            if (isProtected)
            {
                // 仍然递归检查其子节点（旧物品栏可能在这些容器里面）
                DestroyOldQuickBarsRecursive(child);
                continue;
            }

            // 旧物品栏识别（必须满足以下任一条件，且不在受保护名单）：
            // 1. 子节点（格子）中有名为 "KeyText" 的对象（旧版本独有特征）
            // 2. 有3个以上格子名字匹配 "Slot1"/"Slot2" 格式（旧版本代码创建的格子命名）
            bool hasKeyText = false;
            int slotNameCount = 0;
            foreach (Transform sub in child)
            {
                if (sub.Find("KeyText") != null) { hasKeyText = true; break; }
                // 检查格子名字是否是 Slot1, Slot2, Slot3...（旧版本特征）
                if (System.Text.RegularExpressions.Regex.IsMatch(sub.name, @"^Slot\d+$"))
                {
                    slotNameCount++;
                }
            }

            bool isOldQuickBar = hasKeyText || (slotNameCount >= 3);

            if (isOldQuickBar)
            {
                Destroy(child.gameObject);
                continue;
            }

            DestroyOldQuickBarsRecursive(child);
        }
    }

    private GameObject CreateSlot(Transform parent, int index)
    {
        GameObject cell = new GameObject("Slot" + (index + 1), typeof(RectTransform));
        cell.transform.SetParent(parent, false);
        RectTransform rt = cell.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(index * 76, 0);
        rt.sizeDelta = new Vector2(68, 68);

        //child 0：外边框（深色描边）
        GameObject border = new GameObject("Border", typeof(RectTransform), typeof(Image));
        border.transform.SetParent(cell.transform, false);
        RectTransform borderRt = border.GetComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;
        borderRt.offsetMin = Vector2.zero;
        borderRt.offsetMax = Vector2.zero;
        Image borderImg = border.GetComponent<Image>();
        borderImg.color = new Color(0.12f, 0.12f, 0.15f, 0.92f);

        //child 1：内背景（比边框稍小，形成描边效果）
        GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(cell.transform, false);
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = new Vector2(3, 3);
        bgRt.offsetMax = new Vector2(-3, -3);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.color = new Color(0.22f, 0.22f, 0.26f, 0.88f);

        //child 2：道具图标
        GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(cell.transform, false);
        RectTransform iconRt = icon.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.sizeDelta = new Vector2(48, 48);
        iconRt.anchoredPosition = Vector2.zero;
        Image iconImg = icon.GetComponent<Image>();
        iconImg.raycastTarget = false;

        //child 3：道具数量文本（右下角）
        GameObject countText = new GameObject("CountText", typeof(RectTransform), typeof(Text));
        countText.transform.SetParent(cell.transform, false);
        RectTransform countRt = countText.GetComponent<RectTransform>();
        countRt.anchorMin = new Vector2(1f, 0f);
        countRt.anchorMax = new Vector2(1f, 0f);
        countRt.pivot = new Vector2(1f, 0f);
        countRt.anchoredPosition = new Vector2(-4, 3);
        countRt.sizeDelta = new Vector2(40, 18);
        Text countTxt = countText.GetComponent<Text>();
        countTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        countTxt.fontSize = 14;
        countTxt.alignment = TextAnchor.LowerRight;
        countTxt.color = new Color(1f, 1f, 1f, 0.95f);
        countTxt.supportRichText = false;
        countTxt.raycastTarget = false;
        countText.SetActive(false);

        //child 4：选中高亮（内边框发光效果）
        GameObject highlight = new GameObject("Highlight", typeof(RectTransform), typeof(Image));
        highlight.transform.SetParent(cell.transform, false);
        RectTransform hlRt = highlight.GetComponent<RectTransform>();
        hlRt.anchorMin = Vector2.zero;
        hlRt.anchorMax = Vector2.one;
        hlRt.offsetMin = new Vector2(2, 2);
        hlRt.offsetMax = new Vector2(-2, -2);
        Image hl = highlight.GetComponent<Image>();
        hl.color = new Color(1f, 0.85f, 0.2f, 0.4f);
        hl.raycastTarget = false;
        highlight.SetActive(false);

        return cell;
    }

    public void Update()
    {
        if (b_IsDuplicate) { return; }
        //vItemManager 可能延迟初始化、玩家可能晚于快捷栏创建，每帧校正绑定（绑定正确后开销极小）
        BindItemManagerEvents();

        //快捷栏槽位（EquipmentDisplayWindow 下的 vEquipmentDisplay）可能晚于 Start 就绪，
        //若尚未绑定则每帧重试，一旦就绪即补绑并刷新一次
        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            if (TryWireExistingQuickBar())
            {
                OptimizeSlotVisuals();
                SyncQuickBarFromInventory(null);
            }
        }

        //每帧刷新物品图标（确保 Invector 延迟加载物品后 icon 能正确显示，只有3个槽位性能无影响）
        RefreshItemIcons();
        RefreshHandsIndicator();

        //鼠标滚轮：循环切换选中格（锁定敌人时滚轮让给锁敌系统切目标）
        float scroll = GameInput.GetMouseScroll();
        if (Mathf.Abs(scroll) > 0.01f)
        {
            if (!LockOnSystem.LockActive)
            {
                CycleSelection(scroll > 0 ? 1 : -1);
            }
        }

        //E 键：使用当前选中的道具
        if (GameInput.GetKeyDown(KeyCode.E))
        {
            UseSelectedItem();
        }
    }

    //LateUpdate：在 vEquipmentDisplay 自己的更新之后，再次确保空槽位所有 Image 都隐藏（避免白色方块）
    private void LateUpdate()
    {
        if (b_IsDuplicate || InventoryObjects == null) { return; }
        foreach (PropUI propUI in InventoryObjects)
        {
            if (propUI == null || propUI.equipDisplay == null) continue;
            if (propUI.equipDisplay.item == null)
            {
                //空槽位：递归隐藏所有 Image 组件（除了 Background 和 SlotIdentifier 数字）
                HideAllImagesExceptBackground(propUI.equipDisplay.transform);
            }
            else
            {
                //有物品：确保 icon 启用
                if (propUI.equipDisplay.icon != null)
                {
                    propUI.equipDisplay.icon.enabled = true;
                }
            }
        }
    }

    //递归隐藏所有 Image 组件（除了 Background 和 SlotIdentifier）
    private void HideAllImagesExceptBackground(Transform t)
    {
        if (t == null) return;
        Image img = t.GetComponent<Image>();
        if (img != null && !t.name.Contains("Background") && !t.name.Contains("SlotIdentifier"))
        {
            img.enabled = false;
        }
        for (int i = 0; i < t.childCount; i++)
        {
            HideAllImagesExceptBackground(t.GetChild(i));
        }
    }

    //对象销毁时取消注册 Canvas 渲染事件
    private void OnDestroy()
    {
        Canvas.willRenderCanvases -= OnWillRenderCanvases;
    }

    //从 vEquipmentDisplay 读取当前物品并同步索引（vEquipmentDisplay 自己会更新图标和数量）
    private void RefreshItemIcons()
    {
        if (InventoryObjects == null) { return; }

        List<vItem> items = (_itemManager != null) ? _itemManager.items : null;

        for (int i = 0; i < InventoryObjects.Count; i++)
        {
            PropUI propUI = InventoryObjects[i];
            if (propUI == null || propUI.Cell == null) { continue; }

            //如果是 vEquipmentDisplay，从 equipDisplay.item 读取物品
            if (propUI.equipDisplay != null)
            {
                if (propUI.equipDisplay.item != null)
                {
                    vItem item = propUI.equipDisplay.item;
                    //非消耗品（武器等）不允许留在快捷栏，从显示槽移除（不影响背包）
                    if (item.type != vItemType.Consumable)
                    {
                        propUI.equipDisplay.RemoveItem();
                        propUI.Index = -1;
                        continue;
                    }
                    //同步索引到 vItemManager.items
                    if (items != null)
                    {
                        int idx = items.IndexOf(item);
                        propUI.Index = idx >= 0 ? idx : -1;
                    }
                    //有物品时启用 icon Image 组件
                    if (propUI.equipDisplay.icon != null)
                    {
                        propUI.equipDisplay.icon.enabled = true;
                    }
                    //隐藏 blockIcon
                    if (propUI.equipDisplay.blockIcon != null)
                    {
                        propUI.equipDisplay.blockIcon.enabled = false;
                    }
                }
                else
                {
                    //空槽位：禁用 icon 和 blockIcon Image 组件（比 SetActive/透明度更彻底，不被 Invector 覆盖）
                    propUI.Index = -1;
                    if (propUI.equipDisplay.icon != null)
                    {
                        propUI.equipDisplay.icon.enabled = false;
                    }
                    if (propUI.equipDisplay.blockIcon != null)
                    {
                        propUI.equipDisplay.blockIcon.enabled = false;
                    }
                }
            }
            else
            {
                //兼容旧的自定义格子结构
                bool hasItem = items != null && i < items.Count && items[i] != null;
                if (!hasItem)
                {
                    SetCellActive(propUI.Cell, 2, false);
                    SetCellActive(propUI.Cell, 3, false);
                    SetCellActive(propUI.Cell, 4, false);
                    propUI.Index = -1;
                }
                else
                {
                    vItem item = items[i];
                    propUI.Index = i;
                    Image iconImg = propUI.Cell.transform.GetChild(2).GetComponent<Image>();
                    if (iconImg != null)
                    {
                        iconImg.sprite = item.icon;
                        iconImg.gameObject.SetActive(iconImg.sprite != null);
                    }
                    Transform countTf = propUI.Cell.transform.GetChild(3);
                    if (countTf != null)
                    {
                        Text countTxt = countTf.GetComponent<Text>();
                        if (countTxt != null)
                        {
                            if (item.amount > 1) { countTxt.text = item.amount.ToString(); countTf.gameObject.SetActive(true); }
                            else { countTf.gameObject.SetActive(false); }
                        }
                    }
                }
            }
        }
    }

    //刷新"当前手持"高亮：vEquipmentDisplay 的 icon/背景颜色统一由 OnWillRenderCanvases 在渲染前强制，
    //这里只处理自定义格子的高亮层
    private void RefreshHandsIndicator()
    {
        if (InventoryObjects == null) { return; }

        for (int i = 0; i < InventoryObjects.Count; i++)
        {
            PropUI propUI = InventoryObjects[i];
            if (propUI == null || propUI.equipDisplay != null) continue; // vEquipmentDisplay 交给 OnWillRenderCanvases
            if (propUI.highlightImg == null) continue;

            //自定义格子：高亮层（选中金色 / 未选中透明）
            bool isSelected = !Handsempty && i == WeaponUse && propUI.Index >= 0;
            propUI.highlightImg.color = isSelected
                ? new Color(1f, 0.92f, 0.4f, 0.8f)
                : new Color(1f, 0.85f, 0.3f, 0f);
        }
    }

    private void SetCellActive(GameObject cell, int childIndex, bool active)
    {
        if (cell.transform.childCount <= childIndex) { return; }
        cell.transform.GetChild(childIndex).gameObject.SetActive(active);
    }

    public void SwitchWeapon()
    {
        // TODO: 真正切换玩家手上的武器模型（当前仅切换快捷栏高亮）
    }

    //仅切换选中格（滚轮用），不触发使用
    public void SelectSlot(int key)
    {
        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            WarnSlotsNotWired();
            return;
        }
        if (key < 0 || key >= InventoryObjects.Count) { return; }

        PropUI slot = InventoryObjects[key];
        if (slot == null) { return; }

        //vEquipmentDisplay：检查 item 是否为空
        if (slot.equipDisplay != null)
        {
            if (slot.equipDisplay.item == null)
            {
                Debug.LogWarning("InventorySystem: SelectSlot(" + key + ") 槽位无物品，无法选中");
                return;
            }
            if (slot.equipDisplay.item.type != vItemType.Consumable)
            {
                Debug.LogWarning("InventorySystem: SelectSlot(" + key + ") 物品类型=" + slot.equipDisplay.item.type + "（非消耗品，快捷栏只选消耗品）");
                return;
            }
        }
        //自定义格子：检查 Index
        else
        {
            if (slot.Index < 0) { return; }
            if (_itemManager != null && slot.Index < _itemManager.items.Count &&
                _itemManager.items[slot.Index].type != vItemType.Consumable) { return; }
        }

        WeaponUse = key;
        Handsempty = false; //让选中高亮生效
    }

    //滚轮循环切换：方向 +1 往后、-1 往前，自动跳过空格子
    public void CycleSelection(int direction)
    {
        if (InventoryObjects == null || InventoryObjects.Count == 0)
        {
            WarnSlotsNotWired();
            Debug.LogWarning("InventorySystem: CycleSelection 槽位未绑定（InventoryObjects.Count=0），无法选中");
            return;
        }
        if (direction == 0) { return; }

        int current = (WeaponUse >= 0 && WeaponUse < InventoryObjects.Count) ? WeaponUse : -1;
        for (int step = 1; step <= InventoryObjects.Count; step++)
        {
            int next = (current + step * direction) % InventoryObjects.Count;
            if (next < 0) { next += InventoryObjects.Count; }

            PropUI slot = InventoryObjects[next];
            if (slot == null) continue;

            //vEquipmentDisplay：检查 item 是否为空
            bool hasItem = false;
            if (slot.equipDisplay != null)
            {
                hasItem = slot.equipDisplay.item != null && slot.equipDisplay.item.type == vItemType.Consumable;
            }
            //自定义格子：检查 Index
            else
            {
                hasItem = slot.Index >= 0 && _itemManager != null && slot.Index < _itemManager.items.Count &&
                          _itemManager.items[slot.Index].type == vItemType.Consumable;
            }

            if (hasItem)
            {
                SelectSlot(next);
                return;
            }
        }
        Debug.LogWarning("InventorySystem: CycleSelection 未找到可选的消耗品槽位（槽位数=" + InventoryObjects.Count + "）");
    }

    //E 键：使用当前选中的消耗品（武器类不在快捷栏，走 G 键转轮切换）
    public void UseSelectedItem()
    {
        if (_itemManager == null) { return; }
        if (WeaponUse < 0 || WeaponUse >= InventoryObjects.Count) { return; }

        PropUI selected = InventoryObjects[WeaponUse];
        if (selected == null) { return; }

        vItem item = null;

        //如果是 vEquipmentDisplay，从 equipDisplay.item 读取
        if (selected.equipDisplay != null)
        {
            item = selected.equipDisplay.item;
        }
        //否则从 vItemManager.items 读取
        else if (selected.Index >= 0 && selected.Index < _itemManager.items.Count)
        {
            item = _itemManager.items[selected.Index];
        }

        if (item == null || item.amount <= 0) { return; }

        //只有消耗品才允许通过 E 键使用；武器等非消耗品直接忽略
        if (item.type != vItemType.Consumable)
        {
            return;
        }

        //消耗品：先减数量，再调用 UseItem 触发效果
        item.amount--;
        _itemManager.UseItem(item);
        _itemManager.onChangeItemAmount.Invoke(item);

        b_NeedRefresh = true;
    }

    private bool b_WarnedEmpty;

    private void WarnSlotsNotWired()
    {
        if (b_WarnedEmpty) { return; }
        b_WarnedEmpty = true;
        Debug.LogWarning("InventorySystem: 快捷栏格子未配置到 InventoryObjects");
    }
}
