using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 完成任务界面，自动跳转到新手村
/// </summary>
public class Panel_WinView : MonoBehaviour
{
    [SerializeField] private string s_Scene;

    private void OnEnable()
    {
        StartCoroutine(SceneJump());
    }

    IEnumerator SceneJump()
    {
        yield return new WaitForSeconds(3);
        // 任务上限为 4，完成最后一关后不再递增，避免无限循环
        if (GameInfo.GetTask() < 4)
        {
            GameInfo.SetTask(GameInfo.GetTask() + 1);
        }
        if (string.IsNullOrEmpty(s_Scene))
        {
            Debug.LogError("Panel_WinView: 未配置返回场景 s_Scene");
        }
        else
        {
            SceneManager.LoadScene(s_Scene);
        }
    }
}
