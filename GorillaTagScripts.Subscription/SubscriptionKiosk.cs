using System;
using System.Collections.Generic;
using GorillaNetworking;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

namespace GorillaTagScripts.Subscription;

public class SubscriptionKiosk : MonoBehaviour, ITouchScreenStation, IGorillaSliceableSimple
{
	private enum ScreenState
	{
		SafeAccount,
		WaitingForScan,
		Scanning,
		SubscriptionStatusUnknown,
		MainMenuSubscribed,
		MainMenuUnsubscribed,
		SubscriptionData,
		PurchaseSubscription,
		SubscriptionPurchaseInProgress,
		SubscriptionPurchaseResult,
		FeatureToggles,
		SubscriptionSteamWarning,
		VIMGiftSubs,
		None
	}

	private enum PurchaseResult
	{
		Success,
		Failure,
		Cancel
	}

	private const string SUBSCRIPTION_KIOSK_PREFIX = "SUBKIOSK";

	private const string PURCHASE_SUCCESS_KEY = "SUBKIOSKPURCHASE_SUCCESS";

	private const string PURCHASE_CANCEL_KEY = "SUBKIOSKPURCHASE_CANCEL";

	private const string PURCHASE_FAIL_KEY = "SUBKIOSKPURCHASE_FAIL";

	[Space]
	[SerializeField]
	private VideoPlayer subsVideoPlayer;

	[SerializeField]
	private ObservableBehavior subsVideoObservable;

	[SerializeField]
	private VideoClip defaultVideoClip;

	[SerializeField]
	private VideoClip steamSubsVideoClip;

	[SerializeField]
	private float videoViewableDist = 15f;

	[SerializeField]
	private bool playVideoAudio = true;

	[SerializeField]
	private bool muteAfterFirstLoopOnlyForSubscribers = true;

	[SerializeField]
	[Min(0f)]
	private float videoStartOffsetSeconds;

	[SerializeField]
	private ObservableBehaviorRule defaultObservableRule;

	[SerializeField]
	private ObservableBehaviorRule steamObservableRule;

	[Space]
	[SerializeField]
	private GameObject steamComingSoon;

	[SerializeField]
	private GameObject safeAccountScreen;

	[SerializeField]
	private GameObject waitingForScanScreen;

	[SerializeField]
	private GameObject scanningScreen;

	[SerializeField]
	private GameObject subStatusUnknownScreen;

	[SerializeField]
	private GameObject mainMenuSubscribedScreen;

	[SerializeField]
	private GameObject vimGiftSubsScreen;

	[Space]
	[SerializeField]
	private GameObject mainMenuUnsubscribedScreen;

	[SerializeField]
	private GameObject mainMenuUnsubscribedQuestText;

	[SerializeField]
	private GameObject mainMenuUnsubscribedSteamText;

	[Space]
	[SerializeField]
	private GameObject subDataScreen;

	[SerializeField]
	private GameObject purchaseSubScreen;

	[SerializeField]
	private GameObject purchaseProgressScreen;

	[SerializeField]
	private GameObject purchaseResultScreen;

	[SerializeField]
	private GameObject featureTogglesScreen;

	[SerializeField]
	private TextMeshPro subMenuPlayerName;

	[SerializeField]
	private TextMeshPro subMenuDaysAccrued;

	[SerializeField]
	private TextMeshPro unsubscribedMenuPlayerName;

	[SerializeField]
	private TextMeshPro subDataPlayerName;

	[SerializeField]
	private TextMeshPro subDataDaysAccrued;

	[SerializeField]
	private TextMeshPro subDataDaysRemaining;

	[SerializeField]
	private TextMeshPro subDataAutoRenew;

	[SerializeField]
	private TextMeshPro subDataRenewDate;

	[SerializeField]
	private TextMeshPro subDataSubscriptionTerm;

	[SerializeField]
	private GameObject subDataSubscribeButton;

	[SerializeField]
	private TextMeshPro purchaseResultText;

	private Dictionary<ScreenState, GameObject> screensByState;

	private ScreenState currentState = ScreenState.WaitingForScan;

