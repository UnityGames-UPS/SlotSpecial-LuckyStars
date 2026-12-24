using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using DG.Tweening;
using System;
using System.Collections;

public class SlotManager : MonoBehaviour
{
    private const int RedStarSymbolId = 1;
    private const int YellowStarSymbolId = 2;
    private const int ScatterSymbolId = 3;
    private const int GreenStarSymbolId = 4;
    private const int BonusFreeSpinSymbolId = 5; // +1 spin Star: free spins draw the backend's scatter (FREE_SPIN spot) as this

    [Header("Sprites")]
    [SerializeField] private Sprite[] _symbolSprites;
    [SerializeField] private List<SymbolFrames> symbolAnimations; // PNG sequence per symbol id
    [Tooltip("Relative chance of each symbol id (index) on shuffled reels; 0 = never.")]
    [SerializeField] private float[] shuffleWeights = { 4f, 1f, 1f, 1f, 1f, 0f };

    [Header("Slot Images")]
    [SerializeField] private List<SlotImage> _totalImages;
    [SerializeField] internal List<SlotImage> _resultImages;
    [SerializeField] private List<AnimSlot> winAnimationImages;
    [Tooltip("Each win animation cell's RippleAnimation child, same [reel].slotImages[row] layout as Win Animation Images.")]
    [SerializeField] private List<AnimSlot> rippleAnimationImages;

    [Header("Slots Transforms")]
    [SerializeField] private Transform[] _slotTransforms;
    [SerializeField] private RectTransform mainSlotTransform;

    [Header("Bgs")]
    [SerializeField] private GameObject landscapeBackground;
    [SerializeField] private GameObject portraitBackground;

    [Header("Bucks Pays")]
    [Tooltip("Value label per cell, same [reel].texts[row] layout as Result Images.")]
    [SerializeField] private List<ValueTextSlot> starValueTexts;
    [Tooltip("Tint for the cells that didn't pay while the wins show.")]
    [SerializeField] private Color dimmedSymbolColor = new Color(0.35f, 0.35f, 0.35f, 1f);
    [Tooltip("How long the paying stars show before the next step (win popup / next spin).")]
    [SerializeField] private float winDisplayDuration = 2f;

    [Header("Jackpot Bonus")]
    [Tooltip("The 3 bonus reels (BonusObjects/SlotBorder/Mask/Slot…), green, yellow, red.")]
    [SerializeField] private Transform[] bonusSlotTransforms;
    [Tooltip("Per bonus reel: the one visible (middle) Symbol cell the result lands on.")]
    [SerializeField] private List<SlotImage> bonusResultImages;
    [Tooltip("Per bonus reel: every cell, shuffled so the blur shows random symbols.")]
    [SerializeField] private List<SlotImage> bonusTotalImages;
    [Tooltip("Per bonus reel: the Symbol on BonusObjects/SlotBorder/Animation/Slot… that plays the star win.")]
    [SerializeField] private List<AnimSlot> bonusWinAnimationImages;
    [Tooltip("Per bonus reel: that Symbol's RippleAnimation.")]
    [SerializeField] private List<AnimSlot> bonusRippleImages;
    [SerializeField] private JackpotBonusManager jackpotBonusManager;

    [Header("Managers")]
    [SerializeField] private AudioController audioController;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private SocketIOManager socketManager;
    [SerializeField] private OrientationChange orientationChange;

    internal bool SocketConnected = false;
    internal bool _isAutoSpin = false;
    private bool _wasAutoSpinOn;
    private List<Tween> _alltweens = new List<Tween>();
    private Coroutine _autoSpinRoutine = null;
    private Coroutine _tweenRoutine;
    private bool _isSpinning = false;
    internal bool IsInBonus { get; private set; }
    private bool _stopSpinToggle;
    private float _spinDelay = 0.3f;
    private bool _isTurboOn;
    internal bool IsTurboOn => _isTurboOn;
    private bool isTweening = false;
    private readonly Dictionary<RectTransform, Vector2> _animCellSizes = new Dictionary<RectTransform, Vector2>(); // each win animation cell's own size

    internal enum SpinSpeed { Normal, Turbo, QuickSpin }
    internal SpinSpeed currentSpinSpeed = SpinSpeed.Normal;

