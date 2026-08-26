using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 存档选择面板：登录成功后显示当前账号最多 5 个存档槽位。
/// 支持：选择存档进入游戏、在空槽位新建存档、删除存档（带确认弹窗）、返回登录。
/// 挂在 login.unity 的 SaveSelectPanel 上，按钮点击事件在 Awake 中代码绑定，
/// 因此无需在 Inspector 中重复绑定 OnClick。
/// </summary>
public class SaveSelectPanel : MonoBehaviour
{
    [Header("顶部")]
    public Text userNameText;              // 显示当前用户名

    [Header("5 个存档槽位")]
    public GameObject[] slotObjects = new GameObject[SaveManager.MAX_SAVE_SLOTS];
    public Text[] slotInfoTexts = new Text[SaveManager.MAX_SAVE_SLOTS];
    public Button[] enterButtons = new Button[SaveManager.MAX_SAVE_SLOTS];
    public Button[] newButtons = new Button[SaveManager.MAX_SAVE_SLOTS];
    public Button[] deleteButtons = new Button[SaveManager.MAX_SAVE_SLOTS];

    [Header("返回登录")]
    public Button backButton;              // 返回登录按钮
    public GameObject loginPanel;          // 登录面板（返回时显示）

    [Header("删除确认弹窗（默认隐藏）")]
    public GameObject deleteConfirmPanel;  // 删除确认弹窗
    public Text deleteConfirmText;         // 确认框文本
    public Button deleteYesButton;         // 确认删除
    public Button deleteNoButton;          // 取消删除

    private User currentUser;
    private int pendingDeleteSlot = -1;

