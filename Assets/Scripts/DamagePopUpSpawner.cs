using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Invector;
using Invector.vCharacterController;

/// <summary>
/// 伤害飘字生成器：监听玩家 vThirdPersonController.onReceiveDamage，
/// 从对象池取一条 DamagePopUp，在 Canvas 下播放 "-伤害值" 飘字，结束后回池复用。
///
/// 用法：把本脚本挂到任意常驻激活的物体上（如 HUD 根 / 玩家 / GameTask）。
/// 会自动查找玩家与 Canvas；也可在 Inspector 手动指定 playerController / canvas。
/// </summary>
public class DamagePopUpSpawner : MonoBehaviour
{
    [Header("播放源（留空自动查找）")]
    public vThirdPersonController playerController;
    public Canvas canvas;
    public DamagePopUp popUpPrefab;   // 可选；留空则运行时自动创建默认飘字

    [Header("池")]
    public int poolSize = 10;

    [Header("生成位置")]
    [Tooltip("true=玩家头顶世界坐标转屏幕；false=屏幕正中央 + 随机偏移")]
    public bool usePlayerScreenPosition = true;
    public Vector3 worldHeadOffset = new Vector3(0f, 2f, 0f);  // 玩家头顶位置
    public Vector2 randomOffset = new Vector2(120f, 40f);       // 随机偏移范围

    [Header("样式")]
    public int fontSize = 24;
    public Color textColor = new Color(1f, 0.25f, 0.25f);       // 默认偏红
    public Font font;                                           // 留空自动取默认字体

    private readonly Queue<DamagePopUp> pool = new Queue<DamagePopUp>();
    private bool bound;
    private static Font _defaultFont;

    private void Start()
    {
        if (canvas == null) { canvas = FindCanvas(); }

        if (playerController == null) { playerController = FindPlayer(); }
        if (playerController != null)
        {
            playerController.onReceiveDamage.AddListener(OnPlayerDamaged);
            bound = true;
        }
        else
        {
            Debug.LogWarning("DamagePopUpSpawner: 未找到玩家（vThirdPersonController），无法监听受击。");
        }

        for (int i = 0; i < poolSize; i++)
        {
            pool.Enqueue(CreateOne(false));
        }
    }

    private void OnDestroy()
    {
        if (bound && playerController != null)
        {
            playerController.onReceiveDamage.RemoveListener(OnPlayerDamaged);
        }
    }

    private void OnPlayerDamaged(vDamage damage)
    {
        if (damage == null) { return; }

        DamagePopUp pop = pool.Count > 0 ? pool.Dequeue() : CreateOne(true);
        Vector2 localPos = GetSpawnLocalPosition();

        pop.gameObject.SetActive(true);
        pop.transform.SetAsLastSibling();
        pop.Play("-" + damage.damageValue, localPos, Recycle);
    }

    /// <summary>
    /// 在指定世界坐标弹出一条伤害飘字（供其它系统调用，如重击命中）。
    /// </summary>
    public void SpawnDamagePopUp(Vector3 worldPosition, string message, Color color, int fontSize)
    {
        DamagePopUp pop = pool.Count > 0 ? pool.Dequeue() : CreateOne(true);
        Text t = pop.GetComponent<Text>();
        if (t != null)
        {
            t.color = color;
            if (fontSize > 0) { t.fontSize = fontSize; }
        }

        Vector2 localPos = WorldToCanvasLocal(worldPosition);
        pop.gameObject.SetActive(true);
        pop.transform.SetAsLastSibling();
        pop.Play(message, localPos, Recycle);
    }

    // 世界坐标 → 该 Canvas 下的本地坐标
    private Vector2 WorldToCanvasLocal(Vector3 world)
    {
        if (canvas == null) { return Vector2.zero; }
        Vector2 screen = Camera.main != null ? (Vector2)Camera.main.WorldToScreenPoint(world) : Vector2.zero;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransform canvasRt = canvas.GetComponent<RectTransform>();
        if (canvasRt == null) { return Vector2.zero; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, cam, out Vector2 local);
        return local;
    }

    private void Recycle(DamagePopUp pop)
    {
        if (pop == null) { return; }
        pop.gameObject.SetActive(false);
        pool.Enqueue(pop);
    }

    /// <summary>把出生点（玩家头顶或屏幕中央 + 随机偏移）转换为 Canvas 本地坐标。</summary>
    private Vector2 GetSpawnLocalPosition()
    {
        if (canvas == null) { return Vector2.zero; }

        RectTransform canvasRt = canvas.GetComponent<RectTransform>();
        Vector2 screenPoint;

        if (usePlayerScreenPosition && playerController != null)
        {
            Vector3 world = playerController.transform.position + worldHeadOffset;
            screenPoint = Camera.main != null ? (Vector2)Camera.main.WorldToScreenPoint(world) : Vector2.zero;
        }
        else
        {
            screenPoint = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        screenPoint += new Vector2(
            Random.Range(-randomOffset.x, randomOffset.x),
            Random.Range(-randomOffset.y, randomOffset.y));

        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPoint, cam, out Vector2 local);
        return local;
    }

    private DamagePopUp CreateOne(bool active)
    {
        GameObject go;
        if (popUpPrefab != null)
        {
            go = Instantiate(popUpPrefab.gameObject);
        }
        else
        {
            go = new GameObject("DamagePopUp", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(160f, 40f);

            Text t = go.GetComponent<Text>();
            t.font = font != null ? font : LoadDefaultFont();
            t.fontSize = fontSize;
            t.color = textColor;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            go.AddComponent<DamagePopUp>();
        }

        if (canvas != null)
        {
            go.transform.SetParent(canvas.transform, false);
        }
        go.SetActive(active);
        return go.GetComponent<DamagePopUp>();
    }

    private static Canvas FindCanvas()
    {
        vHUDController hud = vHUDController.instance;
        if (hud != null)
        {
            Canvas c = hud.GetComponentInParent<Canvas>();
            if (c != null) { return c; }
        }

        foreach (Canvas c in FindObjectsOfType<Canvas>())
        {
            if (c != null && c.name.IndexOf("HUD", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return c;
            }
        }
        return FindObjectOfType<Canvas>();
    }

    private static vThirdPersonController FindPlayer()
    {
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go != null)
        {
            vThirdPersonController cc = go.GetComponent<vThirdPersonController>();
            if (cc != null) { return cc; }
        }
        return FindObjectOfType<vThirdPersonController>();
    }

    private static Font LoadDefaultFont()
    {
        if (_defaultFont != null) { return _defaultFont; }
        _defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_defaultFont == null) { _defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 20); }
        return _defaultFont;
    }
}
