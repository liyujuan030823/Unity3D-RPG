using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PropObject : MonoBehaviour
{
    
    public Prop  prop;

    public void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Player")
        {
            if (InventorySystem.API != null && prop != null)
            {
                InventorySystem.API.addPropAndUpdate(prop);
            }
            Destroy(gameObject); 
        }
        
    }
}
