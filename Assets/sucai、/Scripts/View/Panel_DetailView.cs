using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 答题、领取任务结果
/// </summary>
public class Panel_DetailView : MonoBehaviour
{
    [SerializeField] private Text t_Detail;

    private void OnEnable()
    {
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            player.GetComponent<AvatarController>().CanMove(true);
        }
        CancelInvoke("HidePanel");
        Invoke("HidePanel", 5);
    }

    //隐藏面板
    void HidePanel()
    {
        gameObject.SetActive(false);
    }

    //设置显示结果文字
    public void SetDetail(int detail)
    {
        //领取任务
        if (detail == (int)Detail.getTask) { t_Detail.text = "已经领取任务，请出发"; }
        //消灭天狗获得奖励
        else if (detail == (int)Detail.doneTask0) { t_Detail.text = "火车不是推的，牛皮不是吹的。您已消灭天狗，获得升级"; }
        else if (detail == (int)Detail.doneTask1) { t_Detail.text = "天狗们已被挫骨扬灰，月亮安全了。获得升级"; }
        //回答问题，获得小道具奖励弹窗
        else if (detail == (int)Detail.answerWrong) { t_Detail.text = "回答错误，请再接再厉"; }
        else if (detail == (int)Detail.get_ItemHP) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “血量药水” 可增加血量，已存入背包"; }
        else if (detail == (int)Detail.get_ItemMP) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “体力药水” 可增加体力，已存入背包"; }
        else if (detail == (int)Detail.get_ItemAttack) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “攻击力药水” 可增加攻击力，已存入背包"; }
        else if (detail == (int)Detail.get_ItemMagic) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “魔法力药水” 可增加魔法攻击力，已存入背包"; }
        else if (detail == (int)Detail.get_ItemATKDefense) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “攻击力抵抗药水” 可增加抵抗力，已存入背包"; }
        else if (detail == (int)Detail.get_ItemMGDefense) { t_Detail.text = "回答正确，点亮灯笼，并奖励 “魔法力抵抗药水” 可增加魔抗力，已存入背包"; }
        //使用小道具弹窗
        else if (detail == (int)Detail.use_ItemHP) { t_Detail.text = "您使用了 “血量药水” 已增加血量"; }
        else if (detail == (int)Detail.use_ItemMP) { t_Detail.text = "您使用了 “体力药水” 已增加体力"; }
        else if (detail == (int)Detail.use_ItemAttack) { t_Detail.text = "您使用了 “攻击力药水” 已增加攻击力"; }
        else if (detail == (int)Detail.use_ItemMagic) { t_Detail.text = "您使用了 “魔法力药水” 已增加魔法攻击力"; }
        else if (detail == (int)Detail.use_ItemATKDefense) { t_Detail.text = "您使用了 “攻击力抵抗药水” 已增加抵抗力"; }
        else if (detail == (int)Detail.use_ItemMGDefense) { t_Detail.text = "您使用了 “魔法力抵抗药水” 已增加魔抗力"; }
    }
}