    internal void SetSpinSpeed(SpinSpeed speed)
    {
        currentSpinSpeed = speed;
        _isTurboOn = (speed != SpinSpeed.Normal);
        _spinDelay = speed switch
        {
            SpinSpeed.Normal => 0.3f,
            SpinSpeed.Turbo => 0.2f,
            SpinSpeed.QuickSpin => 0.05f,
            _ => 0.3f
        };
    }

    #region Initial Functions

    private void Start()
    {
        shuffleSlotImages();

        //SetupSymbolClickHandlers();

    }

    private void SetupSymbolClickHandlers()
    {
        if (uiManager == null || _resultImages == null) return;

        for (int col = 0; col < _resultImages.Count; col++)
        {
            for (int row = 0; row < _resultImages[col].slotImages.Count; row++)
            {
                Image symbolImage = _resultImages[col].slotImages[row];
                if (symbolImage == null) continue;

                SymbolClickHandler handler = symbolImage.GetComponent<SymbolClickHandler>();
                if (handler == null) handler = symbolImage.gameObject.AddComponent<SymbolClickHandler>();
                handler.Init(col, row, this, uiManager);
            }
        }
    }

    internal void shuffleSlotImages(bool midTween = false) => shuffleSlotImages(_totalImages);

    private void shuffleSlotImages(List<SlotImage> images)
    {
        foreach (var slotImg in images)
        {
            for (int j = 0; j < slotImg.slotImages.Count; j++)
            {
                int symbolId = PickWeighted(shuffleWeights, UnityEngine.Random.value);
                if (symbolId >= _symbolSprites.Length) symbolId = 0;
                slotImg.slotImages[j].sprite = _symbolSprites[symbolId];
                slotImg.slotImages[j].preserveAspect = true;
                SetSymbolSize(slotImg.slotImages[j], symbolId);
            }
        }
    }

