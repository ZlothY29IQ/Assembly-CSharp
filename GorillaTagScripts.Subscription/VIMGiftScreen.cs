using System;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace GorillaTagScripts.Subscription;

public class VIMGiftScreen : MonoBehaviour, IGorillaSliceableSimple
{
	[SerializeField]
	private TMP_Text _playerNameText;

	[SerializeField]
	private TMP_Text _giftsPurchasedText;

	[SerializeField]
	private TMP_Text _freeDaysText;

	[SerializeField]
	private TMP_Text _eligibleToReceiveText;

	[SerializeField]
	private SITouchscreenButtonContainer _enableWatchButton;

	[SerializeField]
	private SITouchscreenButtonContainer _anonymousModeButton;

	[SerializeField]
	private TMP_Text _anonTooltipText;

	[SerializeField]
	private string _anonOnTooltip = "Other players won't see you buy gift subs for the room";

	[SerializeField]
	private string _anonOffTooltip = "Other players will see you buy gift subs for the room";

	private VIMGiftSubManager _manager;

	private bool _isDirty;

	private GiftEligibility _shownEligibility;

	private int _shownQuarterHoursLeft;

	private void OnEnable()
	{
		GorillaSlicerSimpleManager.RegisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.LateUpdate);
		StartCoroutine(ConnectToManager());
		_enableWatchButton.button.buttonToggled.AddListener(OnEnableWatchButtonToggled);
		_anonymousModeButton.button.buttonToggled.AddListener(OnAnonymousModeButtonToggled);
		SubscriptionManager.OnLocalSubscriptionDataResolved = (Action)Delegate.Combine(SubscriptionManager.OnLocalSubscriptionDataResolved, new Action(MarkDirty));
	}

	private void OnDisable()
	{
		GorillaSlicerSimpleManager.UnregisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.LateUpdate);
		_enableWatchButton.button.buttonToggled.RemoveListener(OnEnableWatchButtonToggled);
		_anonymousModeButton.button.buttonToggled.RemoveListener(OnAnonymousModeButtonToggled);
		SubscriptionManager.OnLocalSubscriptionDataResolved = (Action)Delegate.Remove(SubscriptionManager.OnLocalSubscriptionDataResolved, new Action(MarkDirty));
		if (_manager != null)
		{
			_manager.AnonymousModeChanged -= OnAnonymousModeChanged;
			_manager = null;
		}
	}

	private IEnumerator ConnectToManager()
	{
		while (VIMGiftSubManager.Instance == null)
		{
			yield return null;
		}
		_manager = VIMGiftSubManager.Instance;
		_enableWatchButton.gameObject.SetActive(!VIMGiftSubManager.WatchHidden);
		_manager.AnonymousModeChanged += OnAnonymousModeChanged;
		MarkDirty();
	}

	private void OnAnonymousModeChanged(bool anonymous)
	{
		MarkDirty();
	}

	private void MarkDirty()
	{
		_isDirty = true;
	}

	public void SliceUpdate()
	{
		if (!(_manager == null))
		{
			DateTimeOffset? eligibleAgain;
			GiftEligibility localGiftEligibility = _manager.GetLocalGiftEligibility(out eligibleAgain);
			int quarterHoursLeft = GetQuarterHoursLeft(eligibleAgain);
			if (_isDirty || localGiftEligibility != _shownEligibility || quarterHoursLeft != _shownQuarterHoursLeft)
			{
				_isDirty = false;
				_shownEligibility = localGiftEligibility;
				_shownQuarterHoursLeft = quarterHoursLeft;
				_playerNameText.text = NetworkSystem.Instance.LocalPlayer.SanitizedNickName;
				_giftsPurchasedText.text = _manager.GetLocalGiftsPurchased().ToString();
				_freeDaysText.text = _manager.GetLocalFreeDays().ToString();
				_eligibleToReceiveText.text = GetEligibilityText(localGiftEligibility, quarterHoursLeft);
				bool anonymousMode = _manager.AnonymousMode;
				ShowToggleState(_enableWatchButton, _manager.WatchEnabled);
				ShowToggleState(_anonymousModeButton, anonymousMode);
				_anonTooltipText.text = (anonymousMode ? _anonOnTooltip : _anonOffTooltip);
			}
		}
	}

	private static string GetEligibilityText(GiftEligibility eligibility, int quarterHoursLeft)
	{
		string text = eligibility switch
		{
			GiftEligibility.Eligible => null, 
			GiftEligibility.Loading => "still loading", 
			GiftEligibility.Unavailable => "gifting unavailable", 
			GiftEligibility.AlreadySubscribed => "already GTFC", 
			_ => "received a gift", 
		};
		if (text == null)
		{
			return "Yes";
		}
		if (quarterHoursLeft <= 0)
		{
			return "No\n(" + text + ")";
		}
		return "No\n(" + text + ", eligible in " + FormatHoursLeft(quarterHoursLeft) + ")";
	}

	private static int GetQuarterHoursLeft(DateTimeOffset? eligibleAgain)
	{
		if (eligibleAgain.HasValue)
		{
			DateTimeOffset valueOrDefault = eligibleAgain.GetValueOrDefault();
			TimeSpan timeSpan = valueOrDefault - DateTimeOffset.UtcNow;
			if (!(timeSpan <= TimeSpan.Zero))
			{
				return (int)Math.Ceiling(timeSpan.TotalHours * 4.0);
			}
			return 0;
		}
		return 0;
	}

	private static string FormatHoursLeft(int quarterHoursLeft)
	{
		if (quarterHoursLeft > 192)
		{
			return $"{(quarterHoursLeft + 96 - 1) / 96} days";
		}
		string text = ((float)quarterHoursLeft / 4f).ToString("0.##", CultureInfo.InvariantCulture);
		if (quarterHoursLeft != 4)
		{
			return text + " hours";
		}
		return "1 hour";
	}

	private static void ShowToggleState(SITouchscreenButtonContainer toggle, bool state)
	{
		toggle.button.SetToggleState(state);
		toggle.UpdateToggleVisual();
	}

	private bool CanApplyToggle(int actorNr)
	{
		if (_manager != null)
		{
			return actorNr == NetworkSystem.Instance.LocalPlayer.ActorNumber;
		}
		return false;
	}

	private void OnEnableWatchButtonToggled(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr, bool value)
	{
		MarkDirty();
		if (CanApplyToggle(actorNr))
		{
			_manager.WatchEnabled = value;
		}
	}

	private void OnAnonymousModeButtonToggled(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr, bool value)
	{
		MarkDirty();
		if (CanApplyToggle(actorNr))
		{
			_manager.AnonymousMode = value;
		}
	}
}
