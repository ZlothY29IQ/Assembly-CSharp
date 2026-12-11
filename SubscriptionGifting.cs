using System;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using GorillaTagScripts;
using GorillaTagScripts.Subscription;
using Newtonsoft.Json;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

public static class SubscriptionGifting
{
	[Serializable]
	private class DeployOutcome
	{
		public int Count;

		public int? GifterActorNr;

		public int[] RecipientActorNrs;

		public string RoomCode;
	}

	private class PropertyListener : IInRoomCallbacks
	{
		public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
		{
			if (targetPlayer != null && !targetPlayer.IsLocal && changedProps.TryGetValue("giftDeploy", out var value) && value == null)
			{
				NetPlayer player = NetworkSystem.Instance.GetPlayer(targetPlayer);
				if (player != null)
				{
					OnGifterWentAnonymous?.Invoke(player);
				}
			}
		}

		public void OnPlayerEnteredRoom(Player newPlayer)
		{
		}

		public void OnPlayerLeftRoom(Player otherPlayer)
		{
		}

		public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
		{
		}

		public void OnMasterClientSwitched(Player newMasterClient)
		{
		}
	}

	private const string GiftReceivedNotificationTitle = "SubGift";

	private const string GiftClaimedNotificationTitle = "SubGiftClaimed";

	private const string GiftsDeployedNotificationTitle = "SubGiftsDeployed";

	private const string InventoryChangedNotificationTitle = "Inventory Changed";

	private const string GiftInGameId = "GTFC_GIFT";

	private const string LastDeployProperty = "giftDeploy";

	private static readonly NetEventOptions deployEventOptions = new NetEventOptions
	{
		Flags = new WebFlags(3),
		TargetActors = new int[1] { -1 }
	};

	private static readonly CallLimiter claimEventLimiter = new CallLimiter(10, 5f);

	private static readonly PropertyListener propertyListener = new PropertyListener();

	[OnEnterPlay_Set(true)]
	private static bool inventoryMayHaveGifts = true;

	[OnEnterPlay_Set(false)]
	private static bool lastDeployAnonymous;

	[OnEnterPlay_SetNull]
	private static string lastDeployRoom;

	[OnEnterPlay_SetNull]
	public static Action<int, NetPlayer> OnGiftsDeployed;

	[OnEnterPlay_SetNull]
	public static Action OnLocalGiftsDeployed;

	[OnEnterPlay_SetNull]
	public static Action OnGiftReceived;

	[OnEnterPlay_SetNull]
	public static Action<NetPlayer> OnOtherPlayerReceivedGift;

	[OnEnterPlay_SetNull]
	public static Action OnLocalGiftClaimed;

	[OnEnterPlay_SetNull]
	public static Action<NetPlayer> OnGiftClaimedInRoom;

	[OnEnterPlay_SetNull]
	public static Action<NetPlayer, float> OnEarlierGifterInRoom;

	[OnEnterPlay_SetNull]
	public static Action<NetPlayer> OnGifterWentAnonymous;

	public static bool LastDeployAnonymous => lastDeployAnonymous;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Init()
	{
		RoomSystem.JoinedRoomEvent -= new Action(OnJoinedRoom);
		RoomSystem.JoinedRoomEvent += new Action(OnJoinedRoom);
		RoomSystem.LeftRoomEvent -= new Action(OnLeftRoom);
		RoomSystem.LeftRoomEvent += new Action(OnLeftRoom);
		RoomSystem.PlayerJoinedEvent -= new Action<NetPlayer>(CheckEarlierGifter);
		RoomSystem.PlayerJoinedEvent += new Action<NetPlayer>(CheckEarlierGifter);
		PhotonNetwork.RemoveCallbackTarget(propertyListener);
		PhotonNetwork.AddCallbackTarget(propertyListener);
		MothershipClientApiUnity.OnMessageNotificationSocket -= new Action<NotificationsMessageResponse, IntPtr>(OnNotification);
		MothershipClientApiUnity.OnMessageNotificationSocket += new Action<NotificationsMessageResponse, IntPtr>(OnNotification);
	}

	private static void OnJoinedRoom()
	{
		NetworkSystem.Instance.OnRaiseEvent -= OnEvent;
		NetworkSystem.Instance.OnRaiseEvent += OnEvent;
		NetPlayer[] allNetPlayers = NetworkSystem.Instance.AllNetPlayers;
		for (int i = 0; i < allNetPlayers.Length; i++)
		{
			CheckEarlierGifter(allNetPlayers[i]);
		}
		if (inventoryMayHaveGifts)
		{
			DeployUndeployedGifts();
		}
	}

	private static void OnLeftRoom()
	{
		NetworkSystem.Instance.OnRaiseEvent -= OnEvent;
	}

	public static void Deploy(bool anonymous)
	{
		RecordLocalDeploy(anonymous);
		NetworkSystemRaiseEvent.RaiseEvent(52, new object[1] { anonymous }, deployEventOptions, reliable: true);
	}

	public static void RecordLocalDeploy(bool anonymous)
	{
		lastDeployAnonymous = anonymous;
		lastDeployRoom = NetworkSystem.Instance.RoomName;
	}

