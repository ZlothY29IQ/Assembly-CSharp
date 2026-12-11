using System;
using System.Collections;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using GorillaNetworking;
using Newtonsoft.Json;
using Photon.Pun;
using Photon.Realtime;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace GorillaTagScripts.Subscription;

public class VIMGiftSubManager : MonoBehaviour
{
	private const string VIMGiftWatchPlayerPrefsKey = "GIFT_WATCH_ENABLED_PREF";

	private const string VIMGiftAnonymousModePlayerPrefsKey = "GIFT_ANON_MODE_PREF";

	[SerializeField]
	private string _haloPlayfabId = "LHAPW.";

	private bool _haloClaimRequested;

	[Tooltip("Hides the gift watch, and its toggle on the kiosk, in Steam builds")]
	[SerializeField]
	private bool _hideWatchOnSteam;

	private bool? _watchEnabled;

	private bool? _anonymousMode;

	private static readonly float[] HaloStartupClaimRetryDelays = new float[5] { 5f, 5f, 10f, 15f, 30f };

	private const int SharedDataCheckAttempts = 10;

	private bool? _lastKnownSubscribed;

	private Coroutine _subscriptionBroadcast;

	private Coroutine _haloBroadcast;

	public static VIMGiftSubManager Instance { get; private set; }

	private static bool IsSteamBuild => true;

	public static bool WatchHidden
	{
		get
		{
			if (IsSteamBuild && Instance != null)
			{
				return Instance._hideWatchOnSteam;
			}
			return false;
		}
	}

	public bool WatchEnabled
	{
		get
		{
			bool valueOrDefault = _watchEnabled == true;
			if (!_watchEnabled.HasValue)
			{
				valueOrDefault = GetDefaultWatchEnabled();
				_watchEnabled = valueOrDefault;
				return valueOrDefault;
			}
			return valueOrDefault;
		}
		set
		{
			_watchEnabled = value;
			SavePref("GIFT_WATCH_ENABLED_PREF", value);
			ShowWatch(value);
		}
	}

	public bool AnonymousMode
	{
		get
		{
			bool valueOrDefault = _anonymousMode == true;
			if (!_anonymousMode.HasValue)
			{
				valueOrDefault = LoadPref("GIFT_ANON_MODE_PREF") == true;
				_anonymousMode = valueOrDefault;
				return valueOrDefault;
			}
			return valueOrDefault;
		}
		set
		{
			bool anonymousMode = AnonymousMode;
			_anonymousMode = value;
			SavePref("GIFT_ANON_MODE_PREF", value);
			if (anonymousMode != value)
			{
				if (value)
				{
					SubscriptionGifting.HideLastDeploy();
				}
				this.AnonymousModeChanged?.Invoke(value);
			}
		}
	}

	public bool LastDeployAnonymous => SubscriptionGifting.LastDeployAnonymous;

	public event Action LocalPlayerReceivedGift;

	public event Action<NetPlayer> OtherPlayerReceivedGift;

	public event Action LocalPlayerPurchasedGifts;

	public event Action OtherPlayerReceivedLocalGift;

	public event Action<NetPlayer> AnyPlayerPurchasedGifts;

	public event Action<int, NetPlayer> GiftsDeployedInRoom;

	public event Action<NetPlayer> GiftClaimedInRoom;

	public event Action<NetPlayer, float> EarlierGifterInRoom;

	public event Action<NetPlayer> GifterWentAnonymous;

	public event Action<bool> AnonymousModeChanged;

	public static void ShowWatch(bool on)
	{
		VRRig.LocalRig.EnableVimGiftWatch(on && !WatchHidden);
	}

	private static bool? LoadPref(string key)
	{
		if (!PlayerPrefs.HasKey(key))
		{
			return null;
		}
		return PlayerPrefs.GetInt(key) != 0;
	}

	private static void SavePref(string key, bool value)
	{
		PlayerPrefs.SetInt(key, value ? 1 : 0);
		PlayerPrefs.Save();
	}

	private bool GetDefaultWatchEnabled()
	{
		_watchEnabled = SubscriptionManager.IsLocalSubscribed() && (LoadPref("GIFT_WATCH_ENABLED_PREF") ?? true);
		return _watchEnabled.Value;
	}

	private IEnumerator GetDefaultWatchEnabledCoroutine()
	{
		WaitForSeconds wait = new WaitForSeconds(0.5f);
		while (!SubscriptionManager.LocalSubscriptionDataInitialized)
		{
			yield return wait;
		}
		ShowWatch(GetDefaultWatchEnabled());
	}

