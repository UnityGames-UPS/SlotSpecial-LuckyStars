using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays the Jackpot Bonus (free games) screens, timed against Graphics/SS/FreeSpins.mov and then TotalWinPopup.mov.
/// SlotManager spins the reels and calls, in order: Enter, then OnSpinStarted + ShowSpinResult per spin, then Exit.
/// Reel i lands coins in column i: green (mini), yellow (grand), red (major).
/// </summary>
public class JackpotBonusManager : MonoBehaviour
{
    // ImageAnimation's frame delay is IdealFrameTime * frame count / AnimationSpeed.
    private const float IdealFrameTime = 0.0416666679f;

    [Header("Screens")]
    [Tooltip("FreeSpinIntroObject: YOU WON ... N SPINS with START, shown before the fade into the bonus.")]
    [SerializeField] private JackpotIntroPopup introPopup;
    [SerializeField] private GameObject baseGameRoot;
    [SerializeField] private GameObject bonusRoot;
    [Tooltip("Black Image over the game area (not the bottom bar), inactive. The bonus fades in and out through it.")]
    [SerializeField] private Image blackOverlay;

    [Header("Star Columns")]
    [Tooltip("Green, yellow, red: the same order as the bonus reels.")]
    [SerializeField] private List<BonusColumn> columns;
    [Tooltip("Tint of a column star until a coin fills it; a filled star shows its own colour.")]
    [SerializeField] private Color emptySpotColor = new Color(0.557f, 0.557f, 0.557f, 1f);

    [Header("Reel Cells (one per bonus reel)")]
    [Tooltip("The Symbol on BonusObjects/SlotBorder/Animation/Slot…; stars fly from here.")]
    [SerializeField] private List<RectTransform> cells;
    [Tooltip("That Symbol's WinText.")]
    [SerializeField] private List<TMP_Text> cellValueTexts;

    [Header("Spin Counter")]
    [Tooltip("Left number (RemainingSpinCount): the spin being played.")]
    [SerializeField] private TMP_Text playedSpinsText;
    [Tooltip("Right number (TotalSpinCount): all spins won so far.")]
    [SerializeField] private TMP_Text totalSpinsText;

    [Header("Extra Spins")]
    [SerializeField] private GameObject extraSpinPanel;
    [Tooltip("ExtraSpinPanel/TextPanel: pops in and punches out.")]
    [SerializeField] private RectTransform extraSpinTextPanel;
    [SerializeField] private TMP_Text addedSpinText;

    [Header("Total Box")]
    [Tooltip("FreeSpinTotalWinPanel: appears at the end and collects the stars. Its ImageAnimation plays the frames below.")]
    [SerializeField] private RectTransform totalBox;
    [SerializeField] private TMP_Text totalBoxText;
    [Tooltip("Graphics/Rework/Star collection box 1: the box fading in and swinging into place.")]
    [SerializeField] private List<Sprite> boxAppearFrames;
    [Tooltip("Graphics/Rework/Star collection box: the bump each time a star hits the box.")]
    [SerializeField] private List<Sprite> boxHitFrames;

    [Header("Flying Stars")]
    [Tooltip("Parent for the flying stars, drawn above the columns, reels and box.")]
    [SerializeField] private RectTransform flyLayer;
    [Tooltip("How far (UI px) a flight's midpoint is raised, so stars travel on a slight arc.")]
    [SerializeField] private float flyArc = 60f;
    [Tooltip("Sparkles a flying star leaves per second.")]
    [SerializeField] private float sparkleRate = 60f;
    [Tooltip("Seconds a sparkle takes to fade and shrink away.")]
    [SerializeField] private float sparkleLife = 0.4f;
    [Tooltip("How far (UI px) from the star's centre a sparkle can appear.")]
    [SerializeField] private float sparkleSpread = 30f;

    [Header("Managers")]
    [SerializeField] private UIManager uiManager;
    [SerializeField] private AudioController audioController;
    [SerializeField] private TotalWinPopup totalWinPopup;

