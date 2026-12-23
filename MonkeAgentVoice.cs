using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using GorillaExtensions;
using GorillaNetworking;
using POpusCodec.Enums;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;
using Photon.Voice.Unity;
using UnityEngine;

public class MonkeAgentVoice : IInRoomCallbacks, IMatchmakingCallbacks
{
	private class VoicePlayerInfo
	{
		public CallLimiter RateLimit;

		public int ActorNumber;

		public NetPlayer PUNPlayer;

		public bool LoggedRateLimit;

		public VoicePlayerInfo(CallLimiter rateLimit)
		{
			RateLimit = rateLimit;
			ActorNumber = -1;
			PUNPlayer = null;
			LoggedRateLimit = false;
		}

		public void Reset()
		{
			RateLimit.Reset();
			ActorNumber = -1;
			PUNPlayer = null;
			LoggedRateLimit = false;
		}
	}

	private static MonkeAgentVoice s_instance;

	private static CallLimiter s_rateLimitTemplate;

	private static readonly Stack<VoicePlayerInfo> s_playerInfoPool;

	private static readonly List<VoicePlayerInfo> s_playerInfos;

	private static LoadBalancingClient s_attachedVoiceClient;

	static MonkeAgentVoice()
	{
		s_rateLimitTemplate = new CallLimiter(10, 600f);
		s_playerInfoPool = new Stack<VoicePlayerInfo>(20);
		s_playerInfos = new List<VoicePlayerInfo>(20);
	}

	[RuntimeInitializeOnLoadMethod]
	private static void Load()
	{
		s_instance = new MonkeAgentVoice();
		for (int i = 0; i < 20; i++)
		{
			s_playerInfoPool.Push(new VoicePlayerInfo(s_rateLimitTemplate.GetCopy()));
		}
		RoomSystem.LeftRoomEvent += new Action(LeftPUNRoom);
		RoomSystem.PlayerLeftEvent += new Action<NetPlayer>(PlayerLeftPUNRoom);
		GorillaTagger.OnPlayerSpawned(() =>
		{
			NetworkSystem.Instance.SetRemoteLinkValidator(CheckVoiceLink);
			AttachToVoiceClient();
		});
	}

	public static void AttachToVoiceClient()
	{
		PhotonVoiceNetwork instance = PhotonVoiceNetwork.Instance;
		if (s_instance != null && !(instance == null))
		{
			LoadBalancingClient client = instance.Client;
			if (client != null && client != s_attachedVoiceClient)
			{
				client.AddCallbackTarget(s_instance);
				s_attachedVoiceClient = client;
			}
		}
	}

	private static bool CheckVoiceLink(RemoteVoiceLink voiceLink)
	{
		try
		{
			LoadBalancingTransport client = NetworkSystem.Instance.VoiceConnection.Client;
			if (!client.CurrentRoom.PublishUserId)
			{
				return RejectVoiceLink(voiceLink, "the voice room does not publish user IDs");
			}
			Player senderVoice = client.CurrentRoom.GetPlayer(voiceLink.PlayerId);
			if (senderVoice == null)
			{
				return RejectVoiceLink(voiceLink, "the sender is not in the voice room");
			}
			NetPlayer netPlayer = null;
			int num = ((voiceLink.Info.UserData is int num2) ? num2 : (-1)) / PhotonNetwork.MAX_VIEW_IDS;
			VoicePlayerInfo voicePlayerInfo = s_playerInfos.Find((VoicePlayerInfo pi) => pi.ActorNumber == senderVoice.ActorNumber);
			if (voicePlayerInfo == null)
			{
				return RejectVoiceLink(voiceLink, "the sender has no matching player in the PUN room");
			}
			netPlayer = voicePlayerInfo.PUNPlayer;
			if (netPlayer.ActorNumber != num)
			{
				return RejectVoiceLink(voiceLink, $"the link targets actor {num}, not the sender (actor {netPlayer.ActorNumber})");
			}
			SO_NetworkVoiceSettings voiceSettingsSO = NetworkSystem.Instance.VoiceSettingsSO;
			SamplingRate samplingRate = (SamplingRate)voiceLink.Info.SamplingRate;
			int bitrate = voiceLink.Info.Bitrate;
			bool num3 = bitrate != voiceSettingsSO.Bitrate && bitrate != voiceSettingsSO.SubsBitrate;
			bool flag = samplingRate != voiceSettingsSO.SamplingRate && samplingRate != voiceSettingsSO.SubsSamplingRate;
			bool flag2 = voiceLink.Info.FrameDurationUs != (int)voiceSettingsSO.FrameDuration;
			if ((num3 | flag | flag2) || !(voiceLink.Info.UserData is int))
			{
				return RejectVoiceLink(voiceLink, "its codec settings do not match this client's VoiceSettings (expects bitrate " + $"{voiceSettingsSO.Bitrate}/{voiceSettingsSO.SubsBitrate}, sampling rate " + $"{(int)voiceSettingsSO.SamplingRate}/{(int)voiceSettingsSO.SubsSamplingRate}, " + $"frame {(int)voiceSettingsSO.FrameDuration}us, int user data)");
			}
			if (voiceLink.Info.Channels > 2 || voiceLink.Info.Channels < 1)
			{
				return RejectVoiceLink(voiceLink, "unsupported channel count");
			}
			if (senderVoice.ActorNumber != client.LocalPlayer.ActorNumber && !voicePlayerInfo.RateLimit.CheckCallTime(Time.unscaledTime))
			{
				if (voicePlayerInfo.LoggedRateLimit)
				{
					return false;
				}
				voicePlayerInfo.LoggedRateLimit = true;
				return RejectVoiceLink(voiceLink, "the sender is rate limited (further rate-limited links from this player are not logged)");
			}
		}
		catch (Exception ex)
		{
			return RejectVoiceLink(voiceLink, "validation threw " + ex.GetType().Name + ": " + ex.Message);
		}
		return true;
	}