    private void Awake()
    {
        if (backButton != null) { backButton.onClick.AddListener(OnBackClick); }
        if (deleteYesButton != null) { deleteYesButton.onClick.AddListener(OnDeleteConfirm); }
        if (deleteNoButton != null) { deleteNoButton.onClick.AddListener(OnDeleteCancel); }

        // 循环绑定槽位按钮；用局部变量 slot 捕获索引，避免闭包陷阱
        for (int i = 0; i < SaveManager.MAX_SAVE_SLOTS; i++)
        {
            int slot = i;
            if (i < enterButtons.Length && enterButtons[i] != null)
                enterButtons[i].onClick.AddListener(() => OnEnterClick(slot));
            if (i < newButtons.Length && newButtons[i] != null)
                newButtons[i].onClick.AddListener(() => OnNewClick(slot));
            if (i < deleteButtons.Length && deleteButtons[i] != null)
                deleteButtons[i].onClick.AddListener(() => OnDeleteClick(slot));
        }

        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(false); }
    }

    /// <summary>
    /// 显示面板：读取当前登录用户，刷新 5 个槽位状态，关闭此前的确认弹窗。
    /// </summary>
    public void Show()
    {
        currentUser = GetCurrentUser();
        if (currentUser == null)
        {
            Debug.LogError("SaveSelectPanel: 没有已登录用户");
            Hide();
            return;
        }

        if (userNameText != null)
        {
            userNameText.text = string.IsNullOrEmpty(currentUser.name) ? currentUser.ID : currentUser.name;
        }

        // 先获取全部槽位（内部会先迁移旧格式单存档到槽0），再据此同步 isHas
        PlayerSaveData[] slots = SaveManager.GetSaveSlots(currentUser.ID);

        bool anySave = false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null) { anySave = true; break; }
        }

        // 让 isHas 与真实存档文件保持一致（是否有任意槽位存档）
        if (currentUser.isHas != anySave)
        {
            currentUser.isHas = anySave;
            if (UserMainGame.user != null && UserMainGame.user.AllUserData != null)
            {
                UserMainGame.user.AllUserData.SaveToJson();
            }
        }

        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(false); }
        pendingDeleteSlot = -1;

        RefreshSlotList(slots);
        gameObject.SetActive(true);
    }

    /// <summary>
    /// 隐藏面板。
    /// </summary>
    public void Hide()
    {
        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(false); }
        pendingDeleteSlot = -1;
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 根据槽位数据刷新 5 个槽位的显示与按钮状态。
    /// </summary>
    public void RefreshSlotList(PlayerSaveData[] slots)
    {
        for (int i = 0; i < SaveManager.MAX_SAVE_SLOTS; i++)
        {
            bool hasSave = i < slots.Length && slots[i] != null;

            if (i < slotInfoTexts.Length && slotInfoTexts[i] != null)
            {
                slotInfoTexts[i].text = hasSave
                    ? "存档" + (i + 1) + "\n角色：" + slots[i].nickname + "\n等级：" + slots[i].level + "\n金币：" + slots[i].coin
                    : "存档" + (i + 1) + "\n空存档";
            }

            if (i < enterButtons.Length && enterButtons[i] != null)
                enterButtons[i].gameObject.SetActive(hasSave);
            if (i < deleteButtons.Length && deleteButtons[i] != null)
                deleteButtons[i].gameObject.SetActive(hasSave);
            if (i < newButtons.Length && newButtons[i] != null)
                newButtons[i].gameObject.SetActive(!hasSave);
        }
    }

    /// <summary>
    /// 选择存档进入游戏：绑定该槽位为当前槽位并加载数据，跳主游戏场景。
    /// </summary>
    public void OnEnterClick(int slotIndex)
    {
        if (currentUser == null) { currentUser = GetCurrentUser(); }
        if (currentUser == null) { return; }

        // SetCurrentUser 会把该槽位读入 SaveManager.Data，GameInfo 读取接口基于 SaveManager.Data，因此数据已同步
        SaveManager.SetCurrentUser(currentUser.ID, slotIndex);

        SceneManager.LoadScene(2);
    }

    /// <summary>
    /// 在空槽位新建存档：防御性检查槽位是否为空，然后创建默认存档并跳角色创建场景。
    /// </summary>
    public void OnNewClick(int slotIndex)
    {
        if (currentUser == null) { currentUser = GetCurrentUser(); }
        if (currentUser == null) { return; }

        if (SaveManager.HasSlot(currentUser.ID, slotIndex))
        {
            Debug.LogWarning("该槽位已有存档，不能覆盖。请先删除后新建。" + " slotIndex=" + slotIndex);
            RefreshSlotList(SaveManager.GetSaveSlots(currentUser.ID));
            return;
        }

        PlayerSaveData newSave = new PlayerSaveData
        {
            nickname = string.IsNullOrEmpty(currentUser.name) ? currentUser.ID : currentUser.name,
            level = 1,
            coin = 100,
            task = 1,
            itemHP = 0,
            itemMP = 0,
            itemAttack = 0,
            itemMagic = 0,
            itemATKDefense = 0,
            itemMGDefense = 0
        };

        SaveManager.SaveSlot(currentUser.ID, slotIndex, newSave);
        // 绑定当前槽位并加载数据，后续 GameInfo 读写都落到该槽位
        SaveManager.SetCurrentUser(currentUser.ID, slotIndex);

        currentUser.isHas = true;
        if (UserMainGame.user != null && UserMainGame.user.AllUserData != null)
        {
            UserMainGame.user.AllUserData.SaveToJson();
        }

        Hide();
        SceneManager.LoadScene(1);
    }

    /// <summary>
    /// 点击删除：记录待删除槽位并弹出确认框。
    /// </summary>
    public void OnDeleteClick(int slotIndex)
    {
        if (currentUser == null) { currentUser = GetCurrentUser(); }
        if (currentUser == null) { return; }

        pendingDeleteSlot = slotIndex;
        if (deleteConfirmText != null)
        {
            deleteConfirmText.text = "确认删除存档 " + (slotIndex + 1) + "？删除后不可恢复";
        }
        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(true); }
    }

    /// <summary>
    /// 确认删除：删除存档文件并刷新列表。
    /// </summary>
    public void OnDeleteConfirm()
    {
        if (currentUser == null) { currentUser = GetCurrentUser(); }
        if (currentUser == null) { return; }

        if (pendingDeleteSlot >= 0)
        {
            SaveManager.DeleteSlot(currentUser.ID, pendingDeleteSlot);
            pendingDeleteSlot = -1;
        }

        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(false); }

        RefreshSlotList(SaveManager.GetSaveSlots(currentUser.ID));
    }

    /// <summary>
    /// 取消删除。
    /// </summary>
    public void OnDeleteCancel()
    {
        pendingDeleteSlot = -1;
        if (deleteConfirmPanel != null) { deleteConfirmPanel.SetActive(false); }
    }

    /// <summary>
    /// 返回登录：隐藏存档面板，重新显示登录面板。
    /// </summary>
    public void OnBackClick()
    {
        Hide();
        if (loginPanel != null) { loginPanel.SetActive(true); }
    }

    /// <summary>
    /// 获取当前登录用户。
    /// </summary>
    private User GetCurrentUser()
    {
        if (UserMainGame.user != null)
        {
            return UserMainGame.user.currentUser;
        }
        return null;
    }
}
