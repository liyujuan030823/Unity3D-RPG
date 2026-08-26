using System.Collections.Generic;
using UnityEngine;
using Invector.vItemManager;

/// <summary>
/// 游戏状态存档桥接：负责把 Invector 背包 / 已装备武器 / 任务进度 同步到 SaveManager.Data，
/// 以及读档时从 SaveManager.Data 恢复到运行中的对象。与存档槽位互相独立，只读写当前账号+当前槽位。
/// </summary>
public static class GameStateSaveLoad
{
    /// <summary>
    /// 暂停存档刷新：武器转轮等界面打开期间置 true，防止把空/不完整列表写回存档缓存。
    /// </summary>
    public static bool isPaused = false;

    /// <summary>
    /// 把当前运行状态（背包、装备、任务）刷进 SaveManager.Data（不写盘）。
    /// 在物品/装备/任务变化时调用，确保任何一次 SaveManager.Save() 都包含最新状态。
    /// </summary>
    public static void RefreshState(GameObject player, GameTask gameTask)
    {
        if (isPaused) { return; } // 转轮等暂停期间不写存档缓存

        PlayerSaveData data = SaveManager.Data;
        if (data == null) { return; }

        // 1. 背包物品
        data.inventoryItems.Clear();
        vItemManager itemManager = player != null ? player.GetComponent<vItemManager>() : null;
        if (itemManager != null && itemManager.items != null)
        {
            foreach (vItem item in itemManager.items)
            {
                if (item == null) { continue; }
                data.inventoryItems.Add(new ItemSaveData { id = item.id, amount = item.amount });
            }
        }

        // 2. 已装备武器（遍历所有装备区域，找当前装备索引处有物品的那个）
        data.equippedWeaponId = -1;
        vItem equipped = GetEquippedItem(player);
        if (equipped != null)
        {
            data.equippedWeaponId = equipped.id;
        }

        // 3. 任务进度
        if (gameTask != null)
        {
            data.taskStage = gameTask.task1;
            data.killCount = gameTask.Robotdeath;
        }

    }

    /// <summary>
    /// 刷新并立即保存到当前槽位文件。
    /// </summary>
    public static void SaveSnapshot(GameObject player, GameTask gameTask)
    {
        if (isPaused) { return; } // 转轮等暂停期间不写盘

        PlayerSaveData data = SaveManager.Data;
        if (data == null) { return; }
        RefreshState(player, gameTask);
        SaveManager.Save();
    }

    /// <summary>
    /// 从存档恢复到运行中的对象（背包、装备、任务）。应在玩家就绪后调用。
    /// </summary>
    public static void LoadState(GameObject player, GameTask gameTask)
    {
        PlayerSaveData data = SaveManager.Data;
        if (data == null || player == null) { return; }

        vItemManager itemManager = player.GetComponent<vItemManager>();
        if (itemManager == null) { return; }

        try
        {

            // 0. 先恢复任务进度：这样后续 AddItem/装备触发的 RefreshState 会读到正确值，不会被清零
            if (gameTask != null)
            {
                gameTask.task1 = data.taskStage;
                gameTask.Robotdeath = data.killCount;
            }

            // 1. 恢复背包：增量更新，保留已有 vItem 实例引用。
            //    快捷栏/装备栏持有这些实例引用，暴力 Clear 会让所有引用断裂（物品消失/无法选中）。
            //    同时不清理 startItems（Invector 内部依赖它做初始化/状态恢复）。
            RestoreInventoryIncrementally(itemManager, data.inventoryItems);

            // 2. 恢复已装备武器（必须在物品加入背包之后执行）
            if (data.equippedWeaponId >= 0 && itemManager.items != null)
            {
                vItem weapon = itemManager.items.Find(i => i != null && i.id == data.equippedWeaponId);
                if (weapon != null)
                {
                    EquipWeapon(player, weapon);
                }
            }

            // 3. 读档完成后的确认与联动
            if (InventorySystem.API != null)
            {
                InventorySystem.API.RefreshQuickBar();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("读取游戏状态失败：" + e.Message);
        }
    }

    /// <summary>
    /// 增量恢复背包：
    /// - 存档与当前都有的物品：保留原 vItem 实例，只校正数量（实例引用不失效）；
    /// - 当前有、存档没有的物品：从背包移除（同时从装备区移除，避免残留引用）；
    /// - 存档有、当前没有的物品：AddItem 新增实例（新实例没有引用断裂问题）。
    /// 不调用 items.Clear() / startItems.Clear()。
    /// </summary>
    private static void RestoreInventoryIncrementally(vItemManager manager, List<ItemSaveData> savedItems)
    {
        if (manager == null) { return; }
        if (manager.items == null) { manager.items = new List<vItem>(); }

        // 存档物品按 id 合并数量（存档可能有多条同 id 记录）
        Dictionary<int, int> savedAmounts = new Dictionary<int, int>();
        if (savedItems != null)
        {
            foreach (ItemSaveData d in savedItems)
            {
                if (d == null) { continue; }
                if (savedAmounts.ContainsKey(d.id)) { savedAmounts[d.id] += d.amount; }
                else { savedAmounts[d.id] = d.amount; }
            }
        }

        // 存档里没有任何物品记录 → 视为"新角色/空存档"，保留当前 items（如 vItemManager 的
        // startItems 起始物品），不做任何删除；后续由 RefreshState 把当前物品写回存档，自动修复。
        // 否则空存档会把玩家的起始物品清掉（读档后 items=0，而快捷栏还残留旧引用）。
        if (savedAmounts.Count == 0)
        {
            return;
        }

        // 逐个校正当前物品（倒序避免索引移动）
        List<vItem> items = manager.items;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            vItem item = items[i];
            if (item == null) { items.RemoveAt(i); continue; }

            int saved;
            if (!savedAmounts.TryGetValue(item.id, out saved))
            {
                // 存档里没有该物品 → 移除（与存档保持一致）
                RemoveItemFromManager(manager, item);
                continue;
            }

            // 两边都有 → 保留该实例，只校正数量（按堆配额扣减，避免同 id 多堆时数量翻倍）
            int take = Mathf.Min(item.amount, saved);
            if (take <= 0)
            {
                RemoveItemFromManager(manager, item);
                continue;
            }
            if (item.amount != take)
            {
                item.amount = take;
                manager.onChangeItemAmount.Invoke(item);
            }
            saved -= take;
            if (saved <= 0) { savedAmounts.Remove(item.id); }
            else { savedAmounts[item.id] = saved; }
        }

        // 存档有、当前没有的 → 新增（新实例没有引用断裂问题）
        if (manager.itemListData != null)
        {
            foreach (KeyValuePair<int, int> kv in savedAmounts)
            {
                if (kv.Value <= 0) { continue; }
                ItemReference reference = new ItemReference(kv.Key);
                reference.amount = kv.Value;
                reference.autoEquip = false;
                manager.AddItem(reference, true);
            }
        }
        else
        {
            Debug.LogWarning("GameStateSaveLoad: itemListData 为空，无法新增存档中的物品");
        }
    }

