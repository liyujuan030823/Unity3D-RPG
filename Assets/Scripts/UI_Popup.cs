using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class UI_Popup : MonoBehaviour
{
    public Text popupText; 

    public void Open(string info)
    {
        // 防御：场景里没绑 popupText 时自动找子级 Text，避免空引用导致弹窗不显示
        if (popupText == null)
        {
            popupText = GetComponentInChildren<Text>(true);
        }
        if (popupText != null)
        {
            popupText.text = info;
        }
        else
        {
            Debug.LogWarning("UI_Popup: " + name + " 没有可用的 Text，弹窗内容无法显示");
        }

        gameObject.SetActive(true);

        // 提到同级最上层，避免被登录面板的背景/其它 UI 盖住
        transform.SetAsLastSibling();

        // 若弹窗有独立 Canvas，抬到最高排序，保证显示在最前面
        Canvas ownCanvas = GetComponent<Canvas>();
        if (ownCanvas != null)
        {
            ownCanvas.sortingOrder = 30000;
        }
        // 若弹窗没有独立 Canvas，把所在的父级 Canvas 抬到最高排序，避免被登录面板盖住
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            parentCanvas.sortingOrder = Mathf.Max(parentCanvas.sortingOrder, 30000);
        }
    }




}
