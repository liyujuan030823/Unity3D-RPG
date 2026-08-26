using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Linq;
public class Register : MonoBehaviour
{

    public InputField user;
    public InputField password1; 
    public InputField password2;
    public UnityEvent InPutdataErr;
    public UnityEvent OnpasswordErr;
    public UnityEvent AlreadyExists;
    public UnityEvent OnRegisterSuccess;
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    } 


    public void OnRegisterok()
    {
        if (string.IsNullOrEmpty(user.text.Trim()) || string.IsNullOrEmpty(password1.text.Trim()) || string.IsNullOrEmpty( password2.text.Trim()))
        {
            InPutdataErr?.Invoke();
            return;
        }

        if (password1.text.Trim() != password2.text.Trim())
        {

          OnpasswordErr?.Invoke();
            return ;
        }

        if (UserMainGame.user.AllUserData.users.Any((a) => a.ID == user.text.Trim()))
        {
            AlreadyExists?.Invoke(); 
            return ;
        }

        UserMainGame.user.AllUserData.users.Add(new User(user.text.Trim(),password1.text.Trim()));
           OnRegisterSuccess?.Invoke();

        UserMainGame.user.AllUserData.SaveToJson();
    }

}
