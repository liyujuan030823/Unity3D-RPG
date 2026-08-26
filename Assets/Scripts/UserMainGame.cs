using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UserMainGame : MonoBehaviour
{

    public static UserMainGame user;
    public UserGameData AllUserData;
    public User currentUser;
    
 

    private void Awake()
    {
        //防止场景中重复挂载导致两个单例
        if (user != null && user != this)
        {
            Destroy(gameObject);
            return;
        }
        user = this;
        DontDestroyOnLoad(gameObject);

        if (AllUserData == null)
        {
            Debug.LogError("UserMainGame: 未在 Inspector 中指定 AllUserData (UserGameData)");
            return;
        }
        AllUserData.LoadFromJson();
    }
    // Start is called before the first frame update
    void Start()
    {
        
    }
    // Update is called once per frame
    void Update()
    {
        
    }
}
