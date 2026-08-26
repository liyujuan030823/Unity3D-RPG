using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 创建玩家面板
/// </summary>
public class Panel_CreateAvatarView : MonoBehaviour
{
    [SerializeField] private Text t_Nickname;
    private GameViewController viewController;

    private void Start()
    {
        viewController = GameObject.Find("GameManager").GetComponent<GameViewController>();
    }

    //点击创建角色按钮
    public void OnButtonCreateAvatar()
    {
        GameInfo.SetNickName(t_Nickname.text);
        viewController.SetPanelActive(viewController.panel_GameReady, null);
    }
}