    /// <summary>
    /// 从背包移除物品：先从装备区移除，再移出 items，避免残留引用。
    /// </summary>
    private static void RemoveItemFromManager(vItemManager manager, vItem item)
    {
        if (manager == null || item == null) { return; }

        vEquipArea[] areas = manager.GetComponentsInChildren<vEquipArea>(true);
        foreach (vEquipArea area in areas)
        {
            if (area == null || area.equipSlots == null) { continue; }
            for (int i = 0; i < area.equipSlots.Count; i++)
            {
                if (area.equipSlots[i] != null && area.equipSlots[i].item == item)
                {
                    area.RemoveItemOfEquipSlot(i);
                }
            }
        }

        manager.items.Remove(item);
        item.isInEquipArea = false;
    }

    /// <summary>
    /// 找到当前装备的武器（任意装备区域里被选中的非空物品）。
    /// </summary>
    private static vItem GetEquippedItem(GameObject player)
    {
        if (player == null) { return null; }

        vEquipArea[] areas = player.GetComponentsInChildren<vEquipArea>(true);
        foreach (vEquipArea area in areas)
        {
            if (area == null) { continue; }
            List<vEquipSlot> validSlots = area.ValidSlots;
            if (validSlots == null || validSlots.Count == 0) { continue; }
            if (area.indexOfEquipedItem < 0 || area.indexOfEquipedItem >= validSlots.Count) { continue; }
            vEquipSlot slot = validSlots[area.indexOfEquipedItem];
            if (slot != null && slot.item != null)
            {
                return slot.item;
            }
        }
        return null;
    }

    /// <summary>
    /// 把武器装备到第一个匹配其类型的装备槽位，并设为当前装备。
    /// </summary>
    private static void EquipWeapon(GameObject player, vItem weapon)
    {
        if (player == null || weapon == null) { return; }

        vEquipArea[] areas = player.GetComponentsInChildren<vEquipArea>(true);
        foreach (vEquipArea area in areas)
        {
            if (area == null || area.equipSlots == null) { continue; }

            for (int i = 0; i < area.equipSlots.Count; i++)
            {
                vEquipSlot slot = area.equipSlots[i];
                if (slot == null || !slot.isValid) { continue; }
                if (slot.itemType != null && slot.itemType.Contains(weapon.type))
                {
                    if (slot.item != null && slot.item != weapon)
                    {
                        area.RemoveItemOfEquipSlot(i);
                    }
                    area.AddItemToEquipSlot(i, weapon);
                    area.SetEquipSlot(i);
                    return; // 只装备到一个槽位
                }
            }
        }
    }
}
