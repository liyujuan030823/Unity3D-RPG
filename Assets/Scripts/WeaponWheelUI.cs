using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Invector.vItemManager;

/// <summary>
/// 武器转轮菜单：按住G键呼出，鼠标选择武器，松开装备。
/// 从 Invector vEquipArea 读取武器列表，支持切换武器和卸下（空手）。
/// </summary>
public class WeaponWheelUI : MonoBehaviour
{
    [Header("按键设置")]
    [Tooltip("呼出转轮的按键")]
    public KeyCode toggleKey = KeyCode.G;

    [Header("转轮样式")]
    [Tooltip("转轮半径（像素）")]
    public float wheelRadius = 140f;
    [Tooltip("槽位大小（像素）")]
    public float slotSize = 72f;
    [Tooltip("转轮背景颜色")]
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.5f);
    [Tooltip("选中高亮颜色")]
    public Color highlightColor = new Color(1f, 0.85f, 0.2f, 0.6f);
    [Tooltip("未选中颜色")]
    public Color normalColor = new Color(0.2f, 0.2f, 0.25f, 0.8f);

    // 运行时UI引用
    private GameObject wheelRoot;
    private Canvas canvas;
    private RectTransform wheelBg;
    private RectTransform highlight;
    private Text centerText;
    private List<WheelSlot> slots = new List<WheelSlot>();

    // 状态
    private bool isOpen = false;
    private int selectedIndex = -1;
    private vEquipArea weaponEquipArea;
    private List<vEquipArea> allEquipAreas = new List<vEquipArea>(); // 玩家所有装备区
    private Vector2 centerPosition;
    private float previousTimeScale = 1f; // 打开转轮前的 timeScale，关闭时恢复

    [Tooltip("中心死区半径（像素），鼠标靠近中心时不选择武器")]
    public float centerDeadZone = 30f;

    [Header("空手图标")]
    [Tooltip("空手选项的图标，不设置则自动加载 Resources/gloves")]
    public Sprite emptyHandIcon;

    // 武器数据缓存
    private struct WeaponEntry
    {
        public vItem item;
        public int slotIndex; // 在 vEquipArea 中的槽位索引
        public vEquipArea equipArea; // 该武器已装备在哪个区域（null=未装备）
        public bool isEmpty;  // 是否是"空手"选项
    }
    private List<WeaponEntry> weapons = new List<WeaponEntry>();

    private void Update()
    {
        // 按住G键呼出
        if (Input.GetKeyDown(toggleKey) && !isOpen)
        {
            OpenWheel();
        }
        // 松开G键装备并关闭
        else if (Input.GetKeyUp(toggleKey) && isOpen)
        {
            ConfirmAndClose();
        }

        if (isOpen)
        {
            UpdateSelection();
            // ESC取消
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseWheel(false);
            }
        }
    }

    /// <summary>
    /// 打开转轮菜单
    /// </summary>
    private void OpenWheel()
    {
        // 转轮打开期间暂停存档刷新，防止物品事件把空/不完整列表写回存档缓存
        GameStateSaveLoad.isPaused = true;

        // 确保UI已创建
        if (wheelRoot == null)
        {
            CreateWheelUI();
        }

        // 刷新武器列表
        RefreshWeapons();
        //即使没有武器也打开转轮，中央显示"暂无武器"提示（之前直接 return 导致转轮打不开）

        // 生成槽位UI
        RebuildSlots();

        // 暂停游戏（timeScale=0 冻结敌人/玩家/动画/物理，不影响 Input 读取）
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // 显示并解锁鼠标，方便悬停选择
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // 显示
        wheelRoot.SetActive(true);
        isOpen = true;
        selectedIndex = -1; // 初始无选中，靠鼠标悬停选择
        UpdateHighlight();

        // 记录中心位置（屏幕中心）
        centerPosition = new Vector2(Screen.width / 2f, Screen.height / 2f);

        // 锁定玩家输入（避免移动）
        SetPlayerInputLock(true);

    }

    /// <summary>
    /// 确认选择并关闭
    /// </summary>
    private void ConfirmAndClose()
    {
        if (selectedIndex >= 0 && selectedIndex < weapons.Count)
        {
            EquipWeapon(weapons[selectedIndex]);
        }
        CloseWheel(true);
    }

    /// <summary>
    /// 关闭转轮
    /// </summary>
    private void CloseWheel(bool equip)
    {
        // 恢复存档刷新（转轮已关闭）
        GameStateSaveLoad.isPaused = false;

        if (wheelRoot != null)
        {
            wheelRoot.SetActive(false);
        }
        isOpen = false;
        selectedIndex = -1;

        //恢复时间缩放与鼠标锁定
        Time.timeScale = previousTimeScale;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        SetPlayerInputLock(false);
    }

    private void OnDestroy()
    {
        // 对象销毁时复位标志，避免存档刷新永久被暂停
        GameStateSaveLoad.isPaused = false;
    }

    /// <summary>
    /// 从背包读取所有武器（包括未装备的），选择后自动装备
    /// </summary>
    private void RefreshWeapons()
    {
        weapons.Clear();
        weaponEquipArea = null;
        allEquipAreas.Clear();

        //优先用单例 vItemManager.instance；若单例指向未激活的玩家，则回退到本玩家身上的管理器
        vItemManager manager = vItemManager.instance;
        if (manager == null || !manager.isActiveAndEnabled || !manager.gameObject.activeInHierarchy)
        {
            vItemManager local = GetComponent<vItemManager>();
            if (local != null) { manager = local; }
        }
        if (manager == null) { manager = FindObjectOfType<vItemManager>(); }
        if (manager == null)
        {
            Debug.LogWarning("WeaponWheel: 未找到 vItemManager，无法读取武器列表");
            return;
        }
        if (manager.items == null) { return; }

        // 获取所有装备区域（用原始 equipSlots 索引，避免 ValidSlots 过滤后索引错位）
        if (manager.inventory != null)
        {
            vEquipArea[] areas = manager.inventory.GetComponentsInChildren<vEquipArea>(true);
            foreach (vEquipArea area in areas)
            {
                if (area != null && area.equipSlots != null && area.equipSlots.Count > 0)
                {
                    allEquipAreas.Add(area);
                    if (weaponEquipArea == null) { weaponEquipArea = area; }
                }
            }
        }
        if (weaponEquipArea == null)
        {
            Debug.LogWarning("WeaponWheel: 未找到装备区，无法装备武器");
        }

        // 从背包中筛选所有武器类型的物品
        List<vItem> backpackWeapons = new List<vItem>();
        foreach (vItem item in manager.items)
        {
            if (item == null) continue;
            // 武器类型：近战武器、枪械、弓箭
            if (item.type == vItemType.MeleeWeapon ||
                item.type == vItemType.Shooter ||
                item.type == vItemType.Archery)
            {
                backpackWeapons.Add(item);
            }
        }

        // 生成武器列表
        foreach (vItem weapon in backpackWeapons)
        {
            int slotIdx = -1;
            vEquipArea ownerArea = null;
            // 在所有装备区的原始槽位里查找该武器已装备的位置
            foreach (vEquipArea area in allEquipAreas)
            {
                List<vEquipSlot> slots = area.equipSlots;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] != null && slots[i].item == weapon)
                    {
                        slotIdx = i;
                        ownerArea = area;
                        break;
                    }
                }
                if (ownerArea != null) { break; }
            }

            weapons.Add(new WeaponEntry
            {
                item = weapon,
                slotIndex = slotIdx, // -1表示未装备，>=0表示已在该槽位
                equipArea = ownerArea,
                isEmpty = false
            });
        }

        // 添加"空手"选项（如果任一装备区当前有装备武器）
        foreach (vEquipArea area in allEquipAreas)
        {
            vItem equipped = null;
            if (area.indexOfEquipedItem >= 0 && area.indexOfEquipedItem < area.equipSlots.Count && area.equipSlots[area.indexOfEquipedItem] != null)
            {
                equipped = area.equipSlots[area.indexOfEquipedItem].item;
            }
            if (equipped != null)
            {
                weapons.Add(new WeaponEntry { item = null, slotIndex = -1, equipArea = area, isEmpty = true });
                break;
            }
        }
    }

    /// <summary>
    /// 重新生成槽位UI
    /// </summary>
    private void RebuildSlots()
    {
        // 清除旧槽位
        foreach (WheelSlot slot in slots)
        {
            if (slot.root != null)
            {
                Destroy(slot.root);
            }
        }
        slots.Clear();

        int count = weapons.Count;
        if (count == 0) return;

        float angleStep = 360f / count;

        for (int i = 0; i < count; i++)
        {
            float angle = -90f + angleStep * i; // 从正上方开始
            float rad = angle * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * wheelRadius;

            // 槽位根节点
            GameObject slotObj = new GameObject("Slot_" + i, typeof(RectTransform), typeof(Image));
            slotObj.transform.SetParent(wheelRoot.transform, false);
            RectTransform slotRt = slotObj.GetComponent<RectTransform>();
            slotRt.anchorMin = new Vector2(0.5f, 0.5f);
            slotRt.anchorMax = new Vector2(0.5f, 0.5f);
            slotRt.sizeDelta = new Vector2(slotSize, slotSize);
            slotRt.anchoredPosition = pos;
            Image slotBg = slotObj.GetComponent<Image>();
            slotBg.color = normalColor;
            //开启射线检测，配合 EventTrigger 实现鼠标点击选择
            slotBg.raycastTarget = true;

            //鼠标点击只选中该槽位（松开 G 时确认装备）
            EventTrigger trigger = slotObj.AddComponent<EventTrigger>();
            EventTrigger.Entry clickEntry = new EventTrigger.Entry();
            clickEntry.eventID = EventTriggerType.PointerClick;
            int capturedIndex = i;
            clickEntry.callback.AddListener((data) => OnSlotClicked(capturedIndex));
            trigger.triggers.Add(clickEntry);

            // 武器图标
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(slotObj.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(slotSize * 0.6f, slotSize * 0.6f);
            iconRt.anchoredPosition = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.raycastTarget = false;
            if (weapons[i].isEmpty)
            {
                // 空手选项：加载 gloves 图标（首次加载时缓存）
                if (emptyHandIcon == null)
                {
                    emptyHandIcon = Resources.Load<Sprite>("gloves");
                }
                if (emptyHandIcon != null)
                {
                    iconImg.sprite = emptyHandIcon;
                }
            }
            else if (weapons[i].item.icon != null)
            {
                iconImg.sprite = weapons[i].item.icon;
            }

            // 武器名称
            GameObject nameObj = new GameObject("Name", typeof(RectTransform), typeof(Text));
            nameObj.transform.SetParent(slotObj.transform, false);
            RectTransform nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.5f, 0f);
            nameRt.anchorMax = new Vector2(0.5f, 0f);
            nameRt.pivot = new Vector2(0.5f, 1f);
            nameRt.sizeDelta = new Vector2(slotSize * 1.5f, 20f);
            nameRt.anchoredPosition = new Vector2(0, -4f);
            Text nameTxt = nameObj.GetComponent<Text>();
            nameTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameTxt.fontSize = 12;
            nameTxt.alignment = TextAnchor.UpperCenter;
            nameTxt.color = Color.white;
            nameTxt.supportRichText = false;
            nameTxt.raycastTarget = false;
            nameTxt.text = weapons[i].isEmpty ? "空手" : weapons[i].item.name;

            slots.Add(new WheelSlot
            {
                root = slotObj,
                bg = slotBg,
                angle = angle,
                index = i
            });
        }
    }

    /// <summary>
    /// 根据鼠标悬停位置更新选中：鼠标在哪个槽位上就高亮哪个
    /// </summary>
    private void UpdateSelection()
    {
        if (slots.Count == 0) { return; }

        Vector2 mousePos = Input.mousePosition;

        // 中心死区：鼠标靠近转轮中心时不选择（避免误选）
        if ((mousePos - centerPosition).sqrMagnitude < centerDeadZone * centerDeadZone)
        {
            if (selectedIndex != -1)
            {
                selectedIndex = -1;
                UpdateHighlight();
            }
            return;
        }

        //ScreenSpaceOverlay 传 null 相机，ScreenSpaceCamera 传 canvas.worldCamera
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;

        int hoverIndex = -1;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].root == null) { continue; }
            RectTransform rt = slots[i].root.GetComponent<RectTransform>();
            if (rt == null) { continue; }
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, mousePos, cam))
            {
                hoverIndex = i;
                break;
            }
        }

        if (hoverIndex != selectedIndex)
        {
            selectedIndex = hoverIndex;
            UpdateHighlight();
            string hoverName = hoverIndex >= 0 ? (weapons[hoverIndex].isEmpty ? "空手" : weapons[hoverIndex].item.name) : "无";
        }
    }

    /// <summary>
    /// 鼠标点击槽位：只选中并高亮，松开 G 键时确认装备
    /// </summary>
    private void OnSlotClicked(int index)
    {
        if (!isOpen) { return; }
        if (index < 0 || index >= slots.Count || index >= weapons.Count) { return; }
        selectedIndex = index;
        UpdateHighlight();
    }

    /// <summary>
    /// 更新高亮显示
    /// </summary>
    private void UpdateHighlight()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].bg != null)
            {
                slots[i].bg.color = (i == selectedIndex) ? highlightColor : normalColor;
            }
        }

        // 更新中心文字（未悬停任何武器时显示提示）
        if (centerText != null)
        {
            if (selectedIndex >= 0 && selectedIndex < weapons.Count)
            {
                centerText.text = weapons[selectedIndex].isEmpty ? "空手" : weapons[selectedIndex].item.name;
            }
            else if (weapons.Count == 0)
            {
                centerText.text = "暂无武器";
            }
            else
            {
                centerText.text = "选择武器";
            }
        }
    }

    /// <summary>
    /// 装备选中的武器（未装备的自动装备到空槽位）
    /// </summary>
    private void EquipWeapon(WeaponEntry entry)
    {
        if (entry.isEmpty)
        {
            // 卸下武器（空手）
            foreach (vEquipArea area in allEquipAreas)
            {
                vItem equipped = null;
                if (area.indexOfEquipedItem >= 0 && area.indexOfEquipedItem < area.equipSlots.Count && area.equipSlots[area.indexOfEquipedItem] != null)
                {
                    equipped = area.equipSlots[area.indexOfEquipedItem].item;
                }
                if (equipped != null)
                {
                    area.RemoveCurrentItem();
                    return;
                }
            }
            return;
        }

        // 已装备到槽位，直接切换（用原始槽位索引）
        if (entry.equipArea != null && entry.slotIndex >= 0)
        {
            entry.equipArea.SetEquipSlot(entry.slotIndex);
            return;
        }

        // 未装备：在所有装备区里找"能接受该武器类型"的空槽位（原始槽位索引）
        foreach (vEquipArea area in allEquipAreas)
        {
            List<vEquipSlot> slots = area.equipSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                vEquipSlot slot = slots[i];
                if (slot == null || !slot.isValid || slot.item != null) { continue; }
                if (slot.itemType != null && slot.itemType.Contains(entry.item.type))
                {
                    area.AddItemToEquipSlot(i, entry.item);
                    area.SetEquipSlot(i);
                    return;
                }
            }
        }
        Debug.LogWarning("WeaponWheel: 没有可用空槽位装备 " + entry.item.name + "（类型 " + entry.item.type + "）");
    }

    /// <summary>
    /// 创建转轮UI
    /// </summary>
    private void CreateWheelUI()
    {
        //固定使用专属的全屏 Overlay Canvas（排序在最上层），
        //避免挂到场景里其它 Canvas 上导致坐标转换/射线检测不一致。
        GameObject canvasObj = new GameObject("WeaponWheelCanvas");
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // 转轮根节点（全屏，用于居中）
        wheelRoot = new GameObject("WeaponWheel", typeof(RectTransform));
        wheelRoot.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = wheelRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        // 背景（圆形区域提示）
        GameObject bgObj = new GameObject("WheelBg", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(wheelRoot.transform, false);
        wheelBg = bgObj.GetComponent<RectTransform>();
        wheelBg.anchorMin = new Vector2(0.5f, 0.5f);
        wheelBg.anchorMax = new Vector2(0.5f, 0.5f);
        wheelBg.sizeDelta = new Vector2(wheelRadius * 2.5f, wheelRadius * 2.5f);
        wheelBg.anchoredPosition = Vector2.zero;
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = backgroundColor;
        bgImg.raycastTarget = false;

        // 中心文字
        GameObject textObj = new GameObject("CenterText", typeof(RectTransform), typeof(Text));
        textObj.transform.SetParent(wheelRoot.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0.5f, 0.5f);
        textRt.anchorMax = new Vector2(0.5f, 0.5f);
        textRt.sizeDelta = new Vector2(200f, 30f);
        textRt.anchoredPosition = Vector2.zero;
        centerText = textObj.GetComponent<Text>();
        centerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        centerText.fontSize = 18;
        centerText.alignment = TextAnchor.MiddleCenter;
        centerText.color = Color.white;
        centerText.supportRichText = false;
        centerText.raycastTarget = false;

        wheelRoot.SetActive(false);
    }

    /// <summary>
    /// 锁定/解锁玩家输入
    /// </summary>
    private void SetPlayerInputLock(bool locked)
    {
        //本脚本挂在玩家身上，优先用自身组件
        Invector.vCharacterController.vThirdPersonInput input = GetComponent<Invector.vCharacterController.vThirdPersonInput>();
        if (input == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                input = player.GetComponent<Invector.vCharacterController.vThirdPersonInput>();
            }
        }
        if (input != null)
        {
            input.SetLockBasicInput(locked);
        }

        //额外锁定近战攻击输入（vThirdPersonInput 只锁基础移动，攻击组件要单独禁）
        Invector.vCharacterController.vMeleeCombatInput melee = GetComponent<Invector.vCharacterController.vMeleeCombatInput>();
        if (melee == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                melee = player.GetComponent<Invector.vCharacterController.vMeleeCombatInput>();
            }
        }
        if (melee != null)
        {
            melee.enabled = !locked;
        }
    }

    // 槽位数据
    private class WheelSlot
    {
        public GameObject root;
        public Image bg;
        public float angle;
        public int index;
    }
}
