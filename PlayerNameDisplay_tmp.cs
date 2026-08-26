using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 显示玩家角色名字 - 显示在左上角
/// </summary>
public class PlayerNameDisplay : MonoBehaviour
{
    [Header("角色名字显示")]
    [SerializeField] private Text text_PlayerName;
    [Tooltip("可显示中文的字体（普通 Font 类型，如 素材/Fonts/HGXK_CNKI）：拖到这里即可，代码会自动同时用于 TMP 文本；不指定则尝试系统字体")]
    [SerializeField] private Font chineseFont;
    [Tooltip("可选：TMP 专用字体资产（TMP_FontAsset 类型）。不指定时，代码会用上面的中文字体在运行时创建")]
    [SerializeField] private TMP_FontAsset tmpChineseFont;
    private TextMeshProUGUI tmp_PlayerName;
    private static Font fallbackChineseFont;
    private static TMP_FontAsset fallbackTmpChineseFont;
    
    void Start()
    {
        // 如果没有指定Text组件，尝试从当前对象获取
        if (text_PlayerName == null)
        {
            text_PlayerName = GetComponent<Text>();
        }
        if (tmp_PlayerName == null)
        {
            tmp_PlayerName = GetComponent<TextMeshProUGUI>();
        }
        
        // 更新角色名字
        UpdatePlayerName();
    }
    
    /// <summary>
    /// 更新角色名字显示
    /// </summary>
    public void UpdatePlayerName()
    {
        string playerName = GameInfo.GetNickName();
        // 如果角色名为空，显示默认文本
        if (string.IsNullOrEmpty(playerName))
        {
            playerName = "未命名角色";
        }

        if (text_PlayerName == null)
        {
            text_PlayerName = GetComponent<Text>();
        }
        if (text_PlayerName != null)
        {
            text_PlayerName.font = GetChineseFont(); // 切换为可显示中文的字体
            text_PlayerName.text = playerName;
        }

        if (tmp_PlayerName == null)
        {
            tmp_PlayerName = GetComponent<TextMeshProUGUI>();
        }
        if (tmp_PlayerName != null)
        {
            tmp_PlayerName.font = GetTmpChineseFont(); // TMP 需要 TMP_FontAsset，才能显示中文
            tmp_PlayerName.text = playerName;
        }
    }

    /// <summary>
    /// 获取可显示中文的字体：
    /// 1) Inspector 指定的 Chinese Font；
    /// 2) Resources 里的中文字体 HGXK_CNKI（放在纯英文路径 Assets/Fonts/Resources 下，
    ///    避免 TMP 的 FontEngine 因中文路径"素材"无法打开字体文件）；
    /// 3) 系统自带中文字体（微软雅黑/黑体/宋体等）兜底。
    /// </summary>
    private Font GetChineseFont()
    {
        if (chineseFont != null) { return chineseFont; }

        Font resourcesFont = Resources.Load<Font>("HGXK_CNKI");
        if (resourcesFont != null) { return resourcesFont; }

        if (fallbackChineseFont == null)
        {
            string[] fontNames = { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "SimSun", "宋体", "PingFang SC", "WenQuanYi Micro Hei" };
            foreach (string fontName in fontNames)
            {
                try
                {
                    Font font = Font.CreateDynamicFontFromOSFont(fontName, 16);
                    if (font != null)
                    {
                        fallbackChineseFont = font;
                        break;
                    }
                }
                catch (System.Exception) { /* 某个系统字体不存在时继续尝试下一个 */ }
            }
            // 兜底：全部失败则用内置字体（可能仍不支持中文，但至少不报错）
            if (fallbackChineseFont == null)
            {
                fallbackChineseFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }
        return fallbackChineseFont;
    }

    /// <summary>
    /// 获取 TMP 可用的中文字体资产：
    /// 1) 优先使用 Inspector 指定的 TMP_FontAsset；
    /// 2) 否则用 Chinese Font（普通 Font，如 HGXK_CNKI）在运行时创建 TMP 字体资产；
    /// 3) 再否则尝试系统字体创建。
    /// 注意：普通 TTF（Font）拖不进 TMP 的 Font Asset 字段，要拖到上面的 Chinese Font 字段。
    /// </summary>
    private TMP_FontAsset GetTmpChineseFont()
    {
        if (tmpChineseFont != null) { return tmpChineseFont; }

        if (fallbackTmpChineseFont == null)
        {
            // 候选字体：Chinese Font 字段 → Resources 中文字体（纯英文路径，FontEngine 可加载）。
            // 注意：FontEngine.LoadFontFace 底层按文件路径打开，中文路径(素材)会导致 Invalid_File_Path，
            // 所以优先使用 Assets/Fonts/Resources 下的副本。
            Font[] candidates = { chineseFont, Resources.Load<Font>("HGXK_CNKI") };
            foreach (Font srcFont in candidates)
            {
                if (srcFont == null) { continue; }
                try
                {
                    fallbackTmpChineseFont = TMP_FontAsset.CreateFontAsset(srcFont);
                    if (fallbackTmpChineseFont != null) { break; }
                    Debug.LogWarning("PlayerNameDisplay: 无法从字体 " + srcFont.name + " 创建 TMP 字体，尝试下一个候选…");
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("PlayerNameDisplay: 从字体 " + srcFont.name + " 创建 TMP 字体失败：" + e.Message);
                }
            }

            if (fallbackTmpChineseFont == null)
            {
                Debug.LogWarning("PlayerNameDisplay: 没有可用的中文字体（Chinese Font 与 Resources 均失败），TMP 文本可能无法显示中文。" +
                    "请确认 Assets/Fonts/Resources/HGXK_CNKI.TTF 已导入，或用 Font Asset Creator 从该文件生成 TMP 字体资产并拖到 TMP Font Asset 字段。");
            }
        }
        return fallbackTmpChineseFont;
    }
    
    void OnEnable()
    {
        // 当对象激活时更新名字（防止场景切换后名字未更新）
        UpdatePlayerName();
    }
}




