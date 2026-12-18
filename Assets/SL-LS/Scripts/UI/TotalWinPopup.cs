using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Free games TOTAL WIN popup, timed against Graphics/SS/TotalWinPopup.mov (times below are seconds from the popup's first frame).
[RequireComponent(typeof(CanvasGroup))]
public class TotalWinPopup : MonoBehaviour
{
    private static readonly Vector2 StarFlyOffset = new Vector2(540f, 500f); // the star comes in from the panel's top-right

    [Header("Popup Parts")]
    [SerializeField] private Image blackBg;
    [SerializeField] private RectTransform youWonPanel; // pivot at the bottom: changing its height moves the title, the COIN WIN row stays put
    [SerializeField] private RectTransform star;
    [SerializeField] private Image coinWinTitle;
    [SerializeField] private TMP_Text coinWinText;
    [SerializeField] private RectTransform totalWinPanel;
    [SerializeField] private TMP_Text totalWinText;
    [SerializeField] private Button collectButton;

    [Header("Tuning")]
    [Tooltip("Panel height before it grows to make room for the star.")]
    [SerializeField] private float collapsedHeight = 580f;
    [SerializeField] private float countDuration = 1f;
    [Tooltip("How long the screen stays black after COLLECT.")]
    [SerializeField] private float blackHold = 0.8f;

    private CanvasGroup _group;
    private Graphic[] _panelGraphics;
    private Vector2 _panelSize;
    private Vector2 _panelPos;
    private Vector2 _starPos;
    private float _dimAlpha;
    private bool _collected;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _panelGraphics = youWonPanel.GetComponentsInChildren<Graphic>(true);
        _panelSize = youWonPanel.sizeDelta;
        _panelPos = youWonPanel.anchoredPosition;
        _starPos = star.anchoredPosition;
        _dimAlpha = blackBg.color.a;
        collectButton.onClick.AddListener(() => _collected = true);
    }

    // shortcut: plays with the clip's values on launch so the animation can be checked; remove once free spins call Play.
    private void Start() => StartCoroutine(Play(11.26, 11.26));

    /// <summary>
    /// Shows the popup, counts both amounts, waits for COLLECT, then fades the game area to black and back.
    /// Run it from the caller's coroutine: the last step deactivates this object.
    /// </summary>
    internal IEnumerator Play(double coinWin, double totalWin)
    {
        gameObject.SetActive(true);
        ResetState();

        float coinAt = 0.5f;
        float totalAt = coinAt + countDuration + 0.02f;
        float starAt = totalAt + countDuration + 0.13f;
        float collectAt = starAt + 0.62f;

        Sequence intro = DOTween.Sequence().SetLink(gameObject);
        intro.Insert(0f, _group.DOFade(1f, 0.12f));
        // Opens from a thin bar on the title line: the top lifts a little, the bottom drops.
        intro.Insert(0.03f, youWonPanel.DOSizeDelta(new Vector2(_panelSize.x, collapsedHeight), 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, youWonPanel.DOAnchorPosY(_panelPos.y, 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, youWonPanel.DOScaleX(1f, 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, totalWinPanel.DOScale(1f, 0.27f).SetEase(Ease.OutBack));
        intro.Insert(0.2f, coinWinTitle.DOFade(1f, 0.08f));
        intro.Insert(coinAt, CountUp(coinWinText, coinWin));
        // Grows upward mid-count to make room for the star. The spotlight starts just after this (~1.3s), added later.
        intro.Insert(1.03f, youWonPanel.DOSizeDelta(_panelSize, 0.25f).SetEase(Ease.OutBack));
        intro.Insert(totalAt, CountUp(totalWinText, totalWin));
        intro.Insert(starAt, star.DOAnchorPos(_starPos, 0.15f).SetEase(Ease.OutQuad));
        intro.Insert(starAt, star.DOScale(1f, 0.15f).SetEase(Ease.OutQuad));
        intro.Insert(starAt, star.DOLocalRotate(Vector3.zero, 0.15f).SetEase(Ease.OutQuad));
        intro.InsertCallback(collectAt, () => collectButton.gameObject.SetActive(true));
        intro.Insert(collectAt, collectButton.image.DOFade(1f, 0.12f));
        intro.Insert(collectAt, collectButton.transform.DOPunchScale(Vector3.one * 0.16f, 0.4f, 3, 0.6f));

        yield return new WaitUntil(() => _collected);
        intro.Complete();

        // COLLECT: amounts and dim go at once, the panel folds down (title lifts first), then the game area goes black.
        coinWinText.text = totalWinText.text = "";
        SetAlpha(blackBg, 0f);
        blackBg.transform.SetAsLastSibling(); // on top of the popup now, so the fade to black covers it too

        Sequence exit = DOTween.Sequence().SetLink(gameObject);
        exit.Insert(0f, youWonPanel.DOSizeDelta(new Vector2(_panelSize.x, 200f), 0.45f).SetEase(Ease.InBack));
        exit.Insert(0.15f, star.DOScale(1.4f, 0.3f));
        foreach (Graphic graphic in _panelGraphics) exit.Insert(0.25f, graphic.DOFade(0f, 0.15f));
        exit.Insert(0.35f, collectButton.image.DOFade(0f, 0.15f));
        exit.Insert(0.25f, blackBg.DOFade(1f, 0.45f));
        yield return exit.WaitForCompletion();

        totalWinPanel.localScale = Vector3.zero; // so the fade back shows only the game
        // Free spins will swap back to the base game here, while the screen is black.
        yield return new WaitForSeconds(blackHold);
        yield return blackBg.DOFade(0f, 0.3f).SetLink(gameObject).WaitForCompletion();
        gameObject.SetActive(false);
    }

    private void ResetState()
    {
        _collected = false;
        _group.alpha = 0f;
        blackBg.transform.SetAsFirstSibling();
        SetAlpha(blackBg, _dimAlpha);
        foreach (Graphic graphic in _panelGraphics) SetAlpha(graphic, 1f);
        SetAlpha(coinWinTitle, 0f);
        coinWinText.text = totalWinText.text = "";

        // Thin bar on the title line, as on the clip's first popup frame.
        youWonPanel.sizeDelta = new Vector2(_panelSize.x, 180f);
        youWonPanel.anchoredPosition = _panelPos + new Vector2(0f, 260f);
        youWonPanel.localScale = new Vector3(0.9f, 1f, 1f);
        totalWinPanel.localScale = Vector3.one * 0.3f;

        star.anchoredPosition = _starPos + StarFlyOffset;
        star.localScale = Vector3.zero;
        star.localEulerAngles = new Vector3(0f, 0f, 30f);

        collectButton.gameObject.SetActive(false);
        collectButton.transform.localScale = Vector3.one;
        SetAlpha(collectButton.image, 0f);
    }

    private Tween CountUp(TMP_Text text, double amount) =>
        DOVirtual.Float(0f, (float)amount, countDuration, v => text.text = UIManager.ToSpriteString(v))
            .SetEase(Ease.Linear)
            .OnComplete(() => text.text = UIManager.ToSpriteString(amount));

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }
}
