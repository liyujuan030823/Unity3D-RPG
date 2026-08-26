using Invector.vItemManager;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店商品：挂在每个商品格子上，配置物品ID、数量、价格。
/// 购买按钮的 OnClick 绑定到 Buy() 方法。
/// </summary>
public class ShopItam : MonoBehaviour
{
    [Header("商品配置")]
    [Tooltip("物品 ID（对应 Invector 物品数据库中的 ID）")]
    public int id;

    [Tooltip("购买数量")]
    public int amount = 1;

    [Tooltip("购买后是否自动装备")]
    public bool autoEquip = false;

    [Tooltip("价格文本（可选，不填则不更新显示）")]
    public Text text;

    [Tooltip("商品价格")]
    public float Price;

    [Tooltip("购买按钮（不填则自动查找子节点中的 Button）")]
    public Button buyButton;

    private void Start()
    {
        // 自动查找购买按钮（用户没手动绑定时）
        if (buyButton == null)
        {
            buyButton = GetComponentInChildren<Button>();
        }
    }

    private void Update()
    {
        // 每帧更新价格显示（如果配置了价格文本）
        if (text != null)
        {
            text.text = Price.ToString();
        }

        // 根据金币是否足够，设置购买按钮的可交互状态
        // 够钱 → interactable=true（高亮可点击）
        // 不够 → interactable=false（灰色不可点击）
        if (buyButton != null)
        {
            buyButton.interactable = (GameInfo.GetCoin() >= Price);
        }
    }

    /// <summary>
    /// 购买商品：检查金币 -> 扣除金币 -> 添加物品到背包
    /// 绑定到购买按钮的 OnClick 事件
    /// </summary>
    public void Buy()
    {
        // 检查商店是否打开（防止未打开时误触发）
        if (!ShopOpen.IsShopOpen())
        {
            return;
        }

        // 检查金币
        int coin = GameInfo.GetCoin();
        if (coin < Price)
        {
            return;
        }

        // 检查物品管理器（优先当前激活玩家的，Main 1 有两个玩家，单例可能指向未激活的那个）
        vItemManager manager = ResolveActiveItemManager();
        if (manager == null)
        {
            Debug.LogError("ShopItam: 未找到 vItemManager，无法添加物品！");
            return;
        }

        // 扣除金币
        GameInfo.SetCoin(coin - (int)Price);

        // 创建物品引用并添加到背包
        ItemReference reference = new ItemReference(id);
        reference.amount = amount;
        reference.autoEquip = autoEquip;

        manager.AddItem(reference);

    }

    //解析当前激活玩家的 vItemManager（与快捷栏保持同一个管理器，避免物品进错背包）
    private static vItemManager ResolveActiveItemManager()
    {
        if (GameTask.Instance != null && GameTask.Instance.Player != null)
        {
            vItemManager playerManager = GameTask.Instance.Player.GetComponent<vItemManager>();
            if (playerManager != null)
            {
                return playerManager;
            }
        }
        return vItemManager.instance;
    }
}