    [Header("Timings (seconds, from the clip)")]
    [SerializeField] private float fadeToBlack = 0.3f;
    [SerializeField] private float blackHold = 0.8f;
    [SerializeField] private float fadeFromBlack = 0.4f;
    [Tooltip("A landed coin's star sits on its cell showing the value this long before it flies.")]
    [SerializeField] private float valueShowTime = 0.5f;
    [SerializeField] private float coinFlyTime = 0.45f;
    [Tooltip("After the last star lands, before the WIN count.")]
    [SerializeField] private float afterFliesGap = 0.5f;
    [Tooltip("WIN count-up time = base + per coin landed this spin.")]
    [SerializeField] private float winCountBase = 0.9f;
    [SerializeField] private float winCountPerCoin = 1.2f;
    [Tooltip("Next spin this long after the WIN count ends.")]
    [SerializeField] private float afterCountGap = 0.5f;
    [Tooltip("Next spin this long after a spin with nothing landed.")]
    [SerializeField] private float deadSpinGap = 1f;
    [SerializeField] private float extraSpinDelay = 0.5f;
    [SerializeField] private float extraSpinHold = 2.4f;
    [Tooltip("Next spin this long after the +N panel goes.")]
    [SerializeField] private float afterExtraSpinGap = 1.4f;
    [Tooltip("How long the box's appear frames play.")]
    [SerializeField] private float boxAppearTime = 0.45f;
    [Tooltip("How long the box's hit frames play.")]
    [SerializeField] private float boxHitTime = 0.3f;
    [Tooltip("First star leaves this long after the box starts appearing.")]
    [SerializeField] private float firstCollectDelay = 0.2f;
    [SerializeField] private float collectFlyTime = 0.8f;
    [Tooltip("Degrees the outline turns on its way to the box.")]
    [SerializeField] private float collectSpin = 60f;
    [Tooltip("Gap between one star reaching the box and the next leaving.")]
    [SerializeField] private float collectGap = 0.45f;
    [SerializeField] private float popupDelay = 0.2f;

    private ImageAnimation _boxAnimation;
    private SparkleTrail _sparkles;

    private void Awake()
    {
        foreach (BonusColumn column in columns) column.Cache();
        totalBox.TryGetComponent(out _boxAnimation);
        _sparkles = new SparkleTrail(flyLayer, sparkleLife);
        ShowBaseGame(); // the game opens on the base reels whatever state the scene was saved in
    }

    /// <summary>Shows the intro until START, fades to black, swaps the base reels for the bonus screen at 0 / N, fades back.</summary>
    internal IEnumerator Enter(JackpotBonusResult bonus)
    {
        yield return introPopup.Play(bonus.totalSpins);
        yield return FadeBlack(1f, fadeToBlack);

        baseGameRoot.SetActive(false);
        bonusRoot.SetActive(true);
        ResetColumns();
        BonusLine[] lines = bonus.Lines;
        for (int i = 0; i < columns.Count && i < lines.Length; i++)
        {
            if (columns[i].jackpotText && lines[i] != null)
                columns[i].jackpotText.text = UIManager.ToSpriteString(lines[i].jackpotAmount, "0.##");
        }
        SetCounter(0, bonus.totalSpins);
        ClearCells();
        extraSpinPanel.SetActive(false);
        totalBox.gameObject.SetActive(false);
        uiManager.UpdateWin(0);
        uiManager.SetBonusStopButton(false);

        yield return new WaitForSeconds(blackHold);
        yield return FadeBlack(0f, fadeFromBlack);
    }

    /// <summary>The counter moves on as the reels start, as in the clip; bonus is the state before this spin.</summary>
    internal void OnSpinStarted(JackpotBonusResult bonus)
    {
        SetCounter(bonus.PlayedSpins + 1, bonus.totalSpins);
        ClearCells();
    }