	private PurchaseResult lastPurchase;

	public static bool ProcessingSubscriptionPurchase { get; set; }

	public SIScreenRegion ScreenRegion { get; }

	private void Awake()
	{
		screensByState = new Dictionary<ScreenState, GameObject>
		{
			{
				ScreenState.SafeAccount,
				safeAccountScreen
			},
			{
				ScreenState.WaitingForScan,
				waitingForScanScreen
			},
			{
				ScreenState.Scanning,
				scanningScreen
			},
			{
				ScreenState.SubscriptionStatusUnknown,
				subStatusUnknownScreen
			},
			{
				ScreenState.MainMenuSubscribed,
				mainMenuSubscribedScreen
			},
			{
				ScreenState.MainMenuUnsubscribed,
				mainMenuUnsubscribedScreen
			},
			{
				ScreenState.SubscriptionData,
				subDataScreen
			},
			{
				ScreenState.PurchaseSubscription,
				purchaseSubScreen
			},
			{
				ScreenState.SubscriptionPurchaseInProgress,
				purchaseProgressScreen
			},
			{
				ScreenState.SubscriptionPurchaseResult,
				purchaseResultScreen
			},
			{
				ScreenState.FeatureToggles,
				featureTogglesScreen
			},
			{
				ScreenState.SubscriptionSteamWarning,
				steamComingSoon
			},
			{
				ScreenState.VIMGiftSubs,
				vimGiftSubsScreen
			}
		};
		if (playVideoAudio)
		{
			subsVideoPlayer.loopPointReached += OnVideoLooped;
		}
		else
		{
			MuteVideoAudio();
		}
		subsVideoPlayer.prepareCompleted += OnVideoPrepared;
	}

	private void OnDestroy()
	{
		subsVideoPlayer.loopPointReached -= OnVideoLooped;
		subsVideoPlayer.prepareCompleted -= OnVideoPrepared;
	}

	private void OnVideoPrepared(VideoPlayer player)
	{
		if (!(videoStartOffsetSeconds <= 0f) && !(player.length <= 0.0))
		{
			player.time = (double)videoStartOffsetSeconds % player.length;
		}
	}

	private void OnVideoLooped(VideoPlayer player)
	{
		if (!muteAfterFirstLoopOnlyForSubscribers || SubscriptionManager.IsLocalSubscribed())
		{
			subsVideoPlayer.loopPointReached -= OnVideoLooped;
			MuteVideoAudio();
		}
	}

	private void MuteVideoAudio()
	{
		for (ushort num = 0; num < subsVideoPlayer.controlledAudioTrackCount; num++)
		{
			switch (subsVideoPlayer.audioOutputMode)
			{
			case VideoAudioOutputMode.AudioSource:
			{
				AudioSource targetAudioSource = subsVideoPlayer.GetTargetAudioSource(num);
				if (targetAudioSource != null)
				{
					targetAudioSource.mute = true;
				}
				break;
			}
			case VideoAudioOutputMode.Direct:
				subsVideoPlayer.SetDirectAudioMute(num, mute: true);
				break;
			}
		}
	}

	private void OnEnable()
	{
		if (PlayFabAuthenticator.instance.GetSafety())
		{
			UpdateState(ScreenState.SafeAccount);
			UnityEngine.Object.Destroy(this);
			return;
		}
		UpdateState(ScreenState.WaitingForScan);
		subsVideoPlayer.clip = defaultVideoClip;
		GorillaSlicerSimpleManager.RegisterSliceable(this);
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Combine(SubscriptionManager.OnLocalSubscriptionData, new Action(LocalSubscriptionDataUpdated));
	}

	private void OnDisable()
	{
		GorillaSlicerSimpleManager.UnregisterSliceable(this);
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Remove(SubscriptionManager.OnLocalSubscriptionData, new Action(LocalSubscriptionDataUpdated));
	}

	public void HandScanAborted()
	{
		if (currentState == ScreenState.Scanning)
		{
			UpdateState(ScreenState.WaitingForScan);
		}
	}