    /// <summary>
    /// Index picked with probability weights[i] / sum of weights for roll01 in [0, 1]; weights of 0 or less are never picked.
    /// </summary>
    public static int PickWeighted(IReadOnlyList<float> weights, float roll01)
    {
        float total = 0f;
        foreach (float weight in weights) total += Math.Max(weight, 0f);

        float target = roll01 * total;
        int last = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0f) continue;
            last = i;
            if (target < weights[i]) return i;
            target -= weights[i];
        }
        return last; // roll01 == 1: Random.value can return exactly 1
    }

    #endregion

    #region Autospin
    internal int autoSpinRoundsRemaining = -1;

    internal void AutoSpin()
    {
        if (!_isAutoSpin)
        {
            _isAutoSpin = true;

            if (_autoSpinRoutine != null)
            {
                StopCoroutine(_autoSpinRoutine);
                _autoSpinRoutine = null;
            }
            _autoSpinRoutine = StartCoroutine(AutoSpinCoroutine());
        }
    }

    internal void AutoSpin(int rounds)
    {
        autoSpinRoundsRemaining = rounds;
        AutoSpin();
    }

    internal void StopAutoSpin()
    {
        //_audioController.PlayButtonAudio();
        if (_isAutoSpin)
        {
            _isAutoSpin = false;
            _wasAutoSpinOn = false;
            autoSpinRoundsRemaining = -1;
            StartCoroutine(StopAutoSpinCoroutine());
        }
    }

    private IEnumerator AutoSpinCoroutine()
    {
        while (_isAutoSpin)
        {
            StartSlots(_isAutoSpin);
            yield return new WaitUntil(() => !_isSpinning);

            if (autoSpinRoundsRemaining > 0)
            {
                autoSpinRoundsRemaining--;
                uiManager.UpdateAutoPlayCount();
                if (autoSpinRoundsRemaining == 0)
                {
                    StopAutoSpin();
                    break;
                }
            }

            yield return new WaitForSeconds(_spinDelay);
        }
        if (_wasAutoSpinOn)
            _wasAutoSpinOn = false;
    }

    private IEnumerator StopAutoSpinCoroutine()
    {
        yield return new WaitUntil(() => !_isSpinning);
        _isAutoSpin = false;
        uiManager.SetAutoSpinButtonInteractable(true);
        if (_autoSpinRoutine != null)
        {
            StopCoroutine(_autoSpinRoutine);
            _autoSpinRoutine = null;
        }
        // The current spin just finished and autospin is now fully cancelled.
        // Tell UIManager to restore the spin button now that we are truly idle.
        uiManager.SetSpinButtonReady();
    }
    #endregion

    internal void RequestInstantStop()
    {
        if (isTweening)
        {
            _stopSpinToggle = true;
        }
    }

    private OrientationChange GetOrientationChange()
    {
        if (orientationChange != null) return orientationChange;
        orientationChange = FindFirstObjectByType<OrientationChange>();
        return orientationChange;
    }

    #region SlotSpin
    internal void StartSlots(bool autoSpin = false)
    {
        if (_isSpinning) return;

        if (!autoSpin)
        {
            if (_autoSpinRoutine != null)
            {
                StopCoroutine(_autoSpinRoutine);
                StopCoroutine(_tweenRoutine);
                _tweenRoutine = null;
                _autoSpinRoutine = null;
            }
        }
        _tweenRoutine = StartCoroutine(TweenRoutine());
    }

    private IEnumerator TweenRoutine()
    {
        _isSpinning = true;

        if (uiManager.currentBalance < uiManager.currentTotalBet)
        {
            StopAutoSpin();
            _isSpinning = false;
            yield return new WaitForSeconds(0.2f);
            uiManager.LowBalPopup();
            // OnSpinButtonPressed disabled spin/bet controls before this spin was rejected;
            // restore them so the player can lower the bet and spin again.
            uiManager.SetSpinButtonReady();
            uiManager.SetBetButtonsInteractable(true);
            yield break;
        }

        uiManager.UpdateBalance(uiManager.currentBalance - uiManager.currentTotalBet);
        uiManager.currentBalance = uiManager.currentBalance - uiManager.currentTotalBet;
        uiManager.UpdateWin(0.00);
        yield return null;

        ResetOverlays();

        yield return SpinReelsRoutine(_slotTransforms, _resultImages);

        // Reels have fully stopped — nothing left to instant-stop, so the stop button goes away
        // right here rather than staying visible through the win display.
        uiManager.HideStopButtonAfterReelsStopped();

        Payload payload = socketManager.resultData.payload;
        if (payload.winAmount > 0 || payload.isJackpotBonusTriggered)
        {
            yield return ShowWinsRoutine(payload);
        }

        // The trigger spin's own win shows first, then the bonus; _isSpinning stays true so autoplay waits.
        if (payload.isJackpotBonusTriggered)
        {
            yield return JackpotBonusRoutine(payload.jackpotBonus);
        }

        uiManager.currentBalance = socketManager.resultData.player.balance;

        _isSpinning = false;
        uiManager.SetSpinButtonReady();
    }

    // Spins the given reels, asks the backend for the result and lands it on results: matrix[row][reel].
    // Shared by the base game and the bonus: both reel sets have the same cell geometry.
    private IEnumerator SpinReelsRoutine(Transform[] reels, List<SlotImage> results)
    {
        isTweening = true;

        for (int i = 0; i < reels.Length; i++)
        {
            InitializeTweening(reels[i]);
        }
        audioController.PlayReelSpinning(true);

        socketManager.AccumulateResult(uiManager.betCounter);
        yield return new WaitUntil(() => socketManager.isResultdone);

        List<List<string>> matrix = socketManager.resultData.matrix;
        for (int j = 0; j < matrix.Count; j++)
        {
            for (int i = 0; i < matrix[j].Count; i++)
            {
                if (int.TryParse(matrix[j][i], out int symbolId))
                {
                    if (IsInBonus && symbolId == ScatterSymbolId) symbolId = BonusFreeSpinSymbolId;
                    results[i].slotImages[j].sprite = _symbolSprites[symbolId];
                    results[i].slotImages[j].preserveAspect = true;
                    SetSymbolSize(results[i].slotImages[j], symbolId);
                }
            }
        }

        bool isTurbo = currentSpinSpeed == SpinSpeed.Turbo;
        if (currentSpinSpeed == SpinSpeed.QuickSpin)
        {
            _stopSpinToggle = true;
        }

        if (!_stopSpinToggle && !isTurbo)
        {
            for (int i = 0; i < reels.Length; i++)
            {
                yield return new WaitForSeconds(0.2f);
                if (_stopSpinToggle) break;
            }
        }

        for (int i = 0; i < reels.Length; i++)
        {
            yield return StopTweening(reels[i], i, _stopSpinToggle || isTurbo);

            audioController.PlayReelStop();
            if (ReelHasStar(matrix, i)) audioController.PlayStarAppear();
            if (isTurbo && !_stopSpinToggle) yield return new WaitForSeconds(0.08f); // turbo: quick left→right stagger
        }
        isTweening = false;
        _stopSpinToggle = false;

        yield return _alltweens[^1].WaitForCompletion();
        KillAllTweens();
    }

    // True when the landed reel (column of matrix[row][reel]) shows a red, yellow or green star.
    private static bool ReelHasStar(List<List<string>> matrix, int reel)
    {
        for (int row = 0; row < matrix.Count; row++)
        {
            if (reel >= matrix[row].Count || !int.TryParse(matrix[row][reel], out int id)) continue;
            if (id == RedStarSymbolId || id == YellowStarSymbolId || id == GreenStarSymbolId) return true;
        }
        return false;
    }
    #endregion

    #region Jackpot Bonus

    // Free games, timed against Graphics/SS/FreeSpins.mov. Each bonus spin's result carries the
    // next bonus state; jackpotBonusManager plays the screens, this owns the spins.
    private IEnumerator JackpotBonusRoutine(JackpotBonusResult bonus)
    {
        if (bonus == null)
        {
            Debug.LogError("[SlotManager] Jackpot bonus triggered without a jackpotBonus payload; skipping the bonus.");
            yield break;
        }

        IsInBonus = true;
        // The trigger spin's balance already includes its own win; bonus wins are paid on COLLECT.
        uiManager.currentBalance = socketManager.resultData.player.balance;
        shuffleSlotImages(bonusTotalImages);
        yield return jackpotBonusManager.Enter(bonus);
        ResetOverlays(); // the base reels are hidden now; they come back clean after the bonus

        while (bonus.spinsRemaining > 0 && !bonus.isCompleted)
        {
            jackpotBonusManager.OnSpinStarted(bonus);
            ResetWinAnimations(bonusWinAnimationImages, bonusRippleImages, bonusResultImages);
            uiManager.SetBonusStopButton(true);
            yield return SpinReelsRoutine(bonusSlotTransforms, bonusResultImages);
            uiManager.SetBonusStopButton(false);

            JackpotBonusResult next = socketManager.resultData.payload?.jackpotBonus;
            if (next == null)
            {
                Debug.LogError("[SlotManager] Bonus spin result has no jackpotBonus; ending the bonus with the last known state.");
                break;
            }
            bonus = next;
            yield return jackpotBonusManager.ShowSpinResult(bonus, PlayBonusStarWins, PlayBonusFreeSpinWins);
        }

        yield return jackpotBonusManager.Exit(bonus, socketManager.resultData.player.balance);
        // The last spin's stars keep looping until here; clear them so the next bonus opens clean.
        ResetWinAnimations(bonusWinAnimationImages, bonusRippleImages, bonusResultImages);
        IsInBonus = false;
    }

    #endregion

    #region Win Animation

    // Timed against Graphics/SS/WinSymbolandMegaWin.mov: the other cells dim, each paying star
    // shows its cash value, then the Big/Huge/Mega popup (if any) plays over the reels.
    // A bonus trigger spin then animates its scatters (the trigger symbols) before the bonus starts.
    private IEnumerator ShowWinsRoutine(Payload payload)
    {
        UIManager.WinPopupType? popupType = uiManager.GetWinPopupType(payload.winAmount);
        if (payload.winAmount > 0)
        {
            uiManager.UpdateWin(payload.winAmount, true);
            // A Big/Huge/Mega win pays into the balance on TAKE (or auto take), after the popup.
            if (!popupType.HasValue) uiManager.UpdateBalance(uiManager.currentBalance + payload.winAmount, true);
        }

        List<StarHit> stars = payload.bucksPays?.stars;
        if (stars != null && stars.Count > 0)
        {
            SetAllCellsDimmed(true);
            foreach (StarHit star in stars)
            {
                Image resultImage = _resultImages[star.col].slotImages[star.row];
                SetResultImageDimmed(resultImage, false);
                PlayWinSymbolAnimation(winAnimationImages[star.col].slotImages[star.row],
                    GetCell(rippleAnimationImages, star.col, star.row), resultImage, star.symbolId);

                TMP_Text valueText = GetStarValueText(star.col, star.row);
                if (valueText == null) continue;
                valueText.text = UIManager.ToSpriteString(star.valueCash);
                valueText.gameObject.SetActive(true);
            }
            yield return new WaitForSeconds(winDisplayDuration);
        }

        if (popupType.HasValue)
        {
            bool popupClosed = false;
            uiManager.ShowUniversalWinPopup(popupType.Value, payload.winAmount, _isAutoSpin, () => popupClosed = true);
            yield return new WaitUntil(() => popupClosed);
            uiManager.UpdateBalance(uiManager.currentBalance + payload.winAmount, true);
        }

        List<ScatterHit> scatters = payload.scatterWins?.scatterHits;
        if (!payload.isJackpotBonusTriggered || scatters == null || scatters.Count == 0) yield break;

        ResetOverlays(); // the star wins and their values make way for the scatters
        audioController.PlayFreeSpinTrigger();
        SetAllCellsDimmed(true);
        foreach (ScatterHit scatter in scatters)
        {
            Image resultImage = _resultImages[scatter.col].slotImages[scatter.row];
            SetResultImageDimmed(resultImage, false);
            PlayWinSymbolAnimation(winAnimationImages[scatter.col].slotImages[scatter.row],
                GetCell(rippleAnimationImages, scatter.col, scatter.row), resultImage, scatter.symbolId);
        }
        yield return new WaitForSeconds(winDisplayDuration);
    }

    // Called by the bonus once this spin's stars have flown: each landed star plays the same win as in the base game.
    private void PlayBonusStarWins(BonusSpot[] spots) => PlayBonusWins(spots, freeSpins: false);

    // Called by the bonus as the +N spins overlay starts: each landed +1 spin plays the +1 spin Star's animation.
    private void PlayBonusFreeSpinWins(BonusSpot[] spots) => PlayBonusWins(spots, freeSpins: true);

    private void PlayBonusWins(BonusSpot[] spots, bool freeSpins)
    {
        for (int reel = 0; reel < spots.Length && reel < bonusWinAnimationImages.Count && reel < bonusResultImages.Count; reel++)
        {
            BonusSpot spot = spots[reel];
            if (spot == null || (freeSpins ? !spot.IsFreeSpin : !spot.IsCoin)) continue;
            PlayWinSymbolAnimation(bonusWinAnimationImages[reel].slotImages[0], GetCell(bonusRippleImages, reel, 0),
                bonusResultImages[reel].slotImages[0], freeSpins ? BonusFreeSpinSymbolId : spot.symbolId, loop: freeSpins);
        }
    }

    // Shows the win for one cell: the symbol plays once and holds its last frame (or loops, for the free spins' +1 spin
    // Star), while its ripple (if the symbol has one) plays its start then loops. Skipped while the symbol has no frames yet.
    private void PlayWinSymbolAnimation(ImageAnimation anim, ImageAnimation ripple, Image resultImage, int symbolID,
        bool loop = false)
    {
        if (symbolID >= symbolAnimations.Count || symbolAnimations[symbolID].frames.Count == 0) return;
        SymbolFrames frames = symbolAnimations[symbolID];

        SetAnimationSymbolSize((RectTransform)anim.transform, symbolID);
        anim.textureArray = frames.frames;
        SetSymbolAnimationSpeed(anim, symbolID);
        anim.doLoopAnimation = loop;
        anim.gameObject.SetActive(true); // before StartAnimation: Invoke doesn't run on inactive objects
        SetResultImageVisible(resultImage, false);
        anim.StartAnimation();

        if (ripple == null || frames.rippleStartFrames.Count == 0 || frames.rippleLoopFrames.Count == 0) return;
        // ImageAnimation's frame delay grows with frame count, so 0 scales the symbol's speed to give the ripple its frame rate.
        ripple.AnimationSpeed = frames.rippleSpeed > 0f
            ? frames.rippleSpeed
            : anim.AnimationSpeed * frames.rippleStartFrames.Count / frames.frames.Count;
        ripple.gameObject.SetActive(true);
        ripple.StartAnimation(frames.rippleStartFrames, frames.rippleLoopFrames);
    }

    // Null while that list isn't wired in the scene yet.
    private static ImageAnimation GetCell(List<AnimSlot> cells, int reel, int row)
    {
        if (cells == null || reel >= cells.Count) return null;
        List<ImageAnimation> rows = cells[reel].slotImages;
        return row < rows.Count ? rows[row] : null;
    }

    // Each symbol plays at its own speed, set per symbol in Symbol Animations (higher = faster).
    private void SetSymbolAnimationSpeed(ImageAnimation anim, int symbolID)
    {
        float speed = symbolAnimations[symbolID].animationSpeed;
        anim.AnimationSpeed = speed > 0f ? speed : 5f; // 0 would stall ImageAnimation (divides by speed)
    }

    // Null while the value labels aren't wired in the scene yet.
    private TMP_Text GetStarValueText(int reel, int row)
    {
        if (starValueTexts == null || reel >= starValueTexts.Count) return null;
        List<TMP_Text> texts = starValueTexts[reel].texts;
        return row < texts.Count ? texts[row] : null;
    }

    // Stops and hides the given win animations and their ripples and shows the symbol images again.
    private void ResetWinAnimations(List<AnimSlot> anims, List<AnimSlot> ripples, List<SlotImage> results)
    {
        for (int j = 0; j < anims.Count; j++)
        {
            for (int k = 0; k < anims[j].slotImages.Count; k++)
            {
                SetResultImageVisible(results[j].slotImages[k], true);
                ImageAnimation anim = anims[j].slotImages[k];
                StopAndHide(anim);
                // Back to the cell's own size: the bonus flies its stars from these cells and sizes the flier from them.
                if (_animCellSizes.TryGetValue((RectTransform)anim.transform, out Vector2 cellSize))
                    SetAnimationSize((RectTransform)anim.transform, cellSize);
                ImageAnimation ripple = GetCell(ripples, j, k);
                if (ripple != null) StopAndHide(ripple);
            }
        }
    }

    private static void StopAndHide(ImageAnimation anim)
    {
        anim.StopAnimation();
        anim.gameObject.SetActive(false);
    }

    #endregion

    #region TweeningCode

    private void InitializeTweening(Transform slotTransform)
    {
        // Snap to top off-screen
        slotTransform.localPosition = new Vector2(slotTransform.localPosition.x, 800f);

        Tween tween = slotTransform
            .DOLocalMoveY(-800f, 0.27f)
            .SetLoops(-1, LoopType.Restart)
            .SetEase(Ease.Flash);          // accelerate in, decelerate out → feels weighted
                                           // .OnStepComplete(() =>
                                           // {
                                           //     shuffleSlotImages(midTween: true);
                                           // });

        _alltweens.Add(tween);
    }

    private IEnumerator StopTweening(Transform slotTransform, int index, bool isStop)
    {
        if (!isStop)
        {
            // Wait for the current loop cycle to naturally complete
            // (the reel is at the top — off screen — at this moment)
            bool isComplete = false;
            _alltweens[index].OnStepComplete(() => isComplete = true);
            yield return new WaitUntil(() => isComplete);
        }

        _alltweens[index].Kill();

        // Start from just above the visible area, not from 600
        // This makes the landing feel like a natural continuation of the scroll
        slotTransform.localPosition = new Vector2(slotTransform.localPosition.x, 350f);

        // Smooth slide down with a gentle overshoot — reduce elastic strength
        _alltweens[index] = slotTransform
            .DOLocalMoveY(0f, 0.25f)        // SlotManager landing y (use 400f for BonusManager)
            .SetEase(Ease.OutBack)            // subtle overshoot, not a full elastic bounce
            .SetSpeedBased(false);

        if (!isStop)
            yield return new WaitForSeconds(0.2f);
        else
            yield return null;
    }

    private void KillAllTweens()
    {
        if (_alltweens.Count > 0)
        {
            for (int i = 0; i < _alltweens.Count; i++)
                _alltweens[i].Kill();
            _alltweens.Clear();
        }
    }

    #endregion

    #region Helper Function

    internal int GetSymbolIndex(Sprite sprite)
    {
        for (int i = 0; i < _symbolSprites.Length; i++)
        {
            if (sprite == _symbolSprites[i])
            {
                return i;
            }
        }
        return 0;
    }

    // Visibility toggle for _resultImages that keeps the GameObject active and fades alpha
    // instead, since other code (e.g. sprite/position writes) can run on these images while hidden.
    private static void SetResultImageVisible(Image resultImage, bool visible)
    {
        Color color = resultImage.color;
        color.a = visible ? 1f : 0f;
        resultImage.color = color;
    }

    // Tints only RGB so it composes with SetResultImageVisible's alpha.
    private void SetResultImageDimmed(Image resultImage, bool dimmed)
    {
        Color tint = dimmed ? dimmedSymbolColor : Color.white;
        tint.a = resultImage.color.a;
        resultImage.color = tint;
    }

    private void SetAllCellsDimmed(bool dimmed)
    {
        foreach (SlotImage reel in _resultImages)
            foreach (Image image in reel.slotImages)
                SetResultImageDimmed(image, dimmed);
    }

    // Reel symbol scale from Symbol Animations (Symbol Scale); 1 while unset.
    private void SetSymbolSize(Image slotImage, int symbolID)
    {
        float scale = symbolID < symbolAnimations.Count ? symbolAnimations[symbolID].symbolScale : 0f;
        slotImage.transform.localScale = Vector3.one * (scale > 0f ? scale : 1f);
    }

    // Win animation width and height from Symbol Animations (Animation Size); the cell's own size while unset.
    private void SetAnimationSymbolSize(RectTransform anim, int symbolID)
    {
        if (!_animCellSizes.TryGetValue(anim, out Vector2 cellSize)) _animCellSizes[anim] = cellSize = anim.rect.size;
        Vector2 size = symbolAnimations[symbolID].animationSize;
        SetAnimationSize(anim, size.x > 0f && size.y > 0f ? size : cellSize);
    }

    private static void SetAnimationSize(RectTransform anim, Vector2 size)
    {
        anim.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
        anim.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
    }

    private void ResetOverlays()
    {
        ResetWinAnimations(winAnimationImages, rippleAnimationImages, _resultImages);
        SetAllCellsDimmed(false);
        if (starValueTexts == null) return;
        foreach (ValueTextSlot reel in starValueTexts)
            foreach (TMP_Text valueText in reel.texts)
                if (valueText) valueText.gameObject.SetActive(false);
    }

    #endregion
}

[Serializable]
public class SlotImage
{
    public List<Image> slotImages = new List<Image>(10);
}

[Serializable]
public class AnimSlot
{
    public List<ImageAnimation> slotImages = new List<ImageAnimation>(10);
}

[Serializable]
public class ValueTextSlot
{
    public List<TMP_Text> texts = new List<TMP_Text>(3);
}

[Serializable]
public class SymbolFrames
{
    public List<Sprite> frames = new List<Sprite>();
    public float animationSpeed = 5f; // ImageAnimation.AnimationSpeed for this symbol; 5 = the old shared speed
    public List<Sprite> rippleStartFrames = new List<Sprite>(); // RippleAnimation plays these once with the symbol; empty = no ripple
    public List<Sprite> rippleLoopFrames = new List<Sprite>(); // then loops these until the next spin
    [Tooltip("Ripple's AnimationSpeed (higher = faster). 0 = same frame rate as the symbol.")]
    public float rippleSpeed;
    [Tooltip("Scale of this symbol on the reels. 0 = 1.")]
    public float symbolScale = 1f;
    [Tooltip("Width and height (UI px) of this symbol's win animation. 0 = the cell's own size.")]
    public Vector2 animationSize;
}