    /// <summary>
    /// Coins fly to their columns one at a time, the landed stars play their win (playStarWins, owned by
    /// SlotManager), WIN counts up, then any +N spins show, with the landed +1 spins playing theirs (playFreeSpinWins).
    /// </summary>
    internal IEnumerator ShowSpinResult(JackpotBonusResult bonus, Action<BonusSpot[]> playStarWins,
        Action<BonusSpot[]> playFreeSpinWins)
    {
        BonusSpot[] spots = bonus.currentBonusReel?.Spots ?? Array.Empty<BonusSpot>();
        BonusLine[] lines = bonus.Lines;
        int coins = 0;

        for (int reel = 0; reel < spots.Length && reel < columns.Count; reel++)
        {
            BonusSpot spot = spots[reel];
            if (spot == null || !spot.IsCoin) continue;
            coins++;

            // One spot per reel per spin, so this spin's coin is the line's newest spot.
            BonusColumn column = columns[reel];
            // Once the column is full, later stars keep going to its top spot.
            int index = Mathf.Min(lines[reel]?.collectedSpots ?? 0, column.spots.Count) - 1;
            if (index < 0)
            {
                Debug.LogWarning($"[JackpotBonusManager] Reel {reel} coin landed but its line has no collected spots.");
                continue;
            }
            yield return FlyStar(column, cells[reel], (RectTransform)column.spots[index].transform, spot.valueCash,
                valueShowTime, coinFlyTime, collecting: false);
            LightSpot(column, index, index == column.spots.Count - 1 ? TopSpotValue(lines[reel], index) : spot.valueCash);

            if (lines[reel].jackpotWon)
            {
                // shortcut: no reference or sample for a full line's jackpot; its cash is in totalBonusWinCash. Add the jackpot visual once one exists.
                Debug.LogWarning($"[JackpotBonusManager] {lines[reel].name} jackpot won: {lines[reel].jackpotAmount}");
            }
        }

        if (coins > 0) yield return new WaitForSeconds(afterFliesGap);
        // The flier carried the value up; the cells show theirs again with the WIN count, as in the clip.
        for (int reel = 0; reel < spots.Length; reel++)
        {
            if (spots[reel] is { IsCoin: true }) SetCellValue(reel, spots[reel].valueCash);
        }
        playStarWins(spots);
        if (coins > 0)
        {
            float countTime = winCountBase + winCountPerCoin * coins;
            uiManager.UpdateWin(bonus.totalBonusWinCash, true, countTime);
            yield return new WaitForSeconds(countTime);
        }

        int spinsAdded = bonus.SpinsAddedThisSpin; // only when a +1 spin symbol landed this spin
        if (spinsAdded > 0)
        {
            yield return new WaitForSeconds(extraSpinDelay);
            playFreeSpinWins(spots); // ShowExtraSpins shows the +N overlay on its first frame: the +1 spins animate with it
            yield return ShowExtraSpins(bonus, spinsAdded);
            yield return new WaitForSeconds(afterExtraSpinGap);
        }
        else
        {
            yield return new WaitForSeconds(coins > 0 ? afterCountGap : deadSpinGap);
        }
    }

