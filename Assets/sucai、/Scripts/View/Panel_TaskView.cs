using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 玩家任务面板
/// </summary>
public class Panel_TaskView : MonoBehaviour
{
    private GameViewController viewController;
    [SerializeField] private Text t_Task;

    void Start()
    {
        viewController = GameObject.Find("GameManager").GetComponent<GameViewController>();
    }

    //更新任务文字
    public void UpdateTask()
    {
        //领取任务弹窗
        if (GameInfo.GetTask() == 1)
        {
            t_Task.text = "月黑杀人夜，风高放火天。中秋将至，天狗把月亮吞了，找到天狗并把它们消灭，打开宝箱完成任务";
        }
        else if (GameInfo.GetTask() == 2)
        {
            t_Task.text = "月上柳梢头，人约黄昏后。天狗又把月亮吞了，找到天狗并把它们消灭，打开宝箱完成任务";
        }
        else if (GameInfo.GetTask() == 3)
        {
            t_Task.text = "月亮月亮你别睡，中秋佳节陪宝贝。天狗又把月亮吞了，找到天狗并把它们消灭，打开宝箱完成任务";
        }
        else if (GameInfo.GetTask() == 4)
        {
            t_Task.text = "天狗又把月亮吞了，可怜的嫦娥姐姐我们来救你了。找到天狗并把它们消灭，打开宝箱完成任务";
        }
    }

    //点击领取任务按钮
    public void OnButtonTask()
    {
        //设置已经领取任务
        GameObject.Find("GameManager").GetComponent<GameController>().Set_Task(true);
        //显示已经领取任务弹窗
        viewController.SetPanelActive(viewController.panel_GameMain, viewController.panel_Detail);
        viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.getTask);
    }
}