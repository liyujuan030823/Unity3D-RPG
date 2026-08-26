using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using UnityEngine.Events;

namespace Invector.vItemManager
{
    using vCharacterController;
    public delegate void ItemSlotEvent(vItemSlot item);
    public class vItemSlot : MonoBehaviour, IPointerClickHandler, ISelectHandler, IDeselectHandler, ISubmitHandler, IPointerEnterHandler, IPointerExitHandler
    {       
        public Image icon;
        public Image blockIcon;
        public Image checkIcon;
        public Text amountText;        
        public vItem item;
        public bool isValid = true;
        [HideInInspector]
        public bool isChecked;        
        public ItemSlotEvent onSubmitSlotCallBack, onSelectSlotCallBack, onDeselectSlotCallBack;
        Color color = Color.white;
        public OnHandleItemEvent onAddItem, onRemoveItem;

        public void Start()
        {
            SetValid(isValid);
            CheckItem(false);
            //初始化空槽位时不渲染 icon，避免预制体默认的白色方块
            UpdateIconVisibility();
        }

        void LateUpdate()
        {
            //每帧强制保持：空槽位或没有图标的道具不渲染 icon
            UpdateIconVisibility();
            if (item != null && this.gameObject.activeSelf)
            {
                if (item.stackable)
                    amountText.text = item.amount.ToString();
                else
                    amountText.text = "";
            }
        }

        //空槽位/无图标道具：禁用 icon 渲染（防止 Image 无 Sprite 时显示白色方块）
        protected virtual void UpdateIconVisibility()
        {
            if (icon == null) { return; }
            icon.enabled = (item != null && item.icon != null);
        }

        public virtual void CheckItem(bool value)
        {
            isChecked = value;
            if (checkIcon)
            {
                checkIcon.gameObject.SetActive(isChecked);
            }
        }

        public virtual void SetValid(bool value)
        {
            isValid = value;
            Selectable sectable = GetComponent<Selectable>();
            if (sectable)
                sectable.interactable = value;
            if (blockIcon == null) return;
            blockIcon.color = value ? Color.clear : Color.white;
            blockIcon.SetAllDirty();
            isValid = value;
        }

        public virtual void AddItem(vItem item)
        {
            if (item != null)
            {
                onAddItem.Invoke(item);
                this.item = item;
                if (icon != null)
                {
                    icon.sprite = item.icon;
                    color.a = 1;
                    icon.color = color;
                    UpdateIconVisibility();
                }
                if (item.stackable)
                    amountText.text = item.amount.ToString();
                else
                    amountText.text = "";

            }
            else RemoveItem();
            //if(icon)
            //    icon.SetAllDirty();
        }

        public virtual void RemoveItem()
        {
            onRemoveItem.Invoke(item);
            color.a = 0;
            if (icon != null)
            {
                icon.color = color;
                icon.sprite = null;
                UpdateIconVisibility();
            }
            this.item = null;
            amountText.text = "";
            if (icon != null) { icon.SetAllDirty(); }
        }      

        public virtual bool isOcupad()
        {
            return item != null;
        }

        public virtual void OnSelect(BaseEventData eventData)
        {
            if (onSelectSlotCallBack != null)
                onSelectSlotCallBack(this);
        }

        public virtual void OnDeselect(BaseEventData eventData)
        {
            if (onDeselectSlotCallBack != null)
                onDeselectSlotCallBack(this);
        }

        public virtual void OnSubmit(BaseEventData eventData)
        {
            if (isValid)
                if (onSubmitSlotCallBack != null)
                    onSubmitSlotCallBack(this);
        }

        public virtual void OnPointerEnter(PointerEventData eventData)
        {
            if(vInput.instance.inputDevice == InputDevice.MouseKeyboard)
            {
                EventSystem.current.SetSelectedGameObject(this.gameObject);
                if (onSelectSlotCallBack != null)
                    onSelectSlotCallBack(this);
            }            
        }

        public virtual void OnPointerExit(PointerEventData eventData)
        {
            if (vInput.instance.inputDevice == InputDevice.MouseKeyboard)
            {
                if (onDeselectSlotCallBack != null)
                    onDeselectSlotCallBack(this);
            }
        }

        public virtual void OnPointerClick(PointerEventData eventData)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (vInput.instance.inputDevice == InputDevice.Mobile)
#else
            if (vInput.instance.inputDevice == InputDevice.MouseKeyboard)
#endif
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                {
                    if (isValid)
                        if (onSubmitSlotCallBack != null)
                            onSubmitSlotCallBack(this);
                }                   
            }
        }
    }
}

