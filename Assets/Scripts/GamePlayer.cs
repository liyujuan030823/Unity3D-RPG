using Invector.vItemManager;
using UnityEngine;
using UnityEngine.UI;

public class GamePlayer : MonoBehaviour
{
    public Text ShowCoin;

    //不再开场/进商店时自动打开 Invector 物品窗口：
    //需要查看商城购买的道具时按 I 键手动开关，避免与游戏快捷栏重叠。

    private void Update()
    {
        if (ShowCoin != null)
        {
            ShowCoin.text = GameInfo.GetCoin().ToString();
        }
    }

    // 兼容旧调用：金币统一写入 GameInfo
    public void AddGoldCoin(float value)
    {
        GameInfo.SetCoin(GameInfo.GetCoin() + (int)value);
    }
}
