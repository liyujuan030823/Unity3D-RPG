using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Linq;
using UnityEngine.Events; 


using UnityEngine.SceneManagement;
public class LogIn : MonoBehaviour
{
    public InputField user; 
    public InputField password;

    public UnityEvent onIsEmpet;
    public UnityEvent DoesNotExist;
    public UnityEvent PassWordErr;

    [Tooltip("登录成功后显示的存档选择面板")]
    public SaveSelectPanel saveSelectPanel;

    [Tooltip("提示弹窗（可选，不填则自动查找场景中的 UI_Popup）")]
    public UI_Popup popup;

    void Start()
    {
        if (popup == null)
        {
            popup = FindPopup();
        }
        // 自动绑定登录按钮，避免场景里漏绑 OnClick 导致点击无任何反应
        BindLoginButton();
    }

    public void Login()
    {

        if (string.IsNullOrEmpty(user.text.Trim()) || string.IsNullOrEmpty( password.text.Trim()))
        { 
            ShowPopup("账号密码不能为空");
            onIsEmpet.Invoke();
            
            return; 
        }

        if (!UserMainGame.user.AllUserData.users.Any((a) => a.ID == user.text.Trim()))
        { 
            ShowPopup("用户名不存在或错误");
            DoesNotExist?.Invoke();
           return ;
        }


        if (UserMainGame.user.AllUserData.users.Any((a) => a.ID == user.text.Trim() && a.PassWard == password.text.Trim()))
        {

            var users=UserMainGame.user.AllUserData.users.Where((a) => a.ID == user.text.Trim() && a.PassWard == password.text.Trim()).ToList();

            UserMainGame.user.currentUser = users[0];

            // 绑定当前账号的第 1 个槽位存档，后续 GameInfo 读写都落到该账号该槽位的独立文件
            SaveManager.SetCurrentUser(users[0].ID, 0);

            //老账号如果没同步过昵称，登录时补上，保证左上角名字正确显示
            // 只有槽位0存在存档时同步，避免给无存档的新账号凭空创建一个存档文件
            if (!string.IsNullOrEmpty(users[0].name) && SaveManager.HasSlot(users[0].ID, 0))
            {
                GameInfo.SetNickName(users[0].name);
            }

            // 登录成功后不直接跳场景，改为显示存档选择面板
            if (saveSelectPanel != null)
            {
                saveSelectPanel.Show();
            }
            else
            {
                Debug.LogError("LogIn: 未关联 SaveSelectPanel，无法显示存档选择面板");
            }

        }
        else { 
  
            ShowPopup("密码错误");
            PassWordErr?.Invoke();
            return ; 
        }

    }

    /// <summary>
    /// 显示提示弹窗（不依赖场景里 UnityEvent 是否接线，保证登录失败提示一定可见）
    /// </summary>
    private void ShowPopup(string message)
    {
        if (popup == null)
        {
            popup = FindPopup();
        }
        if (popup != null)
        {
            popup.Open(message);
            if (!popup.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("LogIn: 弹窗 " + popup.name + " 调用了 Open 但仍不可见，父级链：" + GetParentPath(popup.transform));
                ShowFallbackPopup(message);
            }
        }
        else
        {
            Debug.LogWarning("LogIn: 未找到 UI_Popup，改用内置弹窗显示：" + message);
            ShowFallbackPopup(message);
        }
    }

    // 内置兜底弹窗（场景弹窗不可用时保证提示一定显示）
    private GameObject fallbackPopupRoot;

    private void ShowFallbackPopup(string message)
    {
        if (fallbackPopupRoot == null)
        {
            fallbackPopupRoot = CreateFallbackPopup();
        }
        Text t = fallbackPopupRoot.GetComponentInChildren<Text>(true);
        if (t != null) { t.text = message; }
        fallbackPopupRoot.SetActive(true);
        fallbackPopupRoot.transform.SetAsLastSibling();
    }

    /// <summary>
    /// 创建内置弹窗：全屏半透明遮罩 + 居中提示文字，独立 Canvas 排最上层，点击遮罩关闭。
    /// </summary>
    private GameObject CreateFallbackPopup()
    {
        GameObject root = new GameObject("LoginPopupCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 半透明全屏背景（点击关闭）
        GameObject bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        Image bgImg = bg.GetComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0.6f);
        bgImg.raycastTarget = true;
        EventTrigger bgTrigger = bg.AddComponent<EventTrigger>();
        EventTrigger.Entry clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        clickEntry.callback.AddListener((data) => root.SetActive(false));
        bgTrigger.triggers.Add(clickEntry);

        // 中央面板
        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        RectTransform panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(520f, 180f);
        panelRt.anchoredPosition = Vector2.zero;
        Image panelImg = panel.GetComponent<Image>();
        panelImg.color = new Color(0.16f, 0.16f, 0.2f, 0.95f);
        panelImg.raycastTarget = true;

        // 提示文字（中文字体）
        GameObject msgObj = new GameObject("Msg", typeof(RectTransform), typeof(Text));
        msgObj.transform.SetParent(panel.transform, false);
        RectTransform msgRt = msgObj.GetComponent<RectTransform>();
        msgRt.anchorMin = new Vector2(0.5f, 0.5f);
        msgRt.anchorMax = new Vector2(0.5f, 0.5f);
        msgRt.sizeDelta = new Vector2(480f, 120f);
        msgRt.anchoredPosition = Vector2.zero;
        Text msg = msgObj.GetComponent<Text>();
        msg.font = GetChineseFont();
        msg.fontSize = 26;
        msg.alignment = TextAnchor.MiddleCenter;
        msg.color = Color.white;
        msg.supportRichText = false;
        msg.raycastTarget = false;

        root.SetActive(false);
        return root;
    }

    private static Font GetChineseFont()
    {
        Font f = Resources.Load<Font>("HGXK_CNKI");
        if (f == null) { f = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 26); }
        if (f == null) { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        return f;
    }

    /// <summary>
    /// 自动把登录按钮（名字或文字含 Login/登录）的 OnClick 绑定到 Login()。
    /// 已绑定时重复绑定会调用两次 Login，但校验逻辑幂等，无副作用。
    /// </summary>
    private void BindLoginButton()
    {
        Button[] buttons = Object.FindObjectsOfType<Button>(true);
        foreach (Button b in buttons)
        {
            if (b == null) { continue; }
            if (b.name.Contains("Login") || b.name.Contains("登录"))
            {
                b.onClick.AddListener(Login);
                return;
            }
        }
        foreach (Button b in buttons)
        {
            if (b == null) { continue; }
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null && (t.text.Contains("登录") || t.text.Contains("Login")))
            {
                b.onClick.AddListener(Login);
                return;
            }
        }
        Debug.LogWarning("LogIn: 未找到登录按钮，请确认登录按钮 OnClick 已绑定 LogIn.Login()");
    }

    private static string GetParentPath(Transform t)
    {
        string path = t != null ? t.name : "null";
        Transform p = t != null ? t.parent : null;
        while (p != null)
        {
            path = p.name + " / " + path;
            p = p.parent;
        }
        return path;
    }

    /// <summary>
    /// 查找场景中的提示弹窗（优先找已绑定 popupText 的，避免空引用）
    /// </summary>
    private static UI_Popup FindPopup()
    {
        UI_Popup[] popups = Object.FindObjectsOfType<UI_Popup>(true);
        foreach (UI_Popup p in popups)
        {
            if (p != null && p.popupText != null)
            {
                return p;
            }
        }
        return popups.Length > 0 ? popups[0] : null;
    }
}