    /// <summary>
    /// Shows TAKE, brings in the box, flies every collected star into it, then runs the TOTAL WIN popup.
    /// COLLECT pays finalBalance; the base game comes back while the popup's screen is black.
    /// </summary>
    internal IEnumerator Exit(JackpotBonusResult bonus, double finalBalance)
    {
        uiManager.ShowTakeButton(totalWinPopup.Collect);
        ShowBox();

        double sum = 0;
        bool first = true;
        BonusLine[] lines = bonus.Lines;
        for (int c = 0; c < columns.Count && c < lines.Length; c++)
        {
            BonusLine line = lines[c];
            if (line?.coinValues == null) continue;
            if (line.lineMultiplier > 1)
            {
                // shortcut: no reference for line multipliers; TOTAL WIN still includes them via totalBonusWinCash. Show them once a reference exists.
                Debug.LogWarning($"[JackpotBonusManager] {line.name} multiplier x{line.lineMultiplier} isn't shown.");
            }

            int last = columns[c].spots.Count - 1;
            int count = Mathf.Min(line.collectedSpots, Mathf.Min(line.coinValues.Count, last + 1));
            for (int k = 0; k < count; k++)
            {
                yield return new WaitForSeconds(first ? firstCollectDelay : collectGap);
                first = false;

                double value = k == last ? TopSpotValue(line, k) : line.coinValues[k];
                yield return FlyStar(columns[c], (RectTransform)columns[c].spots[k].transform, totalBox, value,
                    0f, collectFlyTime, collecting: true);
                sum += value;
                totalBoxText.text = UIManager.ToSpriteString(sum);
                PlayBoxFrames(boxHitFrames, boxHitTime);
            }
        }

        yield return new WaitForSeconds(popupDelay);
        totalBox.SetAsLastSibling(); // above TotalWin's dim: the clip keeps the box bright behind the popup
        bool[] starsWon = Array.ConvertAll(lines, l => l != null && l.collectedSpots > 0);
        audioController.PlayBonusTotalWin();
        yield return totalWinPopup.Play(bonus.CoinWin, bonus.totalBonusWinCash, starsWon,
            onCollect: () =>
            {
                totalBox.gameObject.SetActive(false); // the box goes the moment COLLECT is tapped
                uiManager.HideTakeButton();
                uiManager.UpdateWin(0);
                uiManager.UpdateBalance(finalBalance, true);
                uiManager.currentBalance = finalBalance;
            },
            onScreenBlack: ShowBaseGame);
    }

    private IEnumerator ShowExtraSpins(JackpotBonusResult bonus, int spinsAdded)
    {
        addedSpinText.text = UIManager.ToSpriteString("+" + spinsAdded);
        totalSpinsText.text = UIManager.ToSpriteString(bonus.totalSpins); // the total goes up as the panel pops, as in the clip

        extraSpinPanel.SetActive(true);
        extraSpinTextPanel.localScale = Vector3.zero;
        extraSpinTextPanel.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetLink(extraSpinPanel);
        yield return new WaitForSeconds(extraSpinHold);
        yield return extraSpinTextPanel.DOPunchScale(Vector3.one * 0.15f, 0.2f, 4).SetLink(extraSpinPanel).WaitForCompletion();
        extraSpinPanel.SetActive(false);
    }

    // Reel -> column (collecting false): the star and value sit on the cell for holdTime, pop, then arc into the
    // spot, shrinking to its size if that is smaller. Column -> box (collecting true): the outline turns a little on its way into the box.
    // Timed against FreeSpins.mov (9.9-11.6 and 34.6-35.7). Stars fly one at a time, so each column reuses its flier.
    private IEnumerator FlyStar(BonusColumn column, RectTransform from, RectTransform to, double value,
        float holdTime, float time, bool collecting)
    {
        FlyingStar flier = column.GetFlier(flyLayer);
        RectTransform star = flier.Rect;
        star.DOKill();
        star.position = from.position;
        star.localEulerAngles = Vector3.zero;
        float startScale = ScaleToMatch(star, from);
        star.localScale = Vector3.one * startScale;
        flier.Show(collecting, value);

        if (holdTime > 0f)
        {
            yield return new WaitForSeconds(holdTime);
            yield return star.DOScale(startScale * 1.15f, 0.05f).SetLink(star.gameObject).WaitForCompletion();
        }

        ImageAnimation arrow = collecting ? null : column.arrow; // the column's arrows loop while a star flies into it
        if (arrow) arrow.StartAnimation();
        Vector3 end = to.position;
        Vector3 mid = Vector3.Lerp(star.position, end, 0.5f) + Vector3.up * (flyArc * flyLayer.lossyScale.y);
        Sequence flight = DOTween.Sequence().SetLink(star.gameObject);
        if (column.sparkle && sparkleRate > 0f)
        {
            float interval = 1f / sparkleRate;
            float sinceSparkle = 0f;
            flight.OnUpdate(() =>
            {
                for (sinceSparkle += Time.deltaTime; sinceSparkle >= interval; sinceSparkle -= interval)
                {
                    Vector3 offset = UnityEngine.Random.insideUnitCircle * (sparkleSpread * flyLayer.lossyScale.x);
                    _sparkles.Emit(column.sparkle, star.position + offset,
                        UnityEngine.Random.Range(column.sparkleSize.x, column.sparkleSize.y));
                }
            });
        }
        flight.Join(star.DOPath(new[] { mid, end }, time, PathType.CatmullRom).SetEase(Ease.InOutSine));
        if (collecting)
            flight.Join(star.DOLocalRotate(new Vector3(0f, 0f, -collectSpin), time, RotateMode.FastBeyond360).SetEase(Ease.Linear));
        else
            // The upper spots are drawn up to 2x the reel cell (190 -> 390 px); the star keeps its reel size rather than grow.
            flight.Join(star.DOScale(Mathf.Min(ScaleToMatch(star, to), startScale), time).SetEase(Ease.InQuad));
        yield return flight.WaitForCompletion();
        flier.Land();
        if (arrow) arrow.StopAnimation(); // back to its first frame, the column's resting art
    }