	public void KioskAbandoned()
	{
		UpdateState(ScreenState.WaitingForScan);
	}

	public void HandScanStarted()
	{
		if (currentState == ScreenState.WaitingForScan)
		{
			UpdateState(ScreenState.Scanning);
		}
	}

	public void HandScanned()
	{
		if (!PlayFabAuthenticator.instance.GetSafety())
		{
			switch (SubscriptionManager.LocalSubscriptionStatus())
			{
			case SubscriptionManager.SubscriptionStatus.Active:
				UpdateState(ScreenState.MainMenuSubscribed);
				break;
			case SubscriptionManager.SubscriptionStatus.Inactive:
				UpdateState(ScreenState.MainMenuUnsubscribed);
				break;
			default:
				UpdateState(ScreenState.SubscriptionStatusUnknown);
				break;
			}
		}
	}

	private void UpdateState(ScreenState newState)
	{
		if (currentState == newState)
		{
			return;
		}
		currentState = newState;
		ActivateScreen(currentState);
		switch (currentState)
		{
		case ScreenState.MainMenuSubscribed:
			UpdateSubscribedMenu();
			break;
		case ScreenState.MainMenuUnsubscribed:
			UpdateUnsubscribedMenu();
			break;
		case ScreenState.SubscriptionData:
			UpdateSubscriptionData();
			break;
		case ScreenState.FeatureToggles:
		{
			FeatureTogglesScreen component = featureTogglesScreen.GetComponent<FeatureTogglesScreen>();
			if ((object)component != null)
			{
				component.enabled = true;
				component.MarkDirty();
			}
			break;
		}
		case ScreenState.PurchaseSubscription:
		case ScreenState.SubscriptionPurchaseInProgress:
		case ScreenState.SubscriptionPurchaseResult:
			break;
		}
	}

	private void ActivateScreen(ScreenState activeScreen)
	{
		foreach (var (screenState2, gameObject2) in screensByState)
		{
			gameObject2.SetActive(screenState2 == activeScreen);
		}
	}

	public void AddButton(SITouchscreenButton button, bool isPopupButton = false)
	{
	}

