using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class charaterCreation : MonoBehaviour
{
  
    public List<GameObject> CharacterLibrary = new List<GameObject>();
    public int Index=0;
    public InputField Gamename;
    public UnityEvent GameNameIsEmpet;

    public void Update()
    {
        if (CharacterLibrary == null) { return; }
        foreach (GameObject character in CharacterLibrary)
        {
            if (CharacterLibrary.IndexOf(character) == Index)
            {

                character.SetActive(true);

            }
            else {
                character.SetActive(false);
            }
        }
    }

    public void Left()
    {
        if (Index == 0)
        {
            Index = CharacterLibrary.Count - 1;
        }
        else {

            Index--;
        }
    }

    public void Right()
    {
        if (Index >= CharacterLibrary.Count-1)
        {
            Index =0;
        }
        else
        {

            Index++;
        }
    }

    public void CrateUser()
    {
        if (Gamename == null || string.IsNullOrEmpty(Gamename.text.Trim()))
        {

            GameNameIsEmpet?.Invoke();
            return ;
        }

        if (UserMainGame.user == null || UserMainGame.user.currentUser == null)
        {
            Debug.LogError("当前没有登录用户，无法创建角色");
            return;
        }

        UserMainGame.user.currentUser.isHas = true;
        UserMainGame.user.currentUser.CharacterID=Index; 
        UserMainGame.user.currentUser.name = Gamename.text.Trim();
        // 确保进度存档已绑定到当前账号的当前槽位，防止直接进入该场景时写错/无法保存
        SaveManager.SetCurrentUser(UserMainGame.user.currentUser.ID, SaveManager.CurrentSlotIndex);
        //同步昵称到玩家进度存档（左上角名字显示读的是 GameInfo）
        GameInfo.SetNickName(Gamename.text.Trim());
        //持久化账号数据，否则重启后 isHas/CharacterID/name 全部丢失
        UserMainGame.user.AllUserData.SaveToJson();
        SceneManager.LoadScene(2);
    }
}
