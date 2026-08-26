using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Invector.vCharacterController.AI;

/// <summary>
/// 小地图控制器：
/// 1. 地图画面随玩家朝向旋转（玩家永远朝上）
/// 2. 小地图相机跟随玩家（玩家保持在地图中心）
/// 3. 附近敌人/ NPC / 任务目标实时标记（对象池，不频繁创建销毁）
/// 挂在 Panel_Map 上即可（GameTask 会在启动时自动挂载）。
/// </summary>
public class MinimapController : MonoBehaviour
{
    [Header("显示范围")]
    [Tooltip("标记只显示玩家周围这个半径（米）内的目标")]
    public float f_MarkerRange = 50f;

    [Tooltip("小地图相机是否跟随玩家（保持玩家在地图中心）")]
    public bool b_FollowPlayer = true;

    [Tooltip("地图旋转方向取反（如果地图转反了，勾上）")]
    public bool b_InvertMapRotation = false;

    [Header("标记颜色")]
    public Color c_EnemyColor = new Color(1f, 0.25f, 0.25f, 1f);   // 敌人：红
    public Color c_NpcColor = new Color(0.25f, 0.5f, 1f, 1f);      // NPC：蓝
    public Color c_TaskColor = new Color(1f, 0.85f, 0.2f, 1f);     // 任务：黄

    //UI 引用（运行时自动查找，找不到就创建）
    private RawImage rawImage;          // 地图画面
    private RectTransform rawRt;
    private RectTransform panelRt;      // Panel_Map
    private RectTransform markerLayer;  // 标记容器（RawImage 子节点，随地图旋转）
    private Camera minimapCamera;       // 小地图相机
    private Transform player;           // 玩家

    //运行时生成的白底贴图（用于 Sprite）
    private Sprite circleSprite;

    //对象池
    private MarkerPool enemyPool;
    private MarkerPool npcPool;
    private MarkerPool taskPool;

    //目标缓存（定时刷新，不在每帧 Find）
    private readonly List<Transform> enemies = new List<Transform>();
    private readonly List<Transform> npcs = new List<Transform>();
    private readonly List<Transform> tasks = new List<Transform>();
    private float f_RefreshTimer;
    private float f_CameraHeightOffset;
    private bool b_Initialized;

    private void Awake()
    {
        BuildSprites();
    }

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (b_Initialized) { return; }
        b_Initialized = true;

        panelRt = transform as RectTransform;
        if (panelRt == null) { panelRt = gameObject.AddComponent<RectTransform>(); }

        AutoFindReferences();
        SetupMarkerLayer();

        enemyPool = new MarkerPool(markerLayer, circleSprite, 10f, c_EnemyColor);
        npcPool = new MarkerPool(markerLayer, circleSprite, 10f, c_NpcColor);
        taskPool = new MarkerPool(markerLayer, circleSprite, 12f, c_TaskColor);

