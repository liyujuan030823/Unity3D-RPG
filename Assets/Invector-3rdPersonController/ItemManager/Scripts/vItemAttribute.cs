using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace Invector.vItemManager
{
    [System.Serializable]
    public class vItemAttribute
    {
        public vItemAttributes name = 0;
        public int value = 0;
        public bool isBool;        
        public vItemAttribute(vItemAttributes name, int value)
        {
            this.name = name;
            this.value = value;
        }
    }

    public static class vItemAttributeHelper
    {
        //属性枚举的中文显示名（物品描述区会用到）
        public static string GetDisplayName(this vItemAttributes name)
        {
            switch (name)
            {
                case vItemAttributes.Health: return "生命值";
                case vItemAttributes.Stamina: return "体力";
                case vItemAttributes.Damage: return "伤害";
                case vItemAttributes.StaminaCost: return "体力消耗";
                case vItemAttributes.DefenseRate: return "防御率";
                case vItemAttributes.DefenseRange: return "防御范围";
                case vItemAttributes.AmmoCount: return "弹药数量";
                case vItemAttributes.MaxHealth: return "最大生命";
                case vItemAttributes.MaxStamina: return "最大体力";
                case vItemAttributes.SecundaryAmmoCount: return "副武器弹药";
                case vItemAttributes.SecundaryDamage: return "副武器伤害";
                default: return name.ToString();
            }
        }

        public static bool Contains(this List<vItemAttribute> attributes, vItemAttributes name)
        {
            var attribute = attributes.Find(at => at.name == name);
            return attribute != null;
        }

        public static vItemAttribute GetAttributeByType(this List<vItemAttribute> attributes, vItemAttributes name)
        {
            var attribute = attributes.Find(at => at.name == name);
            return attribute;
        }

        public static bool Equals(this vItemAttribute attributeA, vItemAttribute attributeB)
        {
            return attributeA.name == attributeB.name;
        }

        public static List<vItemAttribute> CopyAsNew(this List<vItemAttribute> copy)
        {
            var target = new List<vItemAttribute>();

            if (copy != null)
            {
                for (int i = 0; i < copy.Count; i++)
                {
                    vItemAttribute attribute = new vItemAttribute(copy[i].name, copy[i].value);
                    target.Add(attribute);
                }
            }
            return target;
        }
    }

}
