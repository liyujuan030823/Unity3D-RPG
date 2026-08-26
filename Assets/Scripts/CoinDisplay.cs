using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Invector.vCharacterController;

/// <summary>
/// HUD 金币显示：放在体力条(staminaSlider)下方，实时显示 GameInfo.GetCoin()，
/// 金币增加时数字从旧值平滑滚动到新值，并可弹出 "+X" 浮动提示。
///
/// 两种用法：
///  1) 手动接线：在 Inspector 里把金币数字 Text 拖到 coinText（可选 coinIcon），脚本直接用，不再自动创建。
///  2) 自动创建：coinText 留空时，脚本会找到 vHUDController.instance.staminaSlider，
///     在它正下方自动生成"金币图标 + 数字 + 半透明黑底"一行 UI。HUD 尚未生成时会每帧重试。
///
/// 只读取 / 显示，不改 GameInfo / GamePlayer / Invector 源码。
/// </summary>
public class CoinDisplay : MonoBehaviour
{
    [Header("引用（手动接线时赋值；留空则运行时自动创建）")]
    public Text coinText;             // 金币数字文本
    public Image coinIcon;            // 金币图标（可选）
    public RectTransform coinRowRoot; // 整行根（背景/浮动提示定位用）

    [Header("滚动动画")]
    public float rollDuration = 0.8f; // 数字滚动时长（秒）
    public bool showPlusOnGain = true;// 获得金币时是否显示 +X

    [Header("自动创建样式")]
    public int fontSize = 18;                        // 字号 18-20
    public float rowHeight = 34f;                    // 金币行高
    public float rowOffsetY = 14f;                   // 与体力条之间的间距
    public float iconSize = 24f;                     // 金币图标直径
    public Color coinIconColor = new Color(1f, 0.84f, 0f);    // 金色
    public Color textColor = Color.white;            // 数字颜色
    public Color outlineColor = Color.black;         // 描边颜色
    public Color bgColor = new Color(0f, 0f, 0f, 0.55f);      // 半透明黑背景

    private Slider staminaBar;
    private int currentDisplayed;
    private bool isRolling;
    private bool initialized;
    private float retryTimer;

    private static Font _font;
    private static Sprite _circleSprite;

    private void Start()
    {
        currentDisplayed = GameInfo.GetCoin();
        if (coinText != null)
        {
            coinText.text = currentDisplayed.ToString();
            initialized = true; // 已手动接线，不需要自动创建
        }
    }

    private void Update()
    {
        if (!initialized)
        {
            retryTimer += Time.deltaTime;
            TryInitializeAuto();
            if (!initialized && retryTimer > 12f) { return; }
        }

        int realValue = GameInfo.GetCoin();
        if (!isRolling && realValue != currentDisplayed)
        {
            StartCoroutine(RollNumber(currentDisplayed, realValue, rollDuration));
        }
    }

    /// <summary>尝试自动找到体力条并生成金币行。HUD 由 Invector 生成，可能晚于本脚本启动。</summary>
    private void TryInitializeAuto()
    {
        if (initialized) { return; }

        staminaBar = FindStaminaSlider();
        if (staminaBar == null) { return; }

        if (coinRowRoot == null)
        {
            coinRowRoot = BuildRowBelow(staminaBar);
        }
        if (coinText == null)
        {
            coinText = coinRowRoot != null ? coinRowRoot.GetComponentInChildren<Text>(true) : null;
        }
        if (coinIcon == null)
        {
            coinIcon = coinRowRoot != null ? coinRowRoot.GetComponentInChildren<Image>(true) : null;
        }

        if (coinText != null) { coinText.text = currentDisplayed.ToString(); }
        initialized = true;
    }