	private static void DeployUndeployedGifts()
	{
		MothershipClientApiUnity.GetUserInventory(delegate(MothershipGetInventoryResponse inventory)
		{
			if ((inventoryMayHaveGifts = inventory.Results.Any((KeyValuePair<string, MothershipPlayerInventorySummary> playerInventory) => playerInventory.Value.entitlements.Any((MothershipInventoryItemSummary entitlement) => entitlement.in_game_id == "GTFC_GIFT" && entitlement.quantity > 0))) && NetworkSystem.Instance.InRoom && VIMGiftSubManager.Instance != null)
			{
				Deploy(VIMGiftSubManager.Instance.AnonymousMode);
			}
		}, delegate(MothershipError error, int _)
		{
			GTDev.LogWarning("SubscriptionGifting: Couldn't check the inventory for gifts: " + error.Message);
		});
	}

	private static void OnDeployResult(object data)
	{
		if (data is object[] array && array.Length == 3)
		{
			object obj = array[1];
			if (!(obj is byte) || (byte)obj != 0)
			{
				GTDev.LogWarning($"SubscriptionGifting: Deploy failed with result {array[1]}: {array[2]}");
				return;
			}
			SubscriptionManager.InitializePersonalSubscriptionData();
			OnLocalGiftsDeployed?.Invoke();
		}
	}

	private static void OnDeployNotification(string json)
	{
		DeployOutcome deployOutcome;
		try
		{
			deployOutcome = JsonConvert.DeserializeObject<DeployOutcome>(json);
		}
		catch (Exception ex)
		{
			GTDev.LogError("SubscriptionGifting: Couldn't parse deploy outcome " + json + ": " + ex.Message);
			return;
		}
		if (deployOutcome == null || !NetworkSystem.Instance.InRoom || deployOutcome.RoomCode != NetworkSystem.Instance.RoomName)
		{
			return;
		}
		int? gifterActorNr = deployOutcome.GifterActorNr;
		object obj;
		if (gifterActorNr.HasValue)
		{
			int valueOrDefault = gifterActorNr.GetValueOrDefault();
			obj = NetworkSystem.Instance.GetNetPlayerByID(valueOrDefault);
		}
		else
		{
			obj = null;
		}
		NetPlayer netPlayer = (NetPlayer)obj;
		if (netPlayer != null && netPlayer.IsLocal)
		{
			PublishLastDeploy();
		}
		PlayerCosmeticsSystem.UpdatePlayerCosmetics(netPlayer);
		OnGiftsDeployed?.Invoke(deployOutcome.Count, netPlayer);
		int[] array = deployOutcome.RecipientActorNrs ?? Array.Empty<int>();
		foreach (int playerActorNumber in array)
		{
			NetPlayer netPlayerByID = NetworkSystem.Instance.GetNetPlayerByID(playerActorNumber);
			if (netPlayerByID != null && !netPlayerByID.IsLocal)
			{
				OnOtherPlayerReceivedGift?.Invoke(netPlayerByID);
			}
		}
	}

	private static void OnNotification(NotificationsMessageResponse notification, nint _)
	{
		switch (notification.Title)
		{
		case "SubGift":
			SubscriptionManager.InitializePersonalSubscriptionData();
			OnGiftReceived?.Invoke();
			break;
		case "SubGiftClaimed":
			OnLocalGiftClaimed?.Invoke();
			AnnounceLocalGiftClaimed();
			break;
		case "SubGiftsDeployed":
			OnDeployNotification(notification.Body);
			break;
		case "Inventory Changed":
			if (notification.Body.Contains("GTFC_GIFT"))
			{
				inventoryMayHaveGifts = true;
			}
			break;
		}
	}

	private static void OnEvent(byte code, object data, int source)
	{
		switch (code)
		{
		case 53:
			OnClaimEvent(source);
			break;
		case 52:
			if (source <= 0)
			{
				OnDeployResult(data);
			}
			break;
		}
	}

	private static void AnnounceLocalGiftClaimed()
	{
		if (!lastDeployAnonymous && NetworkSystem.Instance.InRoom && !(lastDeployRoom != NetworkSystem.Instance.RoomName))
		{
			NetworkSystemRaiseEvent.RaiseEvent(53, null, NetworkSystemRaiseEvent.neoOthers, reliable: true);
		}
	}

	private static void OnClaimEvent(int source)
	{
		if (source > 0 && claimEventLimiter.CheckCallTime(Time.unscaledTime))
		{
			NetPlayer netPlayerByID = NetworkSystem.Instance.GetNetPlayerByID(source);
			if (netPlayerByID != null && !netPlayerByID.IsLocal)
			{
				OnGiftClaimedInRoom?.Invoke(netPlayerByID);
			}
		}
	}

	private static void PublishLastDeploy()
	{
		PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { 
		{
			"giftDeploy",
			new object[2]
			{
				NetworkSystem.Instance.RoomName,
				NetworkSystem.Instance.ServerTimestamp
			}
		} });
	}

	public static void HideLastDeploy()
	{
		Player localPlayer = PhotonNetwork.LocalPlayer;
		if (localPlayer != null && localPlayer.CustomProperties.ContainsKey("giftDeploy"))
		{
			PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { "giftDeploy", null } });
		}
		OnGifterWentAnonymous?.Invoke(NetworkSystem.Instance.LocalPlayer);
	}

	private static void CheckEarlierGifter(NetPlayer player)
	{
		if (player is PunNetPlayer { PlayerRef: { } playerRef } && playerRef.CustomProperties.TryGetValue("giftDeploy", out var value) && value is object[] array && array.Length == 2 && array[0] is string text && !(text != NetworkSystem.Instance.RoomName) && array[1] is int num)
		{
			float num2 = (float)(NetworkSystem.Instance.ServerTimestamp - num) / 1000f;
			if (num2 >= 0f)
			{
				OnEarlierGifterInRoom?.Invoke(player, num2);
			}
		}
	}
}