	private void OnLocalSubscriptionData()
	{
		if (VRRig.LocalRig != null)
		{
			ShowWatch(GetDefaultWatchEnabled());
		}
		bool flag = SubscriptionManager.IsLocalSubscribed();
		if (flag && _lastKnownSubscribed == false && _subscriptionBroadcast == null)
		{
			_subscriptionBroadcast = StartCoroutine(BroadcastWhenSharedDataShows(PlayerCosmeticsSystem.subscriptionKey, SharedSubscriptionIsActive, delegate
			{
				_subscriptionBroadcast = null;
			}));
		}
		_lastKnownSubscribed = flag;
	}

	private void OnEnable()
	{
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(this);
			return;
		}
		if (!_watchEnabled.HasValue)
		{
			StartCoroutine(GetDefaultWatchEnabledCoroutine());
		}
		UnsubscribeFromGifting();
		SubscribeToGifting();
		if (!_lastKnownSubscribed.HasValue && SubscriptionManager.LocalSubscriptionDataInitialized)
		{
			_lastKnownSubscribed = SubscriptionManager.IsLocalSubscribed();
		}
		if (!(Instance == this))
		{
			Instance = this;
			StartCoroutine(ClaimHaloForEarlierGiftsCoroutine());
			ShowWatch(LoadPref("GIFT_WATCH_ENABLED_PREF") == true);
		}
	}

	private void OnDisable()
	{
		UnsubscribeFromGifting();
		_subscriptionBroadcast = null;
		_haloBroadcast = null;
	}

	private void SubscribeToGifting()
	{
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Combine(SubscriptionManager.OnLocalSubscriptionData, new Action(OnLocalSubscriptionData));
		SubscriptionGifting.OnGiftReceived = (Action)Delegate.Combine(SubscriptionGifting.OnGiftReceived, new Action(OnGiftReceived));
		SubscriptionGifting.OnOtherPlayerReceivedGift = (Action<NetPlayer>)Delegate.Combine(SubscriptionGifting.OnOtherPlayerReceivedGift, new Action<NetPlayer>(OnOtherPlayerReceivedGift));
		SubscriptionGifting.OnLocalGiftsDeployed = (Action)Delegate.Combine(SubscriptionGifting.OnLocalGiftsDeployed, new Action(OnLocalGiftsDeployed));
		SubscriptionGifting.OnGiftsDeployed = (Action<int, NetPlayer>)Delegate.Combine(SubscriptionGifting.OnGiftsDeployed, new Action<int, NetPlayer>(OnGiftsDeployed));
		SubscriptionGifting.OnLocalGiftClaimed = (Action)Delegate.Combine(SubscriptionGifting.OnLocalGiftClaimed, new Action(OnLocalGiftClaimed));
		SubscriptionGifting.OnGiftClaimedInRoom = (Action<NetPlayer>)Delegate.Combine(SubscriptionGifting.OnGiftClaimedInRoom, new Action<NetPlayer>(OnGiftClaimedInRoom));
		SubscriptionGifting.OnEarlierGifterInRoom = (Action<NetPlayer, float>)Delegate.Combine(SubscriptionGifting.OnEarlierGifterInRoom, new Action<NetPlayer, float>(OnEarlierGifterInRoom));
		SubscriptionGifting.OnGifterWentAnonymous = (Action<NetPlayer>)Delegate.Combine(SubscriptionGifting.OnGifterWentAnonymous, new Action<NetPlayer>(OnGifterWentAnonymous));
	}

	private void UnsubscribeFromGifting()
	{
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Remove(SubscriptionManager.OnLocalSubscriptionData, new Action(OnLocalSubscriptionData));
		SubscriptionGifting.OnGiftReceived = (Action)Delegate.Remove(SubscriptionGifting.OnGiftReceived, new Action(OnGiftReceived));
		SubscriptionGifting.OnOtherPlayerReceivedGift = (Action<NetPlayer>)Delegate.Remove(SubscriptionGifting.OnOtherPlayerReceivedGift, new Action<NetPlayer>(OnOtherPlayerReceivedGift));
		SubscriptionGifting.OnLocalGiftsDeployed = (Action)Delegate.Remove(SubscriptionGifting.OnLocalGiftsDeployed, new Action(OnLocalGiftsDeployed));
		SubscriptionGifting.OnGiftsDeployed = (Action<int, NetPlayer>)Delegate.Remove(SubscriptionGifting.OnGiftsDeployed, new Action<int, NetPlayer>(OnGiftsDeployed));
		SubscriptionGifting.OnLocalGiftClaimed = (Action)Delegate.Remove(SubscriptionGifting.OnLocalGiftClaimed, new Action(OnLocalGiftClaimed));
		SubscriptionGifting.OnGiftClaimedInRoom = (Action<NetPlayer>)Delegate.Remove(SubscriptionGifting.OnGiftClaimedInRoom, new Action<NetPlayer>(OnGiftClaimedInRoom));
		SubscriptionGifting.OnEarlierGifterInRoom = (Action<NetPlayer, float>)Delegate.Remove(SubscriptionGifting.OnEarlierGifterInRoom, new Action<NetPlayer, float>(OnEarlierGifterInRoom));
		SubscriptionGifting.OnGifterWentAnonymous = (Action<NetPlayer>)Delegate.Remove(SubscriptionGifting.OnGifterWentAnonymous, new Action<NetPlayer>(OnGifterWentAnonymous));
	}

	public void DeployGifts()
	{
		SubscriptionGifting.Deploy(AnonymousMode);
	}

	public int GetLocalGiftsPurchased()
	{
		return SubscriptionManager.LocalSubGiftCounts?.Purchased ?? 0;
	}

	public int GetLocalFreeDays()
	{
		return SubscriptionManager.GetSubscriptionDetails().freeDays;
	}

	public GiftEligibility GetLocalGiftEligibility(out DateTimeOffset? eligibleAgain)
	{
		eligibleAgain = null;
		if (!SubscriptionManager.LocalSubscriptionDataResolved)
		{
			return GiftEligibility.Loading;
		}
		SubscriptionManager.SubGiftEligibility localSubGiftEligibility = SubscriptionManager.LocalSubGiftEligibility;
		if (localSubGiftEligibility == null)
		{
			return GiftEligibility.Unavailable;
		}
		DateTimeOffset? nextEligibleTime = localSubGiftEligibility.NextEligibleTime;
		if (nextEligibleTime.HasValue)
		{
			DateTimeOffset valueOrDefault = nextEligibleTime.GetValueOrDefault();
			if (!(valueOrDefault <= DateTimeOffset.UtcNow))
			{
				eligibleAgain = valueOrDefault;
				if (!SubscriptionManager.IsLocalSubscribed())
				{
					return GiftEligibility.RecentlyReceived;
				}
				return GiftEligibility.AlreadySubscribed;
			}
		}
		return GiftEligibility.Eligible;
	}

	private void OnGiftReceived()
	{
		this.LocalPlayerReceivedGift?.Invoke();
	}

	private void OnOtherPlayerReceivedGift(NetPlayer recipient)
	{
		this.OtherPlayerReceivedGift?.Invoke(recipient);
	}

	private void OnLocalGiftsDeployed()
	{
		this.LocalPlayerPurchasedGifts?.Invoke();
		ClaimHalo();
	}

	private IEnumerator ClaimHaloForEarlierGiftsCoroutine()
	{
		WaitForSeconds wait = new WaitForSeconds(0.5f);
		while (!SubscriptionManager.LocalSubscriptionDataInitialized || CosmeticsController.instance == null || !CosmeticsController.instance.v2_isCosmeticPlayFabCatalogDataLoaded || GorillaServer.Instance == null)
		{
			yield return wait;
		}
		if (GetLocalGiftsPurchased() <= 0)
		{
			yield break;
		}
		for (int attempt = 0; attempt < HaloStartupClaimRetryDelays.Length + 1; attempt++)
		{
			if (attempt > 0)
			{
				yield return new WaitForSecondsRealtime(HaloStartupClaimRetryDelays[attempt - 1]);
			}
			bool? failed = null;
			if (!ClaimHalo(delegate(bool requestFailed)
			{
				failed = requestFailed;
			}))
			{
				break;
			}
			while (!failed.HasValue)
			{
				yield return null;
			}
			if (!failed.Value)
			{
				break;
			}
		}
	}

	private bool ClaimHalo(Action<bool> finished = null)
	{
		if (_haloClaimRequested || GorillaServer.Instance == null || CosmeticsController.instance == null || CosmeticsController.instance.IsOwnedByPlayFabID(_haloPlayfabId))
		{
			return false;
		}
		_haloClaimRequested = true;
		GorillaServer.Instance.ClaimItem(_haloPlayfabId, delegate(GorillaServer.ClaimItemResponse response)
		{
			try
			{
				if (!response.granted)
				{
					Debug.LogError("VIMGiftSubManager: The server refused the halo claim");
				}
				else
				{
					OnHaloRedeem();
				}
			}
			finally
			{
				finished?.Invoke(obj: false);
			}
		}, delegate(string error)
		{
			Debug.LogError("VIMGiftSubManager: Couldn't claim the halo: " + error);
			_haloClaimRequested = false;
			finished?.Invoke(obj: true);
		});
		return true;
	}

	private void OnHaloRedeem()
	{
		CosmeticsController.instance.UnlockItem(_haloPlayfabId);
		CosmeticsController.instance.UpdateMyCosmetics();
		GorillaTagger.Instance.offlineVRRig.AddCosmetic(_haloPlayfabId);
		CosmeticsController.instance.RefreshWardrobesAfterUnlockChange();
		if (_haloBroadcast == null)
		{
			_haloBroadcast = StartCoroutine(BroadcastWhenSharedDataShows("InventoryDict", (string inventory) => inventory.Contains(_haloPlayfabId), delegate
			{
				_haloBroadcast = null;
			}));
		}
	}

	private void OnGiftsDeployed(int recipientCount, NetPlayer gifter)
	{
		if (gifter != null)
		{
			this.AnyPlayerPurchasedGifts?.Invoke(gifter);
		}
		this.GiftsDeployedInRoom?.Invoke(recipientCount, gifter);
	}

	private void OnLocalGiftClaimed()
	{
		this.OtherPlayerReceivedLocalGift?.Invoke();
	}

	private void OnGiftClaimedInRoom(NetPlayer gifter)
	{
		this.GiftClaimedInRoom?.Invoke(gifter);
	}

	private void OnEarlierGifterInRoom(NetPlayer gifter, float secondsSinceDeploy)
	{
		this.EarlierGifterInRoom?.Invoke(gifter, secondsSinceDeploy);
	}

	private void OnGifterWentAnonymous(NetPlayer gifter)
	{
		this.GifterWentAnonymous?.Invoke(gifter);
	}

	private IEnumerator BroadcastWhenSharedDataShows(string key, Func<string, bool> changeShows, Action done)
	{
		WaitForSecondsRealtime wait = new WaitForSecondsRealtime(1f);
		List<string> keys = new List<string> { key };
		for (int attempt = 0; attempt < 10; attempt++)
		{
			yield return wait;
			if (!NetworkSystem.Instance.InRoom)
			{
				break;
			}
			bool? shows = null;
			PlayFabClientAPI.GetSharedGroupData(new PlayFab.ClientModels.GetSharedGroupDataRequest
			{
				Keys = keys,
				SharedGroupId = NetworkSystem.Instance.LocalPlayer.UserId + "Inventory"
			}, delegate(GetSharedGroupDataResult result)
			{
				shows = result.Data.TryGetValue(key, out var value) && value.Value != null && changeShows(value.Value);
			}, delegate
			{
				shows = false;
			});
			while (!shows.HasValue)
			{
				yield return null;
			}
			if (shows.Value)
			{
				if (NetworkSystem.Instance.InRoom)
				{
					PhotonNetwork.RaiseEvent(199, null, new RaiseEventOptions
					{
						Receivers = ReceiverGroup.Others
					}, SendOptions.SendReliable);
				}
				break;
			}
		}
		done();
	}

	private static bool SharedSubscriptionIsActive(string json)
	{
		try
		{
			DateTimeOffset? dateTimeOffset = JsonConvert.DeserializeObject<PlayerCosmeticsSystem.SharedSubscriptionData>(json)?.ExpirationTime;
			int result;
			if (dateTimeOffset.HasValue)
			{
				DateTimeOffset valueOrDefault = dateTimeOffset.GetValueOrDefault();
				result = ((valueOrDefault > DateTimeOffset.UtcNow) ? 1 : 0);
			}
			else
			{
				result = 0;
			}
			return (byte)result != 0;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private void TestLocalPlayerReceivedGift()
	{
		OnGiftReceived();
	}

	private void TestLocalPlayerPurchasedGifts()
	{
		SubscriptionGifting.RecordLocalDeploy(AnonymousMode);
		this.LocalPlayerPurchasedGifts?.Invoke();
		OnGiftsDeployed(1, AnonymousMode ? null : NetworkSystem.Instance.LocalPlayer);
	}

	private void TestOtherPlayerReceivedLocalGift()
	{
		OnLocalGiftClaimed();
	}

	private void TestAnyPlayerPurchasedGifts()
	{
		NetPlayer gifter = NetworkSystem.Instance.LocalPlayer;
		if (NetworkSystem.Instance.InRoom)
		{
			NetPlayer[] allNetPlayers = NetworkSystem.Instance.AllNetPlayers;
			foreach (NetPlayer netPlayer in allNetPlayers)
			{
				if (netPlayer != null && !netPlayer.IsLocal)
				{
					gifter = netPlayer;
					break;
				}
			}
		}
		OnGiftsDeployed(1, gifter);
	}
}
