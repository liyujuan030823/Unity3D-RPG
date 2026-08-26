using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MoveCamera : MonoBehaviour
{
    //private InputField account;
    //private InputField password;
    //private Button LoginButton;
    //private Camera mainCamera;
    //private float speed=5;
    //private float endPos=-95;
    //private bool isStartGame;
    //void Start()
    //{
    //    mainCamera = Camera.main;
    //    account=transform.Find("ButtonCointainer/account/InputField (Legacy)").GetComponent<InputField>();
    //    password=transform.Find("ButtonCointainer/password/InputField (Legacy)").GetComponent<InputField>();
    //    LoginButton=transform.Find("ButtonCointainer/LoginButton").GetComponent<Button>();
    //    LoginButton.onClick.AddListener(OnClickLoginButton);
    //}

    //private void OnClickLoginButton(){
    //    if (account.text=="123"&&password.text=="456")
    //    {
    //        isStartGame=true;
    //    }
    //}

    //// Update is called once per frame
    //void Update()
    //{
    //    if (isStartGame)
    //    {
    //        if (mainCamera.transform.position.x<endPos)
    //        {
    //            mainCamera.transform.Translate(Vector3.forward * speed * Time.deltaTime);
    //        }
    //        else{
    //            UnityEngine.SceneManagement.SceneManager.LoadScene(1);
    //        }
    //    }
    //}
}
