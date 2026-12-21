using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Free games TOTAL WIN popup, timed against Graphics/SS/TotalWinPopup.mov (times below are seconds from the popup's first frame).
[RequireComponent(typeof(CanvasGroup))]
public class TotalWinPopup : MonoBehaviour
{
    private const float StarAt = 2.53f; // the first star leaves the screen corner as TOTAL WIN finishes counting
    private const float StarEntryTime = 0.17f;
    private const float StarSlidePause = 0.5f;
    private const float StarSlideTime = 0.25f;
    private const float CollectAfterStars = 0.6f;

    [Header("Popup Parts")]
    [SerializeField] private Image blackBg;
    [SerializeField] private RectTransform youWonPanel; // pivot at the bottom: changing its height moves the title, the COIN WIN row stays put
    [Tooltip("Green, yellow, red star (StartImage and two copies), children of YouWonPanel. Only the colours won show.")]
    [SerializeField] private List<RectTransform> stars;
    [Tooltip("SpotLightAnimation: the light rays behind the star (Graphics/Rework/Rays). Skipped while it has no frames.")]
    [SerializeField] private ImageAnimation spotlight;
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
    [Tooltip("Distance between star centres when more than one colour won.")]
    [SerializeField] private float starSpacing = 420f;
    [Tooltip("With three stars, the green and red ones shrink to this share of their scene scale as they slide out, so all three fit.")]
    [SerializeField] private float sideStarScale = 0.8f;

    private CanvasGroup _group;
    private Graphic[] _panelGraphics;
    private Vector2 _panelSize;
    private Vector2 _panelPos;
    private Vector2 _starCentre;
    private RectTransform _screen; // root canvas: the stars come in from its top-right corner
    private Image _spotlightImage;
    private readonly List<RectTransform> _shownStars = new List<RectTransform>(3);
    private float[] _starScales; // each star's scene scale: its size once landed
    private Canvas _collectCanvas;
    private float _dimAlpha;
    private bool _collected;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _panelGraphics = youWonPanel.GetComponentsInChildren<Graphic>(true);
        _panelSize = youWonPanel.sizeDelta;
        _panelPos = youWonPanel.anchoredPosition;
        _starCentre = stars.Count > 0 ? stars[0].anchoredPosition : Vector2.zero;
        _starScales = new float[stars.Count];
        for (int i = 0; i < stars.Count; i++) _starScales[i] = stars[i].localScale.x;
        _screen = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        if (spotlight) _spotlightImage = spotlight.GetComponent<Image>();
        _dimAlpha = blackBg.color.a;
        collectButton.onClick.AddListener(() => _collected = true);
        // Its own sorting, so nothing else in MainCanvas (the total box included) can draw over COLLECT or take its taps.
        _collectCanvas = collectButton.gameObject.AddComponent<Canvas>();
        collectButton.gameObject.AddComponent<GraphicRaycaster>();
    }

    /// <summary>
    /// Shows the popup, counts both amounts, brings in one star per colour won (starsWon: green, yellow, red),
    /// waits for COLLECT, then fades the game area to black and back.
    /// onCollect runs on COLLECT; onScreenBlack runs while the screen is fully black (swap scenes there).
    /// Run it from the caller's coroutine: the last step deactivates this object.
    /// </summary>
    internal IEnumerator Play(double coinWin, double totalWin, IReadOnlyList<bool> starsWon, Action onCollect, Action onScreenBlack)
    {
        gameObject.SetActive(true);
        ResetState();

        float coinAt = 0.5f;
        float totalAt = coinAt + countDuration + 0.02f;

        Sequence intro = DOTween.Sequence().SetLink(gameObject);
        intro.Insert(0f, _group.DOFade(1f, 0.12f));
        // Opens from a thin bar on the title line: the top lifts a little, the bottom drops.
        intro.Insert(0.03f, youWonPanel.DOSizeDelta(new Vector2(_panelSize.x, collapsedHeight), 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, youWonPanel.DOAnchorPosY(_panelPos.y, 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, youWonPanel.DOScaleX(1f, 0.25f).SetEase(Ease.OutBack));
        intro.Insert(0.03f, totalWinPanel.DOScale(1f, 0.27f).SetEase(Ease.OutBack));
        intro.Insert(0.2f, coinWinTitle.DOFade(1f, 0.08f));
        intro.Insert(coinAt, CountUp(coinWinText, coinWin));
        // Grows upward mid-count to make room for the star, then the light rays come up behind it.
        intro.Insert(0.95f, youWonPanel.DOSizeDelta(_panelSize, 0.2f).SetEase(Ease.OutBack));
        intro.InsertCallback(1.2f, StartSpotlight);
        intro.Insert(totalAt, CountUp(totalWinText, totalWin));

        yield return new WaitForSeconds(StarAt);
        yield return StarsIn(starsWon);
        yield return new WaitForSeconds(CollectAfterStars);

        collectButton.gameObject.SetActive(true);
        _collectCanvas.overrideSorting = true; // set on every show: Unity can drop it on a canvas that was inactive
        _collectCanvas.sortingOrder = 1;
        collectButton.image.DOFade(1f, 0.12f).SetLink(gameObject);
        collectButton.transform.DOPunchScale(Vector3.one * 0.16f, 0.4f, 3, 0.6f).SetLink(gameObject);

        yield return new WaitUntil(() =>
        {
            LogTapTarget();
            return _collected;
        });
        intro.Complete();
        onCollect?.Invoke();

        // COLLECT: amounts and dim go at once; the stars shrink a little while the title lifts, then the panel folds
        // down as the stars grow and fade, and the game area goes black (clip 13.78-14.44).
        coinWinText.text = totalWinText.text = "";
        SetAlpha(blackBg, 0f);
        blackBg.transform.SetAsLastSibling(); // on top of the popup now, so the fade to black covers it too

        Sequence exit = DOTween.Sequence().SetLink(gameObject);
        exit.Insert(0f, youWonPanel.DOSizeDelta(new Vector2(_panelSize.x, 200f), 0.45f).SetEase(Ease.InBack));
        foreach (RectTransform star in _shownStars)
        {
            float scale = star.localScale.x;
            exit.Insert(0f, star.DOScale(scale * 0.85f, 0.2f));
            exit.Insert(0.3f, star.DOScale(scale * 1.4f, 0.2f));
        }
        foreach (Graphic graphic in _panelGraphics) exit.Insert(0.3f, graphic.DOFade(0f, 0.2f));
        exit.Insert(0.3f, collectButton.image.DOFade(0f, 0.2f));
        exit.Insert(0.35f, blackBg.DOFade(1f, 0.3f));
        yield return exit.WaitForCompletion();

        totalWinPanel.localScale = Vector3.zero; // so the fade back shows only the game
        onScreenBlack?.Invoke();
        yield return new WaitForSeconds(blackHold);
        yield return blackBg.DOFade(0f, 0.3f).SetLink(gameObject).WaitForCompletion();
        gameObject.SetActive(false);
    }

    /// <summary>The bottom TAKE does what COLLECT does, once COLLECT is showing.</summary>
    internal void Collect()
    {
        if (collectButton.gameObject.activeInHierarchy) _collected = true;
    }

    /// <summary>
    /// Arrival order and x offset from the centre of each won colour's star (0 green, 1 yellow, 2 red).
    /// The stars end evenly spaced and centred, in colour order. Side stars arrive first, left to right, and the
    /// centre one last, so a star always lands on an empty centre.
    /// </summary>
    public static List<(int colour, float offsetX)> StarLayout(IReadOnlyList<bool> won, float spacing)
    {
        var colours = new List<int>(3);
        for (int i = 0; i < won.Count; i++)
            if (won[i]) colours.Add(i);

        var order = new List<(int colour, float offsetX)>(colours.Count);
        int centre = -1;
        for (int slot = 0; slot < colours.Count; slot++)
        {
            float offsetX = (slot - (colours.Count - 1) * 0.5f) * spacing;
            if (offsetX == 0f) centre = colours[slot];
            else order.Add((colours[slot], offsetX));
        }
        if (centre >= 0) order.Add((centre, 0f));
        return order;
    }

    // Each star comes in small and spinning from the screen's top-right corner to the centre (clip 3.83-4.00);
    // a side star then waits and slides out to its place. With two stars, each flies straight to its place.
    private IEnumerator StarsIn(IReadOnlyList<bool> starsWon)
    {
        Vector3[] corners = new Vector3[4];
        _screen.GetWorldCorners(corners);

        List<(int colour, float offsetX)> layout = StarLayout(starsWon, starSpacing);
        bool crowded = layout.Count == 3;
        bool direct = layout.Count == 2;
        foreach ((int colour, float offsetX) in layout)
        {
            if (colour >= stars.Count) continue;
            RectTransform star = stars[colour];
            float rest = _starScales[colour];
            _shownStars.Add(star);
            star.gameObject.SetActive(true);
            star.position = corners[2];
            star.localScale = Vector3.one * (0.2f * rest);
            star.localEulerAngles = new Vector3(0f, 0f, 180f);

            Sequence entry = DOTween.Sequence().SetLink(gameObject);
            entry.Join(star.DOAnchorPos(_starCentre + new Vector2(direct ? offsetX : 0f, 0f), StarEntryTime).SetEase(Ease.OutQuad));
            entry.Join(star.DOScale(rest, StarEntryTime).SetEase(Ease.OutBack));
            entry.Join(star.DOLocalRotate(Vector3.zero, StarEntryTime).SetEase(Ease.OutQuad));
            yield return entry.WaitForCompletion();

            if (offsetX == 0f || direct) continue;
            yield return new WaitForSeconds(StarSlidePause);
            Sequence slide = DOTween.Sequence().SetLink(gameObject);
            slide.Join(star.DOAnchorPosX(_starCentre.x + offsetX, StarSlideTime).SetEase(Ease.OutCubic));
            if (crowded) slide.Join(star.DOScale(rest * sideStarScale, StarSlideTime).SetEase(Ease.OutCubic));
            yield return slide.WaitForCompletion();
        }
    }

    // shortcut: temporary COLLECT diagnosis, logs what each tap hits while COLLECT waits; remove once COLLECT works in a build.
    private void LogTapTarget()
    {
        if (Pointer.current == null || !Pointer.current.press.wasReleasedThisFrame || EventSystem.current == null) return;
        var pointer = new PointerEventData(EventSystem.current) { position = Pointer.current.position.ReadValue() };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        string top = hits.Count > 0 ? hits[0].gameObject.name : "nothing";
        Debug.Log($"[TotalWinPopup] tap hit: {top}, COLLECT listener fired: {_collected}");
    }

    private void StartSpotlight()
    {
        if (!spotlight || spotlight.textureArray is not { Count: > 0 }) return;
        spotlight.gameObject.SetActive(true); // before StartAnimation: Invoke doesn't run on inactive objects
        spotlight.StartAnimation();
        SetAlpha(_spotlightImage, 0f);
        _spotlightImage.DOFade(1f, 0.3f).SetLink(gameObject);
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

        _shownStars.Clear();
        foreach (RectTransform star in stars)
        {
            star.DOKill();
            star.gameObject.SetActive(false);
            star.anchoredPosition = _starCentre;
        }

        if (spotlight)
        {
            if (spotlight.gameObject.activeInHierarchy) spotlight.StopAnimation(); // its Image is only set once it has woken
            spotlight.gameObject.SetActive(false);
        }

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
