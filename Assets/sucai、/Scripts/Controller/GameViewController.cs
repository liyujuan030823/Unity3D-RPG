using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 视图管理器，用来全局管理所要显示的面板
/// </summary>
public class GameViewController : MonoBehaviour
{
    //所要显示的面板
    public GameObject panel_CreateAvatar, panel_GameReady, panel_GameMain, panel_Task, panel_DaTi, panel_Detail;
    public GameObject panel_Hurt, panel_Exit, panel_Die, panel_Win, panel_MapTask;

    //设置了两个可以同时显示的面板，如果只需要显示一个，则第二个填"null"
    public void SetPanelActive(GameObject panel1, GameObject panel2)
    {
        //将全部面板隐藏
        if (panel_CreateAvatar) { panel_CreateAvatar.SetActive(false); }
        if (panel_GameReady) { panel_GameReady.SetActive(false); }
        if (panel_GameMain) { panel_GameMain.SetActive(false); }
        if (panel_Task) { panel_Task.SetActive(false); }
        if (panel_Detail) { panel_Detail.SetActive(false); }
        if (panel_DaTi) { panel_DaTi.SetActive(false); }
        if (panel_Hurt) { panel_Hurt.SetActive(false); }
        if (panel_Exit) { panel_Exit.SetActive(false); }
        if (panel_Die) { panel_Die.SetActive(false); }
        if (panel_Win) { panel_Win.SetActive(false); }
        if (panel_MapTask) { panel_MapTask.SetActive(false); }

        //激活面板
        if (panel1 != null) { panel1.SetActive(true); }
        if (panel2 != null) { panel2.SetActive(true); }
    }
}