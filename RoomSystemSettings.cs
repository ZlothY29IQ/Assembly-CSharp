using System.Collections.Generic;
using GorillaGameModes;
using GorillaTag;
using UnityEngine;

[CreateAssetMenu(menuName = "ScriptableObjects/Networking/RoomSystemSettings", order = 2)]
internal class RoomSystemSettings : ScriptableObject
{
	[SerializeField]
	private ExpectedUsersDecayTimer expectedUsersTimer;

	[SerializeField]
	private TickSystemTimer resyncNetworkTimeTimer;

	[SerializeField]
	private CallLimiterWithCooldown statusEffectLimiter;

	[SerializeField]
	private CallLimiterWithCooldown soundEffectLimiter;

	[SerializeField]
	private CallLimiterWithCooldown soundEffectOtherLimiter;

	[SerializeField]
	private CallLimiterWithCooldown playerEffectLimiter;

	[SerializeField]
	private CallLimiterWithCooldown lavaSyncLimiter;

	[SerializeField]
	private GameObject playerImpactEffect;

	[SerializeField]
	private List<RoomSystem.PlayerEffectConfig> playerEffects = new List<RoomSystem.PlayerEffectConfig>();

	[SerializeField]
	private int pausedDCTimer;

	[SerializeField]
	private RoomCount publicRoomCountZoneModeMapping;

	[SerializeField]
	private PrivateRoomCount privateRoomCountZoneModeMapping;

	[SerializeField]
	private RoomCount subsPublicRoomCountZoneModeMapping;

	[SerializeField]
	private PrivateRoomCount subsPrivateRoomCountZoneModeMapping;

	public ExpectedUsersDecayTimer ExpectedUsersTimer => expectedUsersTimer;

	public TickSystemTimer ResyncNetworkTimeTimer => resyncNetworkTimeTimer;

	public CallLimiterWithCooldown StatusEffectLimiter => statusEffectLimiter;

	public CallLimiterWithCooldown SoundEffectLimiter => soundEffectLimiter;

	public CallLimiterWithCooldown SoundEffectOtherLimiter => soundEffectOtherLimiter;

	public CallLimiterWithCooldown PlayerEffectLimiter => playerEffectLimiter;

	public CallLimiterWithCooldown LavaSyncLimiter => lavaSyncLimiter;

	public GameObject PlayerImpactEffect => playerImpactEffect;

	public List<RoomSystem.PlayerEffectConfig> PlayerEffects => playerEffects;

	public int PausedDCTimer => pausedDCTimer;

	public int GetRoomCount(bool privateRoom, bool sub)
	{
		int num;
		if (privateRoom)
		{
			num = (sub ? subsPrivateRoomCountZoneModeMapping.GetRoomCount() : privateRoomCountZoneModeMapping.GetRoomCount());
		}
		else
		{
			num = (sub ? subsPublicRoomCountZoneModeMapping.GetRoomCount() : publicRoomCountZoneModeMapping.GetRoomCount());
		}
		if (num == 0)
		{
			num = 10;
			Debug.LogError($"'{name}' has a room size of 0, which Photon would treat as unlimited, for privateRoom={privateRoom}, sub={sub}. Using {num} instead.", this);
		}
		return num;
	}

	public int GetRoomCount(GTZone zone, GameModeType mode, bool privateRoom, bool sub)
	{
		int num;
		if (privateRoom)
		{
			num = (sub ? subsPrivateRoomCountZoneModeMapping.GetRoomCount(zone, mode) : privateRoomCountZoneModeMapping.GetRoomCount(zone, mode));
		}
		else
		{
			num = (sub ? subsPublicRoomCountZoneModeMapping.GetRoomCount(zone, mode) : publicRoomCountZoneModeMapping.GetRoomCount(zone, mode));
		}
		if (num == 0)
		{
			num = 10;
			Debug.LogError($"'{name}' has a room size of 0, which Photon would treat as unlimited, for zone={zone}, mode={mode}, privateRoom={privateRoom}, sub={sub}. Using {num} instead.", this);
		}
		return num;
	}
}
