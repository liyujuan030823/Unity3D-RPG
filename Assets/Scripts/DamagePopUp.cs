using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 单条伤害飘字。由 DamagePopUpSpawner 从池中取出并调用 Play() 播放，
/// 动画结束后回调 onFinished 归还池中复用。
///
/// 时间线（默认）：
///   0.0~0.1s  从透明渐显到不透明
///   0.1~1.0s  向上移动，保持不透明
///   1.0~1.5s  继续向上移动，同时渐隐
///   1.5s      结束并回池
/// </summary>
public class DamagePopUp : MonoBehaviour
{
    [Header("时间线（秒）")]
    public float fadeInTime = 0.1f;   // 渐显时长
    public float riseTime = 0.9f;     // 上升且不透明阶段
    public float fadeOutTime = 0.5f;  // 渐隐时长
    public float riseSpeed = 60f;     // 向上移动像素/秒
    public float maxAlpha = 1f;

    private RectTransform _rt;
    private Text _text;
    private Color baseColor;
    private bool playing;
    private Action<DamagePopUp> onFinished;

    private void Awake()
    {
        _rt = GetComponent<RectTransform>();
        _text = GetComponent<Text>();
    }

    /// <summary>开始一次飘字。position 为 Canvas 下的本地坐标。</summary>
    public void Play(string message, Vector2 position, Action<DamagePopUp> finished)
    {
        onFinished = finished;

        if (_rt == null) { _rt = GetComponent<RectTransform>(); }
        if (_text == null) { _text = GetComponent<Text>(); }
        if (_text == null) { Finish(); return; }

        _text.text = message;
        _rt.anchoredPosition = position;
        baseColor = _text.color;

        if (!playing) { StartCoroutine(Animate()); }
    }

    private IEnumerator Animate()
    {
        playing = true;
        float timer = 0f;
        float total = fadeInTime + riseTime + fadeOutTime;
        Color c = baseColor;

        while (timer < total)
        {
            timer += Time.deltaTime;

            // 透明度
            if (timer < fadeInTime)
            {
                c.a = Mathf.Lerp(0f, maxAlpha, timer / Mathf.Max(0.0001f, fadeInTime));
            }
            else if (timer < fadeInTime + riseTime)
            {
                c.a = maxAlpha;
            }
            else
            {
                c.a = Mathf.Lerp(maxAlpha, 0f, (timer - fadeInTime - riseTime) / Mathf.Max(0.0001f, fadeOutTime));
            }

            // 上升（渐显阶段结束后开始）
            if (timer > fadeInTime)
            {
                if (_rt != null)
                {
                    _rt.anchoredPosition += new Vector2(0f, riseSpeed * Time.deltaTime);
                }
            }

            if (_text != null) { _text.color = c; }
            yield return null;
        }

        playing = false;
        Finish();
    }

    private void Finish()
    {
        Action<DamagePopUp> cb = onFinished;
        onFinished = null;
        if (cb != null) { cb(this); }
    }
}
