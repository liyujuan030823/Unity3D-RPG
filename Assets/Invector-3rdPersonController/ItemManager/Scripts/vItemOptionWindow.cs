using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Invector.vItemManager
{
    public class vItemOptionWindow : MonoBehaviour
    {
        public Button useItemButton;
        public List<vItemType> itemsCanBeUsed = new List<vItemType>() { vItemType.Consumable };

        public virtual void EnableOptions(vItemSlot slot)
        {
            if (slot ==null || slot.item==null) return;
            if (useItemButton != null)
                useItemButton.interactable = itemsCanBeUsed.Contains(slot.item.type);
            //把选项按钮的英文文字（预制体静态文本）运行时统一改为中文
            LocalizeOptionButtons();
        }        

        //USE/DROP/DESTROY/CANCEL -> 使用/丢弃/销毁/取消（按当前文字匹配，安全不误改）
        private void LocalizeOptionButtons()
        {
            //从整棵根节点查找，确保无论本组件挂在 OptionPanel 的哪一层都能找到按钮
            Button[] buttons = transform.root.GetComponentsInChildren<Button>(true);
            if (buttons == null) { return; }
            foreach (Button button in buttons)
            {
                if (button == null) { continue; }
                Text label = button.GetComponentInChildren<Text>(true);
                if (label == null) { continue; }

                switch (label.text.Trim().ToUpperInvariant())
                {
                    case "USE": label.text = "使用"; break;
                    case "DROP": label.text = "丢弃"; break;
                    case "DESTROY": label.text = "销毁"; break;
                    case "CANCEL": label.text = "取消"; break;
                }
            }
        }
    }
}

