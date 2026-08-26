using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 游戏全局控制器
/// </summary>
public class GameController : MonoBehaviour
{
    [SerializeField] private GameObject obj_BornPos, camera_Map;//玩家出生点，小地图摄像机
    [SerializeField] private GameObject obj_Avatar1, obj_Avatar2, obj_Avatar3;//玩家不同角色预制体
    [SerializeField] private GameObject[] obj_Lamp;//场景中灯笼
    [SerializeField] private string s_Scene0, s_Scene1, s_Scene2, s_Scene3;//要跳转至的场景
    private GameObject player;//玩家
    private bool b_GetTask;//是否领已经取任务表示

    void Start()
    {
        //创建角色
        if (GameInfo.GetLevel() == 1) { CreateAvatar(obj_Avatar1); }
        else if (GameInfo.GetLevel() == 2) { CreateAvatar(obj_Avatar2); }
        else { CreateAvatar(obj_Avatar3); } // 等级为 0/3/4 时兜底使用三号角色
    }

    void Update()
    {
        if (player == null || camera_Map == null) { return; }
        //使地图摄像机与玩家同步
        camera_Map.transform.position = new Vector3(player.transform.position.x, player.transform.position.y + 20, player.transform.position.z);
    }

    //创建并初始化玩家实体
    void CreateAvatar(GameObject avatar)
    {
        player = Instantiate(avatar, obj_BornPos.transform.position, obj_BornPos.transform.rotation);
        player.name = "Player";
        //挂载锁敌系统（中键锁定，重复挂载自动跳过）
        if (player.GetComponent<LockOnSystem>() == null)
        {
            player.AddComponent<LockOnSystem>();
        }
    }

    //点亮、关闭花灯
    public void OpenLamp(bool open)
    {
        if (obj_Lamp.Length == 0) { return; }
        if (open)
        {
            for(int i = 0; i < obj_Lamp.Length; i++)
            {
                obj_Lamp[i].GetComponent<Light>().enabled = true;
            }
        }
        else
        {
            for (int i = 0; i < obj_Lamp.Length; i++)
            {
                obj_Lamp[i].GetComponent<Light>().enabled = false;
            }
        }
    }

    //设置获取任务
    public void Set_Task(bool task)
    {
        b_GetTask = task;
    }

    //读取是否领取任务
    public bool Get_Task()
    {
        return b_GetTask;
    }

    //跳转场景
    public void JumpScene()
    {
        if (GameInfo.GetTask() == 1)
        {
            SceneManager.LoadScene(s_Scene0);
        }
        else if (GameInfo.GetTask() == 2)
        {
            SceneManager.LoadScene(s_Scene1);
        }
        else if (GameInfo.GetTask() == 3)
        {
            SceneManager.LoadScene(s_Scene2);
        }
        else if (GameInfo.GetTask() == 4)
        {
            SceneManager.LoadScene(s_Scene3);
        }
    }
}
