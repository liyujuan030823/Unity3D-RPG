using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家进度存档数据（昵称/等级/金币/任务/道具数量）
/// </summary>
[Serializable]
public class PlayerSaveData
{
    public string nickname = "";
    public int level = 1;
    public int coin = 100;
    public int task = 1;
    public int itemHP = 0;
    public int itemMP = 0;
    public int itemAttack = 0;
    public int itemMagic = 0;
    public int itemATKDefense = 0;
    public int itemMGDefense = 0;

    // ===== 扩展的游戏状态（Invector 背包 / 装备 / 任务 / 掉落物）=====
    /// <summary>背包物品列表（只存 id + amount，避免序列化 UnityEngine.Object）</summary>
    public List<ItemSaveData> inventoryItems = new List<ItemSaveData>();

    /// <summary>已装备武器 ID（-1 表示空手）</summary>
    public int equippedWeaponId = -1;

    /// <summary>任务阶段（对应 GameTask.task1）</summary>
    public int taskStage = 0;

    /// <summary>击杀数（对应 GameTask.Robotdeath）</summary>
    public int killCount = 0;

    /// <summary>已拾取的场景掉落物唯一标识列表</summary>
    public List<string> pickedUpDropIds = new List<string>();
}

/// <summary>
/// 存档用的物品条目：只保存 id 与数量。
/// </summary>
[Serializable]
public class ItemSaveData
{
    public int id;
    public int amount;
}

/// <summary>
/// 存档管理器：按账号 + 槽位分文件存储，路径 PersistentDataPath/SaveData/save_{userID}_{slotIndex}.json。
/// 每个账号最多 5 个槽位，槽位之间互不影响。
///
/// 为兼容项目内 GameInfo（通过 SaveManager.Data / SaveManager.Save() 读写），
/// 保留"当前账号 + 当前槽位"概念：调用 SetCurrentUser(userID, slotIndex) 之后，
/// Data 就是该槽位的存档数据，Save()（无参）会写回该账号该槽位的文件。
/// </summary>
public static class SaveManager
{
    public const int MAX_SAVE_SLOTS = 5;

    // 当前登录账号 + 槽位的存档内存缓存
    private static PlayerSaveData _data;
    private static string _currentUserID = "";
    private static int _currentSlotIndex = 0;

    /// <summary>
    /// 当前槽位的存档数据（尚未绑定账号时返回一个默认对象）。
    /// </summary>
    public static PlayerSaveData Data
    {
        get
        {
            if (_data == null) { _data = new PlayerSaveData(); }
            return _data;
        }
    }

    /// <summary>
    /// 当前绑定账号的 ID，未绑定时为空字符串。
    /// </summary>
    public static string CurrentUserID
    {
        get { return _currentUserID; }
    }

    /// <summary>
    /// 当前绑定槽位（0 到 MAX_SAVE_SLOTS-1），默认 0。
    /// </summary>
    public static int CurrentSlotIndex
    {
        get { return _currentSlotIndex; }
    }