	private static bool RejectVoiceLink(RemoteVoiceLink voiceLink, string reason)
	{
		_ = voiceLink?.Info;
		return false;
	}

	private static void StorePlayerInfo(Player newPlayer)
	{
		if (newPlayer == null)
		{
			return;
		}
		NetPlayer punPlayer = FindPUNPlayer(newPlayer.UserId);
		if (punPlayer == null)
		{
			return;
		}
		VoicePlayerInfo result = s_playerInfos.Find((VoicePlayerInfo p) => punPlayer == p.PUNPlayer);
		if (result == null)
		{
			if (!s_playerInfoPool.TryPop(out result))
			{
				result = new VoicePlayerInfo(s_rateLimitTemplate.GetCopy());
			}
			s_playerInfos.Add(result);
		}
		result.PUNPlayer = punPlayer;
		result.ActorNumber = newPlayer.ActorNumber;
	}

	private static NetPlayer FindPUNPlayer(string id)
	{
		NetPlayer[] allNetPlayers = NetworkSystem.Instance.AllNetPlayers;
		foreach (NetPlayer netPlayer in allNetPlayers)
		{
			if (netPlayer.MothershipId == id)
			{
				return netPlayer;
			}
		}
		return null;
	}

	private static void LeftPUNRoom()
	{
		foreach (VoicePlayerInfo s_playerInfo in s_playerInfos)
		{
			s_playerInfo.Reset();
			s_playerInfoPool.Push(s_playerInfo);
		}
		s_playerInfos.Clear();
	}

	private static void PlayerLeftPUNRoom(NetPlayer player)
	{
		int num = s_playerInfos.FindIndex((VoicePlayerInfo info) => info.PUNPlayer == player);
		if (num != -1)
		{
			VoicePlayerInfo voicePlayerInfo = s_playerInfos[num];
			int actorNumber = voicePlayerInfo.ActorNumber;
			voicePlayerInfo.Reset();
			s_playerInfos.RemoveAt(num);
			s_playerInfoPool.Push(voicePlayerInfo);
			PhotonVoiceNetwork instance = PhotonVoiceNetwork.Instance;
			if (!instance.IsNull())
			{
				instance.VoiceClient?.onPlayerLeave(0, actorNumber);
			}
		}
	}

	public void OnJoinedRoom()
	{
		foreach (Player value in PhotonVoiceNetwork.Instance.Client.CurrentRoom.Players.Values)
		{
			StorePlayerInfo(value);
		}
	}

	public void OnPlayerEnteredRoom(Player newPlayer)
	{
		StorePlayerInfo(newPlayer);
	}

	public void OnPlayerLeftRoom(Player otherPlayer)
	{
	}

	public void OnLeftRoom()
	{
	}

	public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
	{
	}

	public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
	{
	}

	public void OnMasterClientSwitched(Player newMasterClient)
	{
	}

	public void OnFriendListUpdate(List<FriendInfo> friendList)
	{
	}

	public void OnCreatedRoom()
	{
	}

	public void OnCreateRoomFailed(short returnCode, string message)
	{
	}

	public void OnJoinRoomFailed(short returnCode, string message)
	{
	}

	public void OnJoinRandomFailed(short returnCode, string message)
	{
	}

	public void OnPreLeavingRoom()
	{
	}
}
