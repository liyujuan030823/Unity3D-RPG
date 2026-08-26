using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 答题界面，单项选择题
/// </summary>
public class Panel_DaTiView : MonoBehaviour
{
    private GameViewController viewController;
    [SerializeField] private GameObject[] panel_Question;
    //题目候选答案列表，所选答案索引与正确答案索引相同则正确
    [SerializeField] private Toggle[] tog_Question0, tog_Question1;
    //正确答案索引，例如每道题 4 个选项，正确索引为 [0, 1]
    [SerializeField] private int[] i_Answer;
    //每道题是否正确（与题目一一对应，避免上一道题的结果被覆盖）
    private bool[] b_IsRight;
    //程序内部批量修改选项时置位，避免误判用户主动取消
    private bool b_UpdatingToggles;

    void Awake()
    {
        viewController = GameObject.Find("GameManager").GetComponent<GameViewController>();
        InitQuestions();
    }

    void OnEnable()
    {
        ResetQuestions();
    }

    //只初始化一次，避免每次激活面板时重复注册监听
    private void InitQuestions()
    {
        if (b_IsRight != null) { return; }
        int questionCount = i_Answer != null ? Mathf.Min(i_Answer.Length, 2) : 2;
        b_IsRight = new bool[questionCount];
        Questions(tog_Question0, 0);
        Questions(tog_Question1, 1);
    }

    //每次打开面板时清空选择与结果
    private void ResetQuestions()
    {
        if (b_IsRight == null) { InitQuestions(); }
        for (int i = 0; i < b_IsRight.Length; i++) { b_IsRight[i] = false; }

        b_UpdatingToggles = true;
        SetTogglesOff(tog_Question0);
        SetTogglesOff(tog_Question1);
        b_UpdatingToggles = false;
    }

    private void SetTogglesOff(Toggle[] toggles)
    {
        if (toggles == null) { return; }
        foreach (Toggle t in toggles)
        {
            if (t != null) { t.isOn = false; }
        }
    }

    //点击单选按钮：选中的选项、题目索引、是否选中、选项索引
    void OnClickAnswerToggle(Toggle tog, int questionIndex, bool isOn, int answerIndex)
    {
        if (b_IsRight == null || questionIndex < 0 || questionIndex >= b_IsRight.Length) { return; }

        if (!isOn)
        {
            //用户主动取消选择时视为未作答（程序互斥置灰期间的回调会被忽略）
            if (!b_UpdatingToggles) { b_IsRight[questionIndex] = false; }
            return;
        }

        //同一道题内互斥：勾选当前项时取消其他选项
        Toggle[] toggles = questionIndex == 0 ? tog_Question0 : tog_Question1;
        b_UpdatingToggles = true;
        if (toggles != null)
        {
            foreach (Toggle t in toggles)
            {
                if (t != null && t != tog) { t.isOn = false; }
            }
        }
        b_UpdatingToggles = false;

        b_IsRight[questionIndex] = (i_Answer != null && questionIndex < i_Answer.Length && answerIndex == i_Answer[questionIndex]);
    }

    //答题选项监听方法：某一道题目的选项列表、题目索引
    void Questions(Toggle[] togQuestion, int questionIndex)
    {
        if (togQuestion == null) { return; }
        for (int i = 0; i < togQuestion.Length; i++)
        {
            Toggle tog = togQuestion[i];
            if (tog == null) { continue; }
            int index = i;
            tog.onValueChanged.AddListener((bool isOn) => OnClickAnswerToggle(tog, questionIndex, isOn, index));
        }
    }

    //选择显示哪一道题目
    public void SetQuestionActive(int index)
    {
        if (panel_Question == null) { return; }
        for (int i = 0; i < panel_Question.Length; i++)
        {
            if (panel_Question[i]) { panel_Question[i].SetActive(false); }
        }
        if (index >= 0 && index < panel_Question.Length && panel_Question[index])
        {
            panel_Question[index].SetActive(true);
        }
    }

    //点击提交答案按钮
    public void OnButtonAnswer()
    {
        viewController.SetPanelActive(viewController.panel_GameMain, viewController.panel_Detail);

        //所有题目都答对才算通过
        bool result = b_IsRight != null && b_IsRight.Length > 0;
        if (result)
        {
            foreach (bool right in b_IsRight)
            {
                if (!right) { result = false; break; }
            }
        }

        if (result)
        {
            //点亮灯笼
            GameObject.Find("GameManager").GetComponent<GameController>().OpenLamp(true);
            //随机获得奖励
            int i = Random.Range(0, 4);
            if (i == 0)
            {
                GameObject.Find("Player").GetComponent<AvatarController>().GetItem(ConstString.item_HP);
                viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.get_ItemHP);
            }
            else if (i == 1)
            {
                GameObject.Find("Player").GetComponent<AvatarController>().GetItem(ConstString.item_MP);
                viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.get_ItemMP);
            }
            else if (i == 2)
            {
                GameObject.Find("Player").GetComponent<AvatarController>().GetItem(ConstString.item_Attack);
                viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.get_ItemAttack);
            }
            else if (i == 3)
            {
                GameObject.Find("Player").GetComponent<AvatarController>().GetItem(ConstString.item_Magic);
                viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.get_ItemMagic);
            }
        }
        else
        {
            viewController.panel_Detail.GetComponent<Panel_DetailView>().SetDetail((int)Detail.answerWrong);
        }
    }
}