    // Local scale that makes star as tall on screen as target.
    private static float ScaleToMatch(RectTransform star, RectTransform target)
    {
        float starHeight = star.rect.height * star.parent.lossyScale.y;
        return starHeight > 0f ? target.rect.height * target.lossyScale.y / starHeight : 1f;
    }

    // The top spot holds every star from there up once the column is full, so it shows (and pays) their total.
    private static double TopSpotValue(BonusLine line, int topIndex) => line.coinValues?.Skip(topIndex).Sum() ?? 0;

    private static void LightSpot(BonusColumn column, int index, double value)
    {
        Image spot = column.spots[index];
        spot.color = Color.white; // a filled star shows its own colour
        TMP_Text text = column.spotTexts[index];
        if (text)
        {
            text.text = UIManager.ToSpriteString(value);
            text.gameObject.SetActive(true);
        }
        spot.transform.DOComplete();
        spot.transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6).SetLink(spot.gameObject);
    }

    // The appear frames carry the box's whole entrance (fade in and swing), so the box itself doesn't move.
    private void ShowBox()
    {
        totalBoxText.text = UIManager.ToSpriteString(0);
        totalBox.gameObject.SetActive(true); // before StartAnimation: Invoke doesn't run on inactive objects
        PlayBoxFrames(boxAppearFrames, boxAppearTime);
    }

    // Plays frames once over duration; a new call restarts from its first frame, so hits never stack.
    private void PlayBoxFrames(List<Sprite> frames, float duration)
    {
        if (!_boxAnimation || frames == null || frames.Count == 0 || duration <= 0f) return;
        _boxAnimation.textureArray = frames;
        _boxAnimation.doLoopAnimation = false;
        _boxAnimation.AnimationSpeed = IdealFrameTime * frames.Count * frames.Count / duration;
        _boxAnimation.StartAnimation();
    }

    private void SetCellValue(int reel, double value)
    {
        if (reel >= cellValueTexts.Count || !cellValueTexts[reel]) return;
        cellValueTexts[reel].text = UIManager.ToSpriteString(value);
        cellValueTexts[reel].gameObject.SetActive(true);
    }

    private void ClearCells()
    {
        foreach (TMP_Text text in cellValueTexts)
            if (text) text.gameObject.SetActive(false);
    }

    private void ResetColumns()
    {
        foreach (BonusColumn column in columns)
        {
            for (int i = 0; i < column.spots.Count; i++)
            {
                column.spots[i].color = i == column.spots.Count - 1 ? Color.white : emptySpotColor; // the top spot never greys out
                if (column.spotTexts[i]) column.spotTexts[i].gameObject.SetActive(false);
            }
        }
    }

    private void SetCounter(int played, int total)
    {
        playedSpinsText.text = UIManager.ToSpriteString(played);
        totalSpinsText.text = UIManager.ToSpriteString(total);
    }

    private void ShowBaseGame()
    {
        foreach (BonusColumn column in columns)
            if (column.flier != null) column.flier.Rect.gameObject.SetActive(false);
        ClearCells();
        extraSpinPanel.SetActive(false);
        totalBox.gameObject.SetActive(false);
        ResetColumns();
        bonusRoot.SetActive(false);
        baseGameRoot.SetActive(true);
    }

    private IEnumerator FadeBlack(float alpha, float time)
    {
        if (!blackOverlay) yield break;

        if (alpha > 0f)
        {
            Color color = blackOverlay.color;
            color.a = 0f;
            blackOverlay.color = color;
            blackOverlay.gameObject.SetActive(true);
        }
        yield return blackOverlay.DOFade(alpha, time).SetLink(blackOverlay.gameObject).WaitForCompletion();
        if (alpha <= 0f) blackOverlay.gameObject.SetActive(false);
    }
}

