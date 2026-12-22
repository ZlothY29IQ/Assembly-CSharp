using System;
using System.Collections;
using GorillaNetworking;
using UnityEngine;
using UnityEngine.Events;

namespace GorillaTagScripts.Subscription;

[AddComponentMenu("GorillaTag/Subscription/VIM Bonus Button")]
public class VimBonusButton : GorillaPressableButton
{
	[Header("VIM Bonus Messages")]
	[SerializeField]
	private string _claimingText = "CLAIMING...";

	[Tooltip("{0} is replaced with the number of shiny rocks granted.")]
	[SerializeField]
	private string _grantedText = "+{0} SHINY ROCKS!";

	[Tooltip("{0} is replaced with the time until the next claim (the coming UTC midnight), e.g. \"5 HOURS\", \"12 MINUTES\" or \"30 SECONDS\".")]
	[SerializeField]
	private string _alreadyClaimedText = "ALREADY CLAIMED TODAY (WAIT {0})";

	[SerializeField]
	private string _eventClosedText = "NO BONUS RIGHT NOW";

	[SerializeField]
	private string _notSubscribedText = "VIM ONLY";

	[SerializeField]
	private string _tryAgainText = "TRY AGAIN LATER";

	[Tooltip("Seconds a result message stays up before the label returns to its normal text.")]
	[SerializeField]
	private float _resultDisplaySeconds = 3f;

	[Header("VIM Bonus Events")]
	[Tooltip("Invoked when the server grants the bonus.")]
	public UnityEvent onClaimSucceeded;

	[Tooltip("Invoked when a claim doesn't grant the bonus, for any reason: already claimed today, no event, not subscribed, or a server or network error.")]
	public UnityEvent onClaimFailed;

	private bool _requestInFlight;

	private string _resultMessage;

	private Coroutine _clearResultCoroutine;

	private void Reset()
	{
		isSubscriberOnlyButton = true;
		offText = "CLAIM VIM BONUS";
		onText = _claimingText;
	}

	protected override void OnDisable()
	{
		base.OnDisable();
		StopClearResultCoroutine();
		_resultMessage = null;
		if (!_requestInFlight)
		{
			ResetState();
		}
	}

	public override void ButtonActivation()
	{
		base.ButtonActivation();
		if (!_requestInFlight && !(GorillaServer.Instance == null))
		{
			_requestInFlight = true;
			_resultMessage = null;
			StopClearResultCoroutine();
			isOn = true;
			UpdateColor();
			GorillaServer.Instance.CheckAndGrantVimBonusReward(OnClaimResult, OnClaimError);
		}
	}

	public override void UpdateColor()
	{
		base.UpdateColor();
		if (_requestInFlight)
		{
			SetText(_claimingText);
		}
		else if (_resultMessage != null)
		{
			SetText(_resultMessage);
		}
	}

	private void OnClaimResult(GorillaServer.VimBonusGrantResponse response)
	{
		_requestInFlight = false;
		if (response.granted)
		{
			UpdateCurrencyBalance(response.balance);
			ShowResult(string.Format(_grantedText, response.amount));
			onClaimSucceeded?.Invoke();
			return;
		}
		ShowResult(response.skipReason switch
		{
			"AlreadyClaimedToday" => string.Format(_alreadyClaimedText, FormatTimeUntilReset()), 
			"EventClosed" => _eventClosedText, 
			"NotConfigured" => _eventClosedText, 
			"NotSubscribed" => _notSubscribedText, 
			_ => _tryAgainText, 
		});
		onClaimFailed?.Invoke();
	}

	private void OnClaimError(string error)
	{
		_requestInFlight = false;
		Debug.LogError("VimBonusButton: CheckAndGrantVimBonusReward failed: " + error, this);
		ShowResult(_tryAgainText);
		onClaimFailed?.Invoke();
	}

	private static string FormatTimeUntilReset()
	{
		DateTime dateTime = ServerUtcNow();
		TimeSpan timeSpan = dateTime.Date.AddDays(1.0) - dateTime;
		if (timeSpan.TotalHours >= 2.0)
		{
			return $"{(int)timeSpan.TotalHours} HOURS";
		}
		if (timeSpan.TotalMinutes >= 2.0)
		{
			return $"{(int)timeSpan.TotalMinutes} MINUTES";
		}
		return $"{Math.Max(1, (int)Math.Ceiling(timeSpan.TotalSeconds))} SECONDS";
	}

	private static DateTime ServerUtcNow()
	{
		GorillaComputer instance = GorillaComputer.instance;
		if (instance != null)
		{
			DateTime serverTime = instance.GetServerTime();
			if (serverTime.Year >= 2000)
			{
				return serverTime;
			}
		}
		return DateTime.UtcNow;
	}

	private static void UpdateCurrencyBalance(int? balance)
	{
		CosmeticsController instance = CosmeticsController.instance;
		if (!(instance == null))
		{
			if (balance.HasValue)
			{
				instance.currencyBalance = balance.Value;
				instance.UpdateCurrencyBoards();
			}
			else
			{
				instance.GetCurrencyBalance();
			}
		}
	}

	private void ShowResult(string message)
	{
		isOn = false;
		if (!isActiveAndEnabled)
		{
			ResetState();
			return;
		}
		_resultMessage = message;
		UpdateColor();
		_clearResultCoroutine = StartCoroutine(ClearResultAfterDelay());
	}

	private IEnumerator ClearResultAfterDelay()
	{
		yield return new WaitForSecondsRealtime(_resultDisplaySeconds);
		_clearResultCoroutine = null;
		_resultMessage = null;
		ResetState();
	}

	private void StopClearResultCoroutine()
	{
		if (_clearResultCoroutine != null)
		{
			StopCoroutine(_clearResultCoroutine);
			_clearResultCoroutine = null;
		}
	}
}
