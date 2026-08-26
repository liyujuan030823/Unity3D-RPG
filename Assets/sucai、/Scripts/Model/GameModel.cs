using UnityEngine;

/// <summary>
/// 答题、领取任务结果枚举
/// </summary>
public enum Detail
{
    getTask, doneTask0, doneTask1, answerWrong,
    get_ItemHP, get_ItemMP, get_ItemAttack, get_ItemMagic, get_ItemATKDefense, get_ItemMGDefense,
    use_ItemHP, use_ItemMP, use_ItemAttack, use_ItemMagic, use_ItemATKDefense, use_ItemMGDefense,
}

/// <summary>
/// 小道具
/// </summary>
public class ConstString
{
    public static string item_HP = "item_HP";
    public static string item_MP = "item_MP";
    public static string item_Attack = "item_Attack";
    public static string item_Magic = "item_Magic";
    public static string item_ATKDefense = "item_ATKDefense";
    public static string item_MGDefense = "item_MGDefense";
    public static string nickName = "nickName2";
    public static string level = "level";
    public static string coin = "coin";
    public static string task = "task";
}

/// <summary>
/// 玩家游戏数据模型，存储游戏数据和配置
/// </summary>
public class GameInfo
{
    //购买道具所需金币，10000
    public static int PRICE = 10;

    //设置玩家昵称
    public static void SetNickName(string name)
    {
        SaveManager.Data.nickname = name;
        SaveManager.Save();
    }

    //读取玩家昵称
    public static string GetNickName()
    {
        return SaveManager.Data.nickname;
    }

    //设置玩家级别
    public static void SetLevel(int level)
    {
        if (level > 4) { level = 4; }
        SaveManager.Data.level = level;
        SaveManager.Save();
    }

    //读取玩家级别
    public static int GetLevel()
    {
        return SaveManager.Data.level;
    }

    //设置金币数量
    public static void SetCoin(int coin)
    {
        if (coin < 0) { coin = 0; }
        SaveManager.Data.coin = coin;
        SaveManager.Save();
    }

    //读取金币数量
    public static int GetCoin()
    {
        return SaveManager.Data.coin;
    }

    //更新已经完成任务
    public static void SetTask(int task)
    {
        if (task > 4) { task = 4; }
        if (task < 1) { task = 1; }
        SaveManager.Data.task = task;
        SaveManager.Save();
    }

    //读取已经完成任务
    public static int GetTask()
    {
        return SaveManager.Data.task;
    }

    //设置血量药水瓶数量
    public static void Set_Item_HP(int num)
    {
        SaveManager.Data.itemHP = num;
        SaveManager.Save();
    }

    //读取血量药水瓶数量
    public static int Get_Item_HP()
    {
        return SaveManager.Data.itemHP;
    }

    //设置体力药水瓶数量
    public static void Set_Item_MP(int num)
    {
        SaveManager.Data.itemMP = num;
        SaveManager.Save();
    }

    //读取体力药水瓶数量
    public static int Get_Item_MP()
    {
        return SaveManager.Data.itemMP;
    }

    //设置普通攻击力药水瓶数量
    public static void Set_Item_Attack(int num)
    {
        SaveManager.Data.itemAttack = num;
        SaveManager.Save();
    }

    //读取普通攻击力药水瓶数量
    public static int Get_Item_Attack()
    {
        return SaveManager.Data.itemAttack;
    }

    //设置魔法攻击力药水瓶数量
    public static void Set_Item_Magic(int num)
    {
        SaveManager.Data.itemMagic = num;
        SaveManager.Save();
    }

    //读取魔法攻击力药水瓶数量
    public static int Get_Item_Magic()
    {
        return SaveManager.Data.itemMagic;
    }

    //设置普通防御力药水瓶数量
    public static void Set_Item_ATKDefense(int num)
    {
        SaveManager.Data.itemATKDefense = num;
        SaveManager.Save();
    }

    //读取普通防御力药水瓶数量
    public static int Get_Item_ATKDefense()
    {
        return SaveManager.Data.itemATKDefense;
    }

    //设置魔法防御力药水瓶数量
    public static void Set_Item_MGDefense(int num)
    {
        SaveManager.Data.itemMGDefense = num;
        SaveManager.Save();
    }

    //读取魔法防御力药水瓶数量
    public static int Get_Item_MGDefense()
    {
        return SaveManager.Data.itemMGDefense;
    }
}