    /// <summary>
    /// 根据账号 ID 和槽位拼接独立存档路径。
    /// </summary>
    public static string GetSavePath(string userID, int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath, "SaveData", "save_" + userID + "_" + slotIndex + ".json");
    }

    /// <summary>
    /// 检查指定账号、指定槽位是否有存档文件。
    /// </summary>
    public static bool HasSlot(string userID, int slotIndex)
    {
        if (string.IsNullOrEmpty(userID)) { return false; }
        if (slotIndex < 0 || slotIndex >= MAX_SAVE_SLOTS) { return false; }
        return File.Exists(GetSavePath(userID, slotIndex));
    }

    /// <summary>
    /// 检查指定账号是否至少有一个存档槽位（用于 isHas 等判断）。
    /// </summary>
    public static bool HasAnySave(string userID)
    {
        if (string.IsNullOrEmpty(userID)) { return false; }
        for (int i = 0; i < MAX_SAVE_SLOTS; i++)
        {
            if (HasSlot(userID, i)) { return true; }
        }
        return false;
    }

    /// <summary>
    /// 兼容旧调用：判断账号是否有任意存档。
    /// </summary>
    public static bool HasSave(string userID)
    {
        return HasAnySave(userID);
    }

    /// <summary>
    /// 加载指定账号、指定槽位的存档，不存在则返回默认值。
    /// </summary>
    public static PlayerSaveData LoadSlot(string userID, int slotIndex)
    {
        EnsureMigrated(userID);

        PlayerSaveData data = new PlayerSaveData();
        try
        {
            string path = GetSavePath(userID, slotIndex);
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                if (!string.IsNullOrEmpty(json))
                {
                    JsonUtility.FromJsonOverwrite(json, data);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("读取存档失败：" + e.Message);
        }
        return data;
    }

    /// <summary>
    /// 保存指定账号、指定槽位的存档数据到独立文件。
    /// </summary>
    public static void SaveSlot(string userID, int slotIndex, PlayerSaveData data)
    {
        if (data == null) { return; }
        try
        {
            string path = GetSavePath(userID, slotIndex);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogError("保存存档失败：" + e.Message);
        }
    }

    /// <summary>
    /// 删除指定账号、指定槽位的存档文件。
    /// </summary>
    public static void DeleteSlot(string userID, int slotIndex)
    {
        try
        {
            string path = GetSavePath(userID, slotIndex);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("删除存档失败：" + e.Message);
        }
    }

    /// <summary>
    /// 获取指定账号的全部存档槽位（长度 MAX_SAVE_SLOTS，空槽位为 null）。
    /// </summary>
    public static PlayerSaveData[] GetSaveSlots(string userID)
    {
        EnsureMigrated(userID);

        PlayerSaveData[] slots = new PlayerSaveData[MAX_SAVE_SLOTS];
        for (int i = 0; i < MAX_SAVE_SLOTS; i++)
        {
            if (HasSlot(userID, i))
            {
                slots[i] = LoadSlot(userID, i);
            }
            else
            {
                slots[i] = null;
            }
        }
        return slots;
    }

    /// <summary>
    /// 切换当前绑定账号和槽位，并加载该槽位存档到内存（不存在则默认值）。
    /// </summary>
    public static void SetCurrentUser(string userID, int slotIndex = 0)
    {
        EnsureMigrated(userID);

        _currentUserID = userID ?? "";
        _currentSlotIndex = Mathf.Clamp(slotIndex, 0, MAX_SAVE_SLOTS - 1);
        _data = LoadSlot(_currentUserID, _currentSlotIndex);
    }

    /// <summary>
    /// 保存当前账号 + 当前槽位的存档数据（兼容 GameInfo 的无参调用）。
    /// </summary>
    public static void Save()
    {
        if (string.IsNullOrEmpty(_currentUserID))
        {
            Debug.LogWarning("SaveManager.Save: 尚未绑定当前账号，无法保存");
            return;
        }
        SaveSlot(_currentUserID, _currentSlotIndex, Data);
    }

    /// <summary>
    /// 迁移旧版全局存档 player_save.json 到该账号第 1 个槽位（slot 0），迁移后删除旧文件。
    /// </summary>
    public static void MigrateLegacySave(string userID)
    {
        if (string.IsNullOrEmpty(userID) || HasSlot(userID, 0)) { return; }

        try
        {
            string legacyPath = Path.Combine(Application.persistentDataPath, "SaveData", "player_save.json");
            if (File.Exists(legacyPath))
            {
                PlayerSaveData legacy = new PlayerSaveData();
                string json = File.ReadAllText(legacyPath);
                if (!string.IsNullOrEmpty(json))
                {
                    JsonUtility.FromJsonOverwrite(json, legacy);
                    SaveSlot(userID, 0, legacy);
                    File.Delete(legacyPath);
                    Debug.Log("已将旧全局存档 player_save.json 迁移到 " + GetSavePath(userID, 0));
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("迁移旧存档失败：" + e.Message);
        }
    }

    /// <summary>
    /// 迁移旧账号单存档 save_{userID}.json 到该账号第 1 个槽位（slot 0），迁移后删除旧文件。
    /// </summary>
    private static void MigrateOldSave(string userID)
    {
        if (string.IsNullOrEmpty(userID) || HasSlot(userID, 0)) { return; }

        try
        {
            string oldPath = Path.Combine(Application.persistentDataPath, "SaveData", "save_" + userID + ".json");
            if (File.Exists(oldPath))
            {
                PlayerSaveData old = new PlayerSaveData();
                string json = File.ReadAllText(oldPath);
                if (!string.IsNullOrEmpty(json))
                {
                    JsonUtility.FromJsonOverwrite(json, old);
                    SaveSlot(userID, 0, old);
                    File.Delete(oldPath);
                    Debug.Log("已将旧存档 " + oldPath + " 迁移到 " + GetSavePath(userID, 0));
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("迁移旧账号存档失败：" + e.Message);
        }
    }

    /// <summary>
    /// 确保旧格式存档已迁移到槽位 0（幂等）。
    /// </summary>
    private static void EnsureMigrated(string userID)
    {
        if (string.IsNullOrEmpty(userID)) { return; }
        // 先迁移旧单存档（更贴近账号数据），再迁移更早的全局存档
        MigrateOldSave(userID);
        MigrateLegacySave(userID);
    }
}