        minimapCamera = FindMinimapCamera();
        if (minimapCamera == null)
        {
            Debug.LogWarning("MinimapController: 未找到小地图相机（名为 Camera 的正交相机），标记无法定位");
        }
    }

    private void LateUpdate()
    {
        if (!b_Initialized) { Init(); }
        if (player == null)
        {
            player = ResolvePlayer();
            if (player == null) { return; }
        }

        //相机跟随玩家（保持玩家在地图中心）
        if (b_FollowPlayer && minimapCamera != null)
        {
            if (f_CameraHeightOffset == 0f)
            {
                f_CameraHeightOffset = minimapCamera.transform.position.y - player.position.y;
            }
            minimapCamera.transform.position = new Vector3(player.position.x, player.position.y + f_CameraHeightOffset, player.position.z);
        }

        //1) 地图随玩家朝向旋转（玩家永远朝上）
        if (rawRt != null)
        {
            float yaw = player.eulerAngles.y * (b_InvertMapRotation ? -1f : 1f);
            rawRt.localRotation = Quaternion.Euler(0f, 0f, yaw);
        }

        //2) 标记刷新与更新
        RefreshTargets();
        UpdateMarkers();
    }

    //========== 引用查找 ==========

    private void AutoFindReferences()
    {
        Transform bg = panelRt.Find("Image_Background");
        if (bg != null)
        {
            Transform rawTf = bg.Find("RawImage");
            if (rawTf != null)
            {
                rawImage = rawTf.GetComponent<RawImage>();
                rawRt = rawTf as RectTransform;
            }
        }

        if (rawImage == null)
        {
            Debug.LogWarning("MinimapController: 未找到 RawImage，地图画面无法旋转");
        }
    }

    private Camera FindMinimapCamera()
    {
        //优先按名字找 "Camera" 的正交相机（小地图相机）
        foreach (Camera cam in FindObjectsOfType<Camera>())
        {
            if (cam != null && cam.orthographic && cam.gameObject.name == "Camera")
            {
                return cam;
            }
        }
        //兜底：任意非主相机的正交相机
        foreach (Camera cam in FindObjectsOfType<Camera>())
        {
            if (cam != null && cam.orthographic && cam != Camera.main)
            {
                return cam;
            }
        }
        return null;
    }

    private Transform ResolvePlayer()
    {
        if (GameTask.Instance != null && GameTask.Instance.Player != null)
        {
            return GameTask.Instance.Player.transform;
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        return player != null ? player.transform : null;
    }

    //========== 标记层（随地图旋转） ==========

    private void SetupMarkerLayer()
    {
        //标记层必须是 RawImage 的子节点，才能随地图一起旋转
        Transform layerTf = null;
        if (rawImage != null)
        {
            layerTf = rawImage.transform.Find("Characters");
            if (layerTf == null)
            {
                layerTf = rawImage.transform.Find("MapMarkers");
            }
            if (layerTf == null)
            {
                GameObject layerObj = new GameObject("MapMarkers", typeof(RectTransform));
                layerTf = layerObj.transform;
                layerTf.SetParent(rawImage.transform, false);
            }
            //拉伸铺满 RawImage
            RectTransform layerRt = layerTf as RectTransform;
            layerRt.anchorMin = Vector2.zero;
            layerRt.anchorMax = Vector2.one;
            layerRt.offsetMin = Vector2.zero;
            layerRt.offsetMax = Vector2.zero;
        }
        markerLayer = layerTf as RectTransform;
    }

    //========== 目标刷新 ==========

    private void RefreshTargets()
    {
        f_RefreshTimer -= Time.unscaledDeltaTime;
        if (f_RefreshTimer > 0f) { return; }
        f_RefreshTimer = 0.5f; //每 0.5 秒刷新一次目标列表

        enemies.Clear();
        foreach (v_AIController ai in FindObjectsOfType<v_AIController>())
        {
            if (ai != null && ai.transform != null) { enemies.Add(ai.transform); }
        }
        //敌人标签兜底
        try
        {
            foreach (GameObject go in GameObject.FindGameObjectsWithTag("Enemy"))
            {
                if (go != null && !enemies.Contains(go.transform)) { enemies.Add(go.transform); }
            }
        }
        catch (UnityException)
        {
            //标签未定义时跳过（不影响 AI 敌人标记）
        }

        npcs.Clear();
        try
        {
            foreach (GameObject go in GameObject.FindGameObjectsWithTag("NPC"))
            {
                if (go != null) { npcs.Add(go.transform); }
            }
        }
        catch (UnityException)
        {
            //项目未定义 NPC Tag 时跳过，不再抛异常；可用编辑器工具补上 Tag 后自动生效
        }

        tasks.Clear();
        if (GameTask.Instance != null && GameTask.Instance.transform != null)
        {
            tasks.Add(GameTask.Instance.transform);
        }
    }

    //========== 标记更新（对象池） ==========

    private void UpdateMarkers()
    {
        if (markerLayer == null || minimapCamera == null) { return; }

        float circleRadius = Mathf.Min(markerLayer.rect.width, markerLayer.rect.height) * 0.5f;
        Vector2 playerPos2D = new Vector2(player.position.x, player.position.z);

        enemyPool.ReleaseAll();
        npcPool.ReleaseAll();
        taskPool.ReleaseAll();

        foreach (Transform target in enemies)
        {
            PositionMarker(enemyPool.Get(), target, playerPos2D, circleRadius);
        }
        foreach (Transform target in npcs)
        {
            PositionMarker(npcPool.Get(), target, playerPos2D, circleRadius);
        }
        foreach (Transform target in tasks)
        {
            PositionMarker(taskPool.Get(), target, playerPos2D, circleRadius);
        }
    }

    //把世界坐标投影到小地图标记层（使用小地图相机做真实投影，方向/缩放自动正确）
    private void PositionMarker(Image marker, Transform target, Vector2 playerPos2D, float circleRadius)
    {
        if (marker == null || target == null) { return; }

        //超出显示范围直接隐藏
        Vector2 target2D = new Vector2(target.position.x, target.position.z);
        if (Vector2.Distance(playerPos2D, target2D) > f_MarkerRange)
        {
            marker.gameObject.SetActive(false);
            return;
        }

        Vector3 vp = minimapCamera.WorldToViewportPoint(target.position);
        if (vp.z < 0f) { marker.gameObject.SetActive(false); return; } //在相机背后

        Rect layerRect = markerLayer.rect;
        Vector2 localPos = new Vector2(
            (vp.x - 0.5f) * layerRect.width,
            (vp.y - 0.5f) * layerRect.height);

        //超出圆形遮罩范围（地图边缘外）隐藏；第二阶段再做"贴边箭头"
        if (localPos.magnitude > circleRadius * 0.97f)
        {
            marker.gameObject.SetActive(false);
            return;
        }

        (marker.transform as RectTransform).anchoredPosition = localPos;
        marker.gameObject.SetActive(true);
    }

    //========== 运行时生成 Sprite（不依赖外部贴图） ==========

    private void BuildSprites()
    {
        circleSprite = CreateCircleSprite(64);
    }

    private static Sprite CreateCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float radius = size / 2f;
        Vector2 center = new Vector2(radius, radius);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                tex.SetPixel(x, y, dist <= radius ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    //========== 标记对象池 ==========

    private class MarkerPool
    {
        private readonly List<Image> items = new List<Image>();
        private readonly Transform parent;
        private readonly Sprite sprite;
        private readonly float size;
        private readonly Color color;
        private int usedCount;

        public MarkerPool(Transform parent, Sprite sprite, float size, Color color)
        {
            this.parent = parent;
            this.sprite = sprite;
            this.size = size;
            this.color = color;
        }

        public Image Get()
        {
            Image img;
            if (usedCount < items.Count)
            {
                img = items[usedCount];
                img.gameObject.SetActive(true);
            }
            else
            {
                GameObject go = new GameObject("Marker", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(size, size);
                img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.color = color;
                img.raycastTarget = false;
                items.Add(img);
            }
            usedCount++;
            return img;
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null) { items[i].gameObject.SetActive(false); }
            }
            usedCount = 0;
        }
    }
}
