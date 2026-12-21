using System.Collections;
using DG.Tweening;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Jackpot bonus intro ("YOU WON JACKPOT BONUS GAMES! N SPINS" + START), timed against Graphics/SS/FreeSpins.mov 0-2.8.
[RequireComponent(typeof(CanvasGroup))]
public class JackpotIntroPopup : MonoBehaviour
{
    private const string SpineIn = "in";
    private const string SpineLoop = "loop";
    private const string SpineOut = "out";

    [Header("Popup Parts")]
    [Tooltip("IntroAnimObject: the Free_spins banner (in, loop, out).")]
    [SerializeField] private SkeletonGraphic banner;
    [Tooltip("The spin count next to SPINS.")]
    [SerializeField] private TMP_Text spinsText;
    [SerializeField] private Button startButton;

    [Header("Tuning")]
    [SerializeField] private float fadeInTime = 0.3f;
    [Tooltip("Fade-out after START; the caller's fade to black runs alongside it.")]
    [SerializeField] private float fadeOutTime = 0.3f;

    private CanvasGroup _group;
    private bool _started;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        startButton.onClick.AddListener(() => _started = true);
    }

    /// <summary>
    /// Shows the intro with the bonus spin count and returns once START is tapped. The intro then plays its out
    /// and fades away on its own, so the caller can fade to black at the same time, as in the clip.
    /// </summary>
    internal IEnumerator Play(int spins)
    {
        _started = false;
        spinsText.text = UIManager.ToSpriteString(spins);
        gameObject.SetActive(true);
        _group.DOKill();
        _group.alpha = 0f;
        _group.DOFade(1f, fadeInTime).SetLink(gameObject);

        if (!banner.IsValid) banner.Initialize(false);
        banner.AnimationState.SetAnimation(0, SpineIn, false);
        banner.AnimationState.AddAnimation(0, SpineLoop, true, 0f);
        startButton.interactable = true;

        yield return new WaitUntil(() => _started);

        startButton.interactable = false;
        banner.AnimationState.SetAnimation(0, SpineOut, false);
        _group.DOFade(0f, fadeOutTime).SetLink(gameObject).OnComplete(() => gameObject.SetActive(false));
    }
}
