using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务地图面板
/// </summary>
public class Panel_MapTaskView : MonoBehaviour
{
    [SerializeField] private Button bt_Close;
    [SerializeField] private GameObject[] obj_Image;

    void Awake()
    {
        //只注册一次，避免每次打开面板时重复监听
        if (bt_Close != null)
        {
            bt_Close.onClick.AddListener(OnButtonClick);
        }
    }

    void OnEnable()
    {
        UpdateMapTask();
    }

    //更新任务地图图标
    void UpdateMapTask()
    {
        if (obj_Image == null || obj_Image.Length == 0) { return; }
        int task = Mathf.Clamp(GameInfo.GetTask(), 0, obj_Image.Length);

        //先把所有图标隐藏起来
        for (int i = 0; i < obj_Image.Length; i++)
        {
            if (obj_Image[i] != null) { obj_Image[i].gameObject.SetActive(false); }
        }
        //根据完成任务，把已经完成任务的图标显示出来
        for (int i = 1; i <= task; i++)
        {
            if (obj_Image[i - 1] != null) { obj_Image[i - 1].gameObject.SetActive(true); }
        }
    }

    //点击按钮事件
    void OnButtonClick()
    {
        Time.timeScale = 1;
        //打开地图时 SetPanelActive 会把主界面隐藏，关闭时需要恢复
        GameViewController viewController = GameObject.Find("GameManager").GetComponent<GameViewController>();
        viewController.SetPanelActive(viewController.panel_GameMain, null);
    }
}