    /// <summary>优先用 vHUDController.instance.staminaSlider；找不到再按名字找含 "stamina" 的 Slider。</summary>
    private static Slider FindStaminaSlider()
    {
        vHUDController hud = vHUDController.instance;
        if (hud != null && hud.staminaSlider != null)
        {
            return hud.staminaSlider;
        }

        foreach (Slider s in FindObjectsOfType<Slider>())
        {
            if (s != null && s.name.IndexOf("stamina", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return s;
            }
        }
        return null;
    }

    /// <summary>在体力条正下方生成一行金币 UI（图标 + 数字 + 半透明黑背景）。</summary>
    private RectTransform BuildRowBelow(Slider slider)
    {
        RectTransform staminaRect = slider.GetComponent<RectTransform>();
        Transform parent = staminaRect.parent != null ? staminaRect.parent : staminaRect;

        GameObject row = new GameObject("CoinDisplay", typeof(RectTransform), typeof(CanvasRenderer));
        RectTransform rt = (RectTransform)row.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = staminaRect.anchorMin;
        rt.anchorMax = staminaRect.anchorMax;
        rt.pivot = staminaRect.pivot;

        float width = staminaRect.rect.width > 0 ? staminaRect.rect.width : 180f;
        rt.anchoredPosition = staminaRect.anchoredPosition + new Vector2(0f, -(staminaRect.rect.height + rowOffsetY));
        rt.sizeDelta = new Vector2(width, rowHeight);
        rt.SetSiblingIndex(staminaRect.GetSiblingIndex() + 1);

        // 半透明黑背景
        Image bg = row.AddComponent<Image>();
        bg.color = bgColor;
        bg.raycastTarget = false;

        // 金币图标（金色圆）
        GameObject iconObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRt = (RectTransform)iconObj.transform;
        iconRt.SetParent(rt, false);
        iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(rowHeight * 0.5f, 0f);
        iconRt.sizeDelta = new Vector2(iconSize, iconSize);
        Image icon = iconObj.GetComponent<Image>();
        icon.sprite = CreateCircleSprite();
        icon.color = coinIconColor;
        icon.raycastTarget = false;

        // 数字文本（白色 + 黑色描边）
        GameObject textObj = new GameObject("CoinText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform textRt = (RectTransform)textObj.transform;
        textRt.SetParent(rt, false);
        textRt.anchorMin = new Vector2(0f, 0f);
        textRt.anchorMax = new Vector2(1f, 1f);
        textRt.offsetMin = new Vector2(rowHeight + 6f, 2f);
        textRt.offsetMax = new Vector2(-8f, -2f);
        textRt.pivot = new Vector2(0.5f, 0.5f);
        Text text = textObj.GetComponent<Text>();
        text.font = LoadFont();
        text.fontSize = fontSize;
        text.color = textColor;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        Outline outline = textObj.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(1f, -1f);

        return rt;
    }

    private IEnumerator RollNumber(int from, int to, float duration)
    {
        isRolling = true;
        int delta = to - from;
        if (showPlusOnGain && delta > 0) { ShowPlus(delta); }

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = duration <= 0f ? 1f : Mathf.Clamp01(timer / duration);
            int value = Mathf.RoundToInt(Mathf.Lerp((float)from, (float)to, t));
            SetText(value);
            yield return null;
        }

        currentDisplayed = to;
        SetText(to);
        isRolling = false;
    }

    private void SetText(int value)
    {
        if (coinText != null) { coinText.text = value.ToString(); }
    }

    private void ShowPlus(int amount)
    {
        Transform root = coinRowRoot != null ? coinRowRoot
            : (coinText != null ? coinText.transform : transform);

        GameObject go = new GameObject("CoinPlus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(140f, 26f);

        Text t = go.GetComponent<Text>();
        t.font = LoadFont();
        t.fontSize = fontSize;
        t.color = new Color(1f, 0.9f, 0.2f, 1f);
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = "+" + amount;

        StartCoroutine(FloatAndFade(go));
    }

    private IEnumerator FloatAndFade(GameObject go)
    {
        float duration = 0.8f;
        float timer = 0f;
        RectTransform rt = (RectTransform)go.transform;
        Text txt = go.GetComponent<Text>();
        Vector2 start = rt.anchoredPosition;
        Color c = txt.color;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float k = duration <= 0f ? 1f : Mathf.Clamp01(timer / duration);
            rt.anchoredPosition = start + new Vector2(0f, 40f * k);
            c.a = Mathf.Lerp(1f, 0f, k);
            txt.color = c;
            yield return null;
        }
        if (go != null) { Destroy(go); }
    }

    private static Font LoadFont()
    {
        if (_font != null) { return _font; }
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) { _font = Font.CreateDynamicFontFromOSFont("Arial", 20); }
        return _font;
    }

    private static Sprite CreateCircleSprite()
    {
        if (_circleSprite != null) { return _circleSprite; }
        const int size = 64;
        float radius = size / 2f;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - radius;
                float dy = y - radius;
                bool filled = (dx * dx + dy * dy) <= radius * radius;
                tex.SetPixel(x, y, filled ? Color.white : clear);
            }
        }
        tex.Apply();
        _circleSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        return _circleSprite;
    }
}