	public void TouchscreenButtonPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr)
	{
		if (actorNr != NetworkSystem.Instance.LocalPlayer.ActorNumber)
		{
			return;
		}
		switch (currentState)
		{
		case ScreenState.MainMenuSubscribed:
			switch (buttonType)
			{
			case SITouchscreenButton.SITouchscreenButtonType.Help:
				UpdateState(ScreenState.SubscriptionData);
				break;
			case SITouchscreenButton.SITouchscreenButtonType.PageSelect:
				UpdateState(ScreenStateForPageSelectData(data));
				break;
			}
			break;
		case ScreenState.MainMenuUnsubscribed:
			if (buttonType == SITouchscreenButton.SITouchscreenButtonType.Subscribe)
			{
				UpdateState(ScreenState.SubscriptionSteamWarning);
				subsVideoPlayer.clip = steamSubsVideoClip;
				subsVideoObservable.ObservableBehaviorRule = steamObservableRule;
			}
			break;
		case ScreenState.SubscriptionSteamWarning:
			if (buttonType == SITouchscreenButton.SITouchscreenButtonType.Subscribe)
			{
				UpdateState(ScreenState.PurchaseSubscription);
			}
			break;
		case ScreenState.SubscriptionData:
			switch (buttonType)
			{
			case SITouchscreenButton.SITouchscreenButtonType.Back:
				HandScanned();
				break;
			case SITouchscreenButton.SITouchscreenButtonType.Subscribe:
				UpdateState(ScreenState.PurchaseSubscription);
				break;
			}
			break;
		case ScreenState.PurchaseSubscription:
			switch (buttonType)
			{
			case SITouchscreenButton.SITouchscreenButtonType.Subscribe:
				PurchaseSubscription((SubscriptionManager.SubscriptionTerm)data);
				break;
			case SITouchscreenButton.SITouchscreenButtonType.Back:
				HandScanned();
				break;
			}
			subsVideoPlayer.clip = defaultVideoClip;
			subsVideoObservable.ObservableBehaviorRule = defaultObservableRule;
			break;
		case ScreenState.SubscriptionPurchaseResult:
			if (buttonType == SITouchscreenButton.SITouchscreenButtonType.Confirm)
			{
				HandScanned();
			}
			break;
		case ScreenState.SubscriptionPurchaseInProgress:
		case ScreenState.FeatureToggles:
			break;
		}
	}

	private static ScreenState ScreenStateForPageSelectData(int data)
	{
		return data switch
		{
			0 => ScreenState.FeatureToggles, 
			1 => ScreenState.VIMGiftSubs, 
			_ => throw new NotImplementedException(), 
		};
	}

	public void TouchscreenToggleButtonPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr, bool isToggledOn)
	{
	}

	public void OnToggleFeaturesExitButtonPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr)
	{
		if (actorNr == NetworkSystem.Instance.LocalPlayer.ActorNumber)
		{
			UpdateState(ScreenState.MainMenuSubscribed);
		}
	}

	public void UpdateGoldNameTag(bool state)
	{
		SetSubscriptionSetting(SubscriptionManager.SubscriptionFeatures.GoldenName, state);
		VRRig.LocalRig.OnSubscriptionData();
		if (GorillaScoreboardTotalUpdater.instance != null)
		{
			GorillaScoreboardTotalUpdater.instance.UpdateActiveScoreboards();
		}
	}

	public void UpdateIOTBExperimentalFeature(bool state)
	{
		SetSubscriptionSetting(SubscriptionManager.SubscriptionFeatures.IOBT, state);
		if (GorillaIK.playerIK != null)
		{
			GorillaIK.playerIK.DelayedUpdateIK(state);
		}
	}

	public void UpdateHandTrackingExperimentalFeature(bool state)
	{
		SetSubscriptionSetting(SubscriptionManager.SubscriptionFeatures.HandTracking, state);
	}

	public void EnableVIMGiftingWatch(bool state)
	{
		VIMGiftWatch.Toggle(state);
	}

	private static void SetSubscriptionSetting(SubscriptionManager.SubscriptionFeatures feature, bool state)
	{
		SubscriptionManager.SetSubscriptionSettingValue(feature, state ? 1 : 0);
	}

	private void UpdateSubscribedMenu()
	{
		subMenuPlayerName.text = NetworkSystem.Instance.LocalPlayer.SanitizedNickName;
		subMenuDaysAccrued.text = SubscriptionManager.GetSubscriptionDetails().daysAccrued.ToString();
	}

	private void UpdateUnsubscribedMenu()
	{
		unsubscribedMenuPlayerName.text = NetworkSystem.Instance.LocalPlayer.SanitizedNickName;
		mainMenuUnsubscribedQuestText.SetActive(value: false);
		mainMenuUnsubscribedSteamText.SetActive(value: true);
		subsVideoPlayer.clip = defaultVideoClip;
		subsVideoObservable.ObservableBehaviorRule = defaultObservableRule;
	}

	private void UpdateSubscriptionData()
	{
		SubscriptionManager.SubscriptionDetails subscriptionDetails = SubscriptionManager.GetSubscriptionDetails();
		subDataPlayerName.text = NetworkSystem.Instance.LocalPlayer.SanitizedNickName;
		subDataDaysAccrued.text = subscriptionDetails.daysAccrued.ToString();
		subDataDaysRemaining.text = Mathf.RoundToInt((float)(subscriptionDetails.subscriptionActiveUntilDate - DateTime.UtcNow).TotalDays).ToString();
		subDataAutoRenew.text = (subscriptionDetails.autoRenew ? "ENABLED" : "DISABLED");
		subDataRenewDate.text = subscriptionDetails.subscriptionActiveUntilDate.ToString("MMM d, yyyy").ToUpper();
		subDataSubscriptionTerm.text = subscriptionDetails.autoRenewMonths + " MONTH" + ((subscriptionDetails.autoRenewMonths > 1) ? "S" : "");
		if (subDataSubscribeButton.activeSelf == subscriptionDetails.autoRenew)
		{
			subDataSubscribeButton.SetActive(!subscriptionDetails.autoRenew);
		}
	}

	private void UpdatePurchaseResultScreen(PurchaseResult result)
	{
		lastPurchase = result;
		var (key, defaultResult) = result switch
		{
			PurchaseResult.Success => ("SUBKIOSKPURCHASE_SUCCESS", "SUBSCRIPTION SUCCESSFUL! WELCOME TO THE FAN CLUB, YOU ARE NOW A VERY IMPORTANT MONKE (V.I.M.)!"), 
			PurchaseResult.Cancel => ("SUBKIOSKPURCHASE_CANCEL", "PURCHASE CANCELED! WE'LL BE HERE IF YOU CHANGE YOUR MIND!"), 
			_ => ("SUBKIOSKPURCHASE_FAIL", "PURCHASE FAILED! WE'RE NOT SURE WHAT HAPPENED, BUT PLEASE CHECK YOUR INFORMATION, OR TRY AGAIN LATER. IF IT LOOKED LIKE THE PURCHASE SHOULD HAVE SUCCEEDED, TRY RESTARTING THE GAME."), 
		};
		LocalisationManager.TryGetKeyForCurrentLocale(key, out var result2, defaultResult);
		purchaseResultText.text = result2;
	}

	private void PurchaseSubscription(SubscriptionManager.SubscriptionTerm subTerm)
	{
		UpdateState(ScreenState.SubscriptionPurchaseInProgress);
		if (!FanClubCheckout.Start(subTerm, OnPurchaseComplete))
		{
			UpdateState(ScreenState.PurchaseSubscription);
		}
	}

	private void OnPurchaseComplete(FanClubCheckout.Result result)
	{
		if (!(this == null))
		{
			UpdatePurchaseResultScreen(result switch
			{
				FanClubCheckout.Result.Success => PurchaseResult.Success, 
				FanClubCheckout.Result.Cancel => PurchaseResult.Cancel, 
				_ => PurchaseResult.Failure, 
			});
			UpdateState(ScreenState.SubscriptionPurchaseResult);
		}
	}

	public void LocalSubscriptionDataUpdated()
	{
		SubscriptionManager.SubscriptionDetails subscriptionDetails = SubscriptionManager.LocalSubscriptionDetails();
		if (subscriptionDetails.active)
		{
			if (lastPurchase == PurchaseResult.Failure)
			{
				UpdatePurchaseResultScreen(PurchaseResult.Success);
			}
			if (currentState == ScreenState.MainMenuUnsubscribed)
			{
				UpdateState(ScreenState.MainMenuSubscribed);
			}
			if (currentState == ScreenState.PurchaseSubscription && subscriptionDetails.autoRenew)
			{
				UpdateState(ScreenState.SubscriptionData);
			}
		}
		else
		{
			ScreenState screenState = currentState;
			if (screenState == ScreenState.MainMenuSubscribed || screenState == ScreenState.SubscriptionData)
			{
				UpdateState(ScreenState.MainMenuUnsubscribed);
			}
		}
		switch (currentState)
		{
		case ScreenState.MainMenuSubscribed:
			UpdateSubscribedMenu();
			break;
		case ScreenState.SubscriptionData:
			UpdateSubscriptionData();
			break;
		}
		subsVideoPlayer.clip = defaultVideoClip;
	}

	public void SliceUpdate()
	{
		if (currentState == ScreenState.SubscriptionStatusUnknown)
		{
			HandScanned();
		}
		if (VRRig.LocalRig == null)
		{
			return;
		}
		Vector3 rhs = VRRig.LocalRig.transform.position - base.transform.position;
		bool flag = Vector3.Dot(base.transform.forward, rhs) > 0f && rhs.sqrMagnitude < videoViewableDist * videoViewableDist;
		if (subsVideoPlayer.enabled != flag)
		{
			subsVideoPlayer.enabled = flag;
			if (flag)
			{
				subsVideoPlayer.Play();
			}
		}
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.magenta;
		Gizmos.DrawWireSphere(base.transform.position, videoViewableDist);
	}
}
