using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(fileName = "NewProp", menuName = "GameProp/Prop")]
public class Prop : ScriptableObject
{
    public string propname;
    public Sprite Icon;
    public string Description;
    public int Count;
    public int MaximumStack;



    // 复制道具数据（用于新建堆叠道具时的深拷贝）
    public Prop CloneProp()
    {
        Prop newProp = CreateInstance<Prop>();
        newProp.propname = this.propname;
        newProp.Icon = this.Icon;
        newProp.Description = this.Description;
        newProp.Count = this.Count;
        newProp.MaximumStack = this.MaximumStack;
        return newProp;
    }
}
