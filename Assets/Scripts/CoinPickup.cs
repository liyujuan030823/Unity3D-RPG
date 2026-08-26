using Invector.vCharacterController;
using UnityEngine;

/// <summary>
/// 金币掉落反馈：敌人死亡后，金币物体在敌人位置爆出 → 悬停 → 加速飞向玩家，
/// 靠近玩家后播放音效、调用 GamePlayer.AddGoldCoin 加金币并销毁。
/// 由 GameTask.GiveKillReward 生成，并在生成时用 SetValue 写入单枚金币的价值。
/// </summary>
public class CoinPickup : MonoBehaviour
{
    [Header("金币价值")]
    public int coinValue = 50;               // 单枚金币价值（生成时由 SetValue 覆盖）

    [Header("爆出阶段")]
    public float explodeDuration = 0.5f;     // 爆出阶段时长（秒）
    public float explodeHeight = 1.5f;       // 爆出向上高度
    public float explodeRadius = 1.0f;       // 爆出水平随机半径

    [Header("飞向玩家")]
    public float flySpeed = 8f;              // 初始飞向玩家速度
    public float flyAcceleration = 15f;      // 飞向玩家加速度
    public float pickupDistance = 0.8f;      // 拾取距离（到达即收集）
    public float autoCollectDelay = 1f;      // 爆出后悬停多久再开始飞

    [Header("视觉 / 音效")]
    public float rotateSpeed = 360f;         // 金币自转速度（度/秒）
    public AudioClip pickupSound;            // 拾取音效（拖入 Coins.wav）
    public float soundVolume = 1f;
    public GamePlayer gamePlayer;            // 玩家引用（拾取后调用 AddGoldCoin）

    private Transform player;                // 玩家 Transform（飞向目标）
    private Vector3 startPos;                // 出生点
    private Vector3 explodeTarget;           // 爆出目标位置（含高度）
    private float timer;                     // 累计存活时间
    private bool isFlying;                   // 是否已进入飞向玩家阶段
    private float currentFlySpeed;           // 当前飞行速度
    private bool collected;                  // 防止重复结算

    private void Start()
    {
        startPos = transform.position;

        // 优先按 Player 标签找玩家，找不到再用 Invector 第三人称控制器兜底
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo == null)
        {
            vThirdPersonController tpc = FindObjectOfType<vThirdPersonController>();
            if (tpc != null) { playerGo = tpc.gameObject; }
        }
        if (playerGo != null) { player = playerGo.transform; }

        // 找 GamePlayer：优先挂在玩家身上，找不到就整场景找（兼容 GamePlayer 不在玩家物体上的情况）
        if (gamePlayer == null && playerGo != null)
        {
            gamePlayer = playerGo.GetComponent<GamePlayer>();
        }
        if (gamePlayer == null)
        {
            gamePlayer = FindObjectOfType<GamePlayer>();
        }

        // 随机爆出目标：水平方向上随机散开 + 向上抬升
        Vector3 offset = new Vector3(
            Random.Range(-explodeRadius, explodeRadius),
            0f,
            Random.Range(-explodeRadius, explodeRadius));
        explodeTarget = startPos + offset + Vector3.up * explodeHeight;

        currentFlySpeed = flySpeed;
        isFlying = false;
        timer = 0f;
    }

    /// <summary>GameTask 生成时调用，写入单枚金币的价值。</summary>
    public void SetValue(int value)
    {
        coinValue = value;
    }

    private void Update()
    {
        if (collected) { return; }

        timer += Time.deltaTime;

        // 金币始终自转
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime);

        // 容错：超过 8 秒仍未拾取则直接结算，防止金币丢失
        if (timer > 8f)
        {
            Collect();
            return;
        }

        if (!isFlying)
        {
            float explodeEnd = explodeDuration;
            if (timer < explodeEnd)
            {
                // 阶段 1：从出生点向 explodeTarget 抛物线爆出
                float t = Mathf.Clamp01(timer / explodeDuration);
                Vector3 pos = Vector3.Lerp(startPos, explodeTarget, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * explodeHeight * 0.35f; // 在直线运动上方加一条圆弧
                transform.position = pos;
            }
            else if (timer < explodeEnd + autoCollectDelay)
            {
                // 阶段 2：悬停在爆出点，轻微上下浮动
                transform.position = explodeTarget + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.08f);
            }
            else
            {
                // 阶段 3：进入飞向玩家阶段
                isFlying = true;
            }
        }
        else
        {
            if (player == null)
            {
                // 找不到玩家直接结算（加金币 + 销毁）
                Collect();
                return;
            }

            // 加速飞向玩家胸口
            currentFlySpeed += flyAcceleration * Time.deltaTime;
            Vector3 target = player.position + Vector3.up * 0.5f;
            transform.position = Vector3.MoveTowards(transform.position, target, currentFlySpeed * Time.deltaTime);

            if (Vector3.Distance(transform.position, target) <= pickupDistance)
            {
                Collect();
            }
        }
    }

    /// <summary>拾取：播放音效 → 加金币 → 销毁。</summary>
    private void Collect()
    {
        if (collected) { return; }
        collected = true;

        if (pickupSound != null)
        {
            AudioSource.PlayClipAtPoint(pickupSound, transform.position, soundVolume);
        }

        // 统一走 GamePlayer.AddGoldCoin 入口，ShowCoin UI 会自动刷新
        if (gamePlayer != null)
        {
            gamePlayer.AddGoldCoin(coinValue);
        }
        else
        {
            GameInfo.SetCoin(GameInfo.GetCoin() + coinValue);
        }

        Destroy(gameObject);
    }
}
