using DG.Tweening;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

/// <summary>
/// UI sparkles left behind a flying bonus star: pooled Images that fade and shrink, drawn behind the fliers.
/// Replaces the TrailEffect ParticleSystem, whose sparkles were too small to see in the UI.
/// </summary>
internal sealed class SparkleTrail
{
    private readonly RectTransform _layer;
    private readonly ObjectPool<Image> _pool;
    private readonly float _life;

    internal SparkleTrail(Transform flyLayer, float life)
    {
        _layer = new GameObject("Sparkles", typeof(RectTransform)).GetComponent<RectTransform>();
        _layer.SetParent(flyLayer, false);
        _layer.SetAsFirstSibling(); // behind the fliers
        _life = life;
        _pool = new ObjectPool<Image>(CreateSparkle, s => s.gameObject.SetActive(true), s => s.gameObject.SetActive(false));
    }

    /// <summary>One sparkle at worldPos, size px wide and tall, that fades and shrinks away.</summary>
    internal void Emit(Sprite sprite, Vector3 worldPos, float size)
    {
        Image sparkle = _pool.Get();
        sparkle.sprite = sprite;
        sparkle.color = Color.white;
        RectTransform rect = sparkle.rectTransform;
        rect.position = worldPos;
        rect.sizeDelta = new Vector2(size, size);
        rect.localScale = Vector3.one;
        rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));

        DOTween.Sequence().SetLink(sparkle.gameObject)
            .Join(sparkle.DOFade(0f, _life).SetEase(Ease.InQuad))
            .Join(rect.DOScale(0f, _life).SetEase(Ease.InQuad))
            .OnComplete(() => _pool.Release(sparkle));
    }

    private Image CreateSparkle()
    {
        var sparkle = new GameObject("Sparkle", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        sparkle.transform.SetParent(_layer, false);
        sparkle.raycastTarget = false;
        sparkle.preserveAspect = true;
        return sparkle;
    }
}
