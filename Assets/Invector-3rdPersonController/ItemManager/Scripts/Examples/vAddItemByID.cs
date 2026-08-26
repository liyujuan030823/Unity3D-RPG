using UnityEngine;
using System.Collections;
using UnityEngine.Events;
namespace Invector.vItemManager
{
    public class vAddItemByID : MonoBehaviour
    {
        public int id, amount;
        public bool autoEquip;
        public bool destroyAfter;
        [Tooltip("是否记录到存档（拾取后本局/进游戏不再出现）")] public bool persistent = true;

        [Header("存档设置")]
        [Tooltip("唯一标识（手动设置，如 longsword_01）；留空则用 名称+位置 自动生成")]
        public string dropUniqueId;

        public UnityEvent<int> onAddItem;

        /// <summary>
        /// Simple example on how to add one or more items into the inventory using code
        /// You can also auto equip the item if it's a MeleeWeapon Type
        /// </summary>
        /// <param name="other"></param>
        void Awake()
        {
            // 未手动设置唯一标识时，用 名称+位置 兜底（对象不移动时稳定）
            if (string.IsNullOrEmpty(dropUniqueId))
            {
                dropUniqueId = gameObject.name + "@" + transform.position.ToString("F2");
            }
        }

        /// <summary>
        /// 已拾取过则本局不再出现。
        /// </summary>
        void Start()
        {
            if (persistent && IsAlreadyPicked())
            {
                Debug.Log("vAddItemByID: 已拾取过 " + dropUniqueId + "，隐藏掉落物");
                Destroy(gameObject);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
                if (persistent && IsAlreadyPicked())
                {
                    Destroy(gameObject);
                    return;
                }

                var itemManager = other.gameObject.GetComponent<vItemManager>();
                if (itemManager)
                {
                    var reference = new ItemReference(id);
                    reference.amount = amount;
                    reference.autoEquip = autoEquip;
                    itemManager.AddItem(reference);
                    onAddItem.Invoke(id);
                }

                if (persistent) { RecordPickup(); }

                if (destroyAfter) Destroy(gameObject);
            }
        }

        private bool IsAlreadyPicked()
        {
            if (!persistent) { return false; }
            PlayerSaveData data = SaveManager.Data;
            return data != null && !string.IsNullOrEmpty(dropUniqueId) && data.pickedUpDropIds.Contains(dropUniqueId);
        }

        private void RecordPickup()
        {
            if (!persistent) { return; }
            if (string.IsNullOrEmpty(dropUniqueId)) { return; }

            PlayerSaveData data = SaveManager.Data;
            if (data == null) { return; }

            if (!data.pickedUpDropIds.Contains(dropUniqueId))
            {
                data.pickedUpDropIds.Add(dropUniqueId);
                SaveManager.Save();
            }
        }
    }
}

