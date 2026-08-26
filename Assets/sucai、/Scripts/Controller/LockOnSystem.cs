using System.Collections.Generic;
using UnityEngine;
using Invector.vCharacterController.AI;
using Invector.vCamera;

/// <summary>
/// 锁敌系统：鼠标中键（按下）锁定/解锁最近敌人，锁定时角色持续面向目标，
/// 鼠标滚轮切换目标。锁定期间物品栏的滚轮切换会自动让位（LockActive）。
/// 相机锁定通过 Invector vThirdPersonCamera.SetLockTarget 实现，不直接改相机旋转。
/// </summary>
public class LockOnSystem : MonoBehaviour
{
    [SerializeField] private float f_LockRange = 25f;
    [SerializeField] private float f_RotateSpeed = 10f;
    [SerializeField] private float f_LookHeightOffset = 1.2f;

    /// <summary>锁定时为 true，物品栏据此把滚轮让给切目标</summary>
    public static bool LockActive { get; private set; }

    private Transform target;
    private List<Transform> candidates = new List<Transform>();
    private int targetIndex = -1;
    private GameObject marker;

    void OnDisable()
    {
        if (LockActive) { Unlock(); }
    }

    void Update()
    {
        //鼠标中键（按下）切换锁定
        if (GameInput.GetMouseButtonDown(2))
        {
            if (LockActive) { Unlock(); }
            else { TryLock(); }
        }

        if (!LockActive) { return; }

        //目标死亡或被销毁时：自动解除锁定
        if (!IsTargetAlive(target))
        {
            Unlock();
            return;
        }

        //锁定状态下滚轮切换目标
        float scroll = GameInput.GetMouseScroll();
        if (Mathf.Abs(scroll) > 0.01f)
        {
            SwitchTarget(scroll > 0 ? 1 : -1);
        }

        FaceTarget();
    }

    //让标记每帧跟随目标 + Billboard 始终面向相机
    void LateUpdate()
    {
        if (LockActive && target != null && marker != null)
        {
            UpdateMarkerPosition();
            // Billboard：标记始终面向相机
            if (Camera.main != null)
            {
                marker.transform.forward = Camera.main.transform.forward;
            }
        }
    }

    //对象销毁/场景切换时复位静态标记，避免物品栏滚轮一直被"让位"
    void OnDestroy()
    {
        if (LockActive) { LockActive = false; }
    }

    private void TryLock()
    {
        BuildCandidates();
        if (candidates.Count == 0)
        {
            return;
        }
        targetIndex = FindNearestIndex();
        ApplyLock();
    }

    private void BuildCandidates()
    {
        candidates.Clear();

        //按 Enemy 标签收集（过滤已死亡的敌人）
        GameObject[] tagged = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (GameObject go in tagged)
        {
            if (go == null) { continue; }
            Transform root = GetEnemyRoot(go.transform);
            if (root == null) { continue; }
            if (!IsTargetAlive(root)) { continue; }
            if (candidates.Contains(root)) { continue; }
            if (IsInRange(root)) { candidates.Add(root); }
        }

        //兜底：带 EnemyController 的敌人即使标签不一致也纳入
        EnemyController[] enemies = FindObjectsOfType<EnemyController>();
        foreach (EnemyController enemy in enemies)
        {
            if (enemy == null || enemy.transform == null) { continue; }
            Transform root = GetEnemyRoot(enemy.transform);
            if (root == null) { root = enemy.transform; }
            if (!IsTargetAlive(root)) { continue; }
            if (candidates.Contains(root)) { continue; }
            if (IsInRange(root)) { candidates.Add(root); }
        }

        //Main 1 的敌人是 Invector v_AIController，也纳入锁敌候选
        v_AIController[] aiEnemies = FindObjectsOfType<v_AIController>();
        foreach (v_AIController enemy in aiEnemies)
        {
            if (enemy == null || enemy.transform == null) { continue; }
            Transform root = enemy.transform; // v_AIController 本身就在根节点
            if (!IsTargetAlive(root)) { continue; }
            if (candidates.Contains(root)) { continue; }
            if (IsInRange(root)) { candidates.Add(root); }
        }
    }

