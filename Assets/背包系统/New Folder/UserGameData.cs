using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using System.IO;

[System.Serializable]
public class User
{
    public string ID;
    public string PassWard; // 注：字段名沿用了旧存档格式（Password 的笔误），改名会导致旧 JSON 存档失效
    public string name;
    public bool isHas = false;
    public int CharacterID;

    // 有参构造函数
    public User(string iD, string passWard)
    {
        ID = iD;
        PassWard = passWard;
    }

    // 无参构造函数（JsonUtility 反序列化需要）
    public User() { }
}

[CreateAssetMenu(fileName = "NewGameData", menuName = "User/GameData")]
public class UserGameData : ScriptableObject
{
    public List<User> users = new List<User>();

    /// <summary>
    /// 将 ScriptableObject 中的用户数据序列化为 JSON 文件
    /// </summary>
    /// <param name="savePath">保存路径，默认保存在 PersistentDataPath（跨平台）</param>
    public void SaveToJson(string savePath = "")
    {
        // 1. 使用默认路径：PersistentDataPath/UserData/UserGameData.json
        if (string.IsNullOrEmpty(savePath))
        {
            // 确保目录存在
            string dirPath = Application.persistentDataPath + "/UserData/";
            if (!Directory.Exists(dirPath))
            {
                Directory.CreateDirectory(dirPath);
            }
            savePath = dirPath + "UserGameData.json";
        }

        try
        {
            // 2. 序列化为 JSON（true 表示格式化输出，便于查看）
            string jsonData = JsonUtility.ToJson(this, true);

            // 3. 写入文件
            File.WriteAllText(savePath, jsonData);

            // 4. 编辑器模式下标记 ScriptableObject 为脏，确保修改被保存
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
#endif

        }
        catch (System.Exception e)
        {
            Debug.LogError($"保存 JSON 失败：{e.Message}");
        }
    }

    /// <summary>
    /// 从 JSON 文件加载用户数据到当前 ScriptableObject
    /// </summary>
    /// <param name="loadPath">读取路径，默认从 PersistentDataPath 读取</param>
    public void LoadFromJson(string loadPath = "")
    {
        // 1. 使用默认读取路径
        if (string.IsNullOrEmpty(loadPath))
        {
            loadPath = Application.persistentDataPath + "/UserData/UserGameData.json";
        }

        // 2. 检查文件是否存在
        if (!File.Exists(loadPath))
        {
            Debug.LogWarning($"JSON 文件不存在：{loadPath}，跳过读取");
            return;
        }

        try
        {
            // 3. 读取 JSON 文件内容
            string jsonData = File.ReadAllText(loadPath);

            // 4. 反序列化到当前 ScriptableObject（用 FromJsonOverwrite 保留对象引用）
            JsonUtility.FromJsonOverwrite(jsonData, this);

            // 5. 编辑器模式下标记脏并保存
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
#endif

        }
        catch (System.Exception e)
        {
            Debug.LogError($"读取 JSON 失败：{e.Message}");
        }
    }

    // ========== 编辑器快捷菜单（右键调用） ==========
#if UNITY_EDITOR
    [ContextMenu("保存用户数据为 JSON")]
    private void QuickSaveToJson()
    {
        SaveToJson();
    }

    [ContextMenu("从 JSON 文件加载")]
    private void QuickLoadFromJson()
    {
        LoadFromJson();
    }
#endif
}