/// <summary>One star column of the bonus: the line its reel fills, bottom to top.</summary>
[Serializable]
public class BonusColumn
{
    [Tooltip("The 6 star spots, bottom to top.")]
    public List<Image> spots = new List<Image>(6);
    [Tooltip("The jackpot amount label above the column (…WinPanel/WinText).")]
    public TMP_Text jackpotText;
    [Tooltip("This colour's …TrailObject prefab: solid star (root), WinText and TrailEffect (outline). Reel to column flies all of it; column to box only the outline. Both leave sparkles.")]
    public RectTransform trailPrefab;
    [Tooltip("Sparkle sprite this colour's flying star leaves behind (Graphics/Asstes/FreeSpin/star*.png). None = no sparkles.")]
    public Sprite sparkle;
    [Tooltip("Sparkle size range in UI px (min, max).")]
    public Vector2 sparkleSize = new Vector2(50f, 100f);

    [NonSerialized] internal TMP_Text[] spotTexts;
    [NonSerialized] internal FlyingStar flier;
    [NonSerialized] internal ImageAnimation arrow; // on the spots' parent (…StarColumn / RedStarBorder)

    internal void Cache()
    {
        spotTexts = new TMP_Text[spots.Count];
        for (int i = 0; i < spots.Count; i++) spotTexts[i] = spots[i].GetComponentInChildren<TMP_Text>(true);
        if (spots.Count > 0) arrow = spots[0].transform.parent.GetComponent<ImageAnimation>();
    }

    internal FlyingStar GetFlier(Transform parent) => flier ??= new FlyingStar(trailPrefab, parent);
}

/// <summary>A spawned …TrailObject: the solid star (root Image), the outline (TrailEffect) and the value text.</summary>
internal sealed class FlyingStar
{
    internal readonly RectTransform Rect;
    private readonly Image _star;
    private readonly Image _outline;
    private readonly TMP_Text _text;

    internal FlyingStar(RectTransform prefab, Transform parent)
    {
        Rect = UnityEngine.Object.Instantiate(prefab, parent);
        _star = Rect.GetComponent<Image>();
        // The outline sits on TrailEffect next to its ParticleSystem; the sparkles now come from SparkleTrail, so it never plays.
        ParticleSystem particles = Rect.GetComponentInChildren<ParticleSystem>(true);
        _outline = particles ? particles.GetComponent<Image>() : null;
        _text = Rect.GetComponentInChildren<TMP_Text>(true);
        if (particles) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // As in FreeSpins.mov: the solid star and value fly from the reel to the column; only the outline goes on to the box.
    internal void Show(bool collecting, double value)
    {
        Rect.gameObject.SetActive(true);
        if (_star) _star.enabled = !collecting;
        if (_outline) _outline.enabled = true;
        if (!_text) return;
        _text.text = UIManager.ToSpriteString(value);
        _text.gameObject.SetActive(!collecting);
    }

    internal void Land()
    {
        if (_star) _star.enabled = false;
        if (_outline) _outline.enabled = false;
        if (_text) _text.gameObject.SetActive(false);
    }
}