    //从任意 Transform 向上查找有 v_AIController 的敌人根节点（避免锁定到身体部位子节点如 VBOT_:RightLeg）
    private Transform GetEnemyRoot(Transform t)
    {
        if (t == null) { return null; }
        //先检查自身
        if (t.GetComponent<v_AIController>() != null) { return t; }
        //向上查找父节点
        Transform parent = t.parent;
        while (parent != null)
        {
            if (parent.GetComponent<v_AIController>() != null) { return parent; }
            parent = parent.parent;
        }
        //没有找到 v_AIController，返回 null（不纳入候选）
        return null;
    }

    private bool IsInRange(Transform t)
    {
        Vector3 to = t.position - transform.position;
        return to.sqrMagnitude <= f_LockRange * f_LockRange;
    }

    private int FindNearestIndex()
    {
        int best = 0;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i] == null) { continue; }
            float sqr = (candidates[i].position - transform.position).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = i;
            }
        }
        return best;
    }

    private void ApplyLock()
    {
        if (targetIndex < 0 || targetIndex >= candidates.Count || candidates[targetIndex] == null)
        {
            Unlock();
            return;
        }
        target = candidates[targetIndex];

        //双重保险：确保 target 是敌人根节点（有 v_AIController），不是身体部位子节点
        v_AIController rootAI = target.GetComponent<v_AIController>();
        if (rootAI == null)
        {
            Transform root = GetEnemyRoot(target);
            if (root != null)
            {
                target = root;
                rootAI = target.GetComponent<v_AIController>();
            }
        }

        if (rootAI == null)
        {
            Debug.LogWarning("锁敌：目标 " + target.name + " 没有 v_AIController，无法锁定");
            Unlock();
            return;
        }

        LockActive = true;

        CreateMarker();
        //交给 Invector 相机控制器处理镜头锁定，避免和相机控制器冲突导致摇晃
        if (vThirdPersonCamera.instance != null)
        {
            vThirdPersonCamera.instance.SetLockTarget(target, f_LookHeightOffset);
        }
    }

    private void SwitchTarget(int direction)
    {
        if (candidates.Count == 0)
        {
            Unlock();
            return;
        }

        for (int step = 1; step <= candidates.Count; step++)
        {
            int next = (targetIndex + step * direction) % candidates.Count;
            if (next < 0) { next += candidates.Count; }
            if (candidates[next] == null) { continue; }

            targetIndex = next;
            target = candidates[next];

            //确保 target 是根节点
            if (target.GetComponent<v_AIController>() == null)
            {
                Transform root = GetEnemyRoot(target);
                if (root != null) { target = root; }
            }

            //同步更新相机锁定目标
            if (vThirdPersonCamera.instance != null)
            {
                vThirdPersonCamera.instance.SetLockTarget(target, f_LookHeightOffset);
            }
            UpdateMarkerPosition();
            return;
        }
    }

    //检测目标是否还活着（被销毁/禁用/血量归零都视为死亡）
    private bool IsTargetAlive(Transform t)
    {
        if (t == null) return false;
        if (!t.gameObject.activeInHierarchy) return false;

        // Invector AI 敌人：检查 currentHealth > 0 且组件启用（用 GetComponentInChildren 找子节点上的）
        v_AIController ai = t.GetComponentInChildren<v_AIController>();
        if (ai != null)
        {
            if (!ai.isActiveAndEnabled) return false;
            if (ai.currentHealth <= 0) return false;
            return true;
        }

        // 自定义 EnemyController：通过反射检查 i_Life
        EnemyController ec = t.GetComponentInChildren<EnemyController>();
        if (ec != null)
        {
            if (!ec.isActiveAndEnabled) return false;
            // 尝试反射获取生命值
            var ecType = ec.GetType();
            var lifeField = ecType.GetField("i_Life", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (lifeField != null)
            {
                int life = (int)lifeField.GetValue(ec);
                if (life <= 0) return false;
            }
            return true;
        }

        // 通用检查：Animator 是否有 IsDead 参数
        Animator anim = t.GetComponentInChildren<Animator>();
        if (anim != null && anim.isActiveAndEnabled)
        {
            for (int i = 0; i < anim.parameterCount; i++)
            {
                var param = anim.GetParameter(i);
                if (param.name == "IsDead" || param.name == "isDead" || param.name == "Dead")
                {
                    if (param.type == AnimatorControllerParameterType.Bool)
                    {
                        if (anim.GetBool(param.name)) return false;
                    }
                }
            }
        }

        return true; // 无法判断时默认活着
    }

    private void FaceTarget()
    {
        if (target == null) { return; }
        Vector3 dir = target.position - transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * f_RotateSpeed);
        }
    }

    private void Unlock()
    {
        LockActive = false;
        target = null;
        targetIndex = -1;
        candidates.Clear();
        //解除相机锁定
        if (vThirdPersonCamera.instance != null)
        {
            vThirdPersonCamera.instance.RemoveLockTarget();
        }
        if (marker != null)
        {
            Destroy(marker);
            marker = null;
        }
    }

    private void CreateMarker()
    {
        if (marker != null) { Destroy(marker); }

        //用 Quad 显示红色箭头贴图（Billboard 始终面向相机）
        marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
        marker.name = "LockOnMarker";
        Collider col = marker.GetComponent<Collider>();
        if (col != null) { Destroy(col); }

        //生成红色箭头纹理（向下箭头，指向敌人头顶）
        Texture2D arrowTex = CreateArrowTexture();
        Renderer renderer = marker.GetComponent<Renderer>();
        if (renderer != null)
        {
            //用 Unlit/Transparent 着色器，不受光照影响，始终鲜艳
            Shader unlitTransparent = Shader.Find("Unlit/Transparent");
            if (unlitTransparent == null) unlitTransparent = Shader.Find("Standard");
            Material mat = new Material(unlitTransparent);
            mat.mainTexture = arrowTex;
            mat.color = Color.white;
            renderer.sharedMaterial = mat;
        }

        UpdateMarkerPosition();
    }

    //生成红色向下箭头纹理（128x128，透明背景，箭头尖朝下指向敌人）
    private Texture2D CreateArrowTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color red = new Color(1f, 0.15f, 0.15f, 1f);
        Color darkRed = new Color(0.65f, 0f, 0f, 1f);
        Color transparent = new Color(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                //归一化坐标：中心为0，范围-1到1；y=0是底部（ny=-1），y=127是顶部（ny=1）
                float nx = (x - size / 2f) / (size / 2f);
                float ny = (y - size / 2f) / (size / 2f);

                bool inArrow = false;
                bool isEdge = false;

                //向下箭头：箭杆（矩形）在上半部分，箭头尖（三角形）在底部
                //箭杆：ny从0.15到0.8，半宽0.1
                if (ny >= 0.15f && ny <= 0.8f && Mathf.Abs(nx) < 0.1f)
                {
                    inArrow = true;
                    if (Mathf.Abs(nx) > 0.07f || ny < 0.18f || ny > 0.77f) isEdge = true;
                }

                //三角形箭头：ny从-0.7到0.15，底部（ny=-0.7）尖，顶部（ny=0.15）宽
                if (ny >= -0.7f && ny < 0.15f)
                {
                    //宽度从底部0线性增加到顶部0.45（半宽）
                    float triangleHalfWidth = (ny + 0.7f) / 0.85f * 0.45f;
                    if (Mathf.Abs(nx) < triangleHalfWidth)
                    {
                        inArrow = true;
                        //边缘检测
                        if (Mathf.Abs(nx) > triangleHalfWidth - 0.05f || ny < -0.65f) isEdge = true;
                    }
                }

                if (inArrow)
                {
                    tex.SetPixel(x, y, isEdge ? darkRed : red);
                }
                else
                {
                    tex.SetPixel(x, y, transparent);
                }
            }
        }

        tex.Apply();
        return tex;
    }

    private void UpdateMarkerPosition()
    {
        if (marker == null || target == null) { return; }

        //固定在敌人头顶上方：用根节点位置 + 固定高度偏移，不依赖 Collider.bounds
        //避免不同敌人结构导致标记"到处出现"
        Vector3 pos = target.position;

        //优先用 CharacterController 的高度（最稳定）
        float heightOffset = 2.2f;
        CharacterController cc = target.GetComponent<CharacterController>();
        if (cc != null)
        {
            heightOffset = cc.height + 0.5f;
        }
        else
        {
            //兜底：用 localScale 估算
            heightOffset = Mathf.Max(2.0f, target.localScale.y * 2.0f);
        }

        pos.y += heightOffset;
        marker.transform.position = pos;

        //箭头大小：固定0.6米，不随敌人缩放变化
        marker.transform.localScale = Vector3.one * 0.6f;
    }
}
