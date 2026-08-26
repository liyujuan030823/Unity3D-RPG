using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 游戏开始，自动漫游，检查是否已经创建角色，如果没有则创建
/// </summary>
public class GameStartController : MonoBehaviour
{
    [SerializeField] private GameObject obj_StartPos, obj_TargetPos, obj_BornPos;
    [SerializeField] private GameObject obj_Avatar1, obj_Avatar2, obj_Avatar3;
    private GameViewController viewController;
    private GameObject player;
    private bool b_MoveEnd;

    void Start()
    {
        viewController = GetComponent<GameViewController>();
        //如果玩家姓名为空，则视为还没有创建玩家，玩家级别初始化为1。禁用控制脚本，重命名
        if (GameInfo.GetNickName() == "" || GameInfo.GetNickName() == null)
        {
            GameInfo.SetLevel(1);
            GameInfo.SetCoin(100);
            GameInfo.SetTask(1);
            CreateAvatar(obj_Avatar1);
        }
        //如果角色已经被创建，根据级别初始化玩家角色。禁用控制脚本，重命名
        else
        {
            if (GameInfo.GetLevel() == 1) { CreateAvatar(obj_Avatar1); }
            else if (GameInfo.GetLevel() == 2) { CreateAvatar(obj_Avatar2); }
            else { CreateAvatar(obj_Avatar3); } // 等级为 0/3/4 时兜底使用三号角色
        }
    }

    void Update()
    {
        //如果已经移动到位
        if (b_MoveEnd) { return; }
        //没有到达目标点
        if (Vector3.Distance(obj_StartPos.transform.position, obj_TargetPos.transform.position) > 0.1f)
        {
            obj_StartPos.transform.position = Vector3.MoveTowards(obj_StartPos.transform.position, obj_TargetPos.transform.position, Time.deltaTime * 5);
        }
        //到达目标点
        else
        {
            //如果玩家昵称为空，则激活角色创建面板
            if (GameInfo.GetNickName() == "" || GameInfo.GetNickName() == null)
            {
                viewController.SetPanelActive(viewController.panel_CreateAvatar, null);
                b_MoveEnd = true;
            }
            //如果玩家昵称不为空
            else
            {
                viewController.SetPanelActive(viewController.panel_GameReady, null);
                b_MoveEnd = true;
            }
        }
    }

    //创建并初始化玩家实体
    void CreateAvatar(GameObject avatar)
    {
        player = Instantiate(avatar, obj_BornPos.transform.position, obj_BornPos.transform.rotation);
        //挂载锁敌系统（中键锁定，重复挂载自动跳过）
        if (player.GetComponent<LockOnSystem>() == null)
        {
            player.AddComponent<LockOnSystem>();
        }
        AvatarController avatarController = player.GetComponent<AvatarController>();
        if (avatarController != null)
        {
            avatarController.CanMove(false);
            avatarController.enabled = false;
        }
        Camera playerCamera = player.GetComponentInChildren<Camera>();
        if (playerCamera != null) { playerCamera.enabled = false; }
        if (obj_BornPos != null) { player.transform.parent = obj_BornPos.transform; }
    }
}
