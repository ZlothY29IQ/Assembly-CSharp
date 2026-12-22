using System;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(XSceneRefTarget))]
[AddComponentMenu("GorillaTag/Environment/Pullable Switch State")]
public class PullableSwitchState : NetworkComponent
{
	private enum SwitchMsg : byte
	{
		GrabLeft,
		GrabRight,
		Release,
		PulledDown,
		Reset,
		PullSuccess,
		PullFailure
	}

	internal const int NO_HOLDER = 0;

	[Tooltip("Also editable from the PullableSwitch inspector. If > 0, the master automatically resets the switch back up this many seconds after it was pulled down. 0 = stays down until ResetSwitch is called.")]
	[SerializeField]
	private float autoResetDelay;

	private int holderActorNr;

	private bool isLeftHand;

	private bool isDown;

	private float downTime;

	private const float PENDING_GRACE_PERIOD = 1f;

	private float pendingGrabTime;

	private float pendingReleaseTime;

	private float pendingDownTime;

	private readonly CallLimiter pullResultCallLimiter = new CallLimiter(10, 1f);

	internal float AutoResetDelay
	{
		get
		{
			return autoResetDelay;
		}
		set
		{
			autoResetDelay = Mathf.Max(0f, value);
		}
	}

	internal int HolderActorNr => holderActorNr;

	internal bool IsHeldByAnyone => holderActorNr != 0;

	internal bool HolderIsLeftHand => isLeftHand;

	internal bool IsDown => isDown;

	internal bool IsHeldLocally
	{
		get
		{
			if (holderActorNr != 0)
			{
				return holderActorNr == LocalActorNr;
			}
			return false;
		}
	}

	private static int LocalActorNr
	{
		get
		{
			if (PhotonNetwork.LocalPlayer == null)
			{
				return -1;
			}
			return PhotonNetwork.LocalPlayer.ActorNumber;
		}
	}

	private static bool HasAuthority
	{
		get
		{
			if (PhotonNetwork.InRoom)
			{
				return PhotonNetwork.IsMasterClient;
			}
			return true;
		}
	}

	private static float PendingStamp
	{
		get
		{
			if (!HasAuthority)
			{
				return Time.time;
			}
			return 0f;
		}
	}

	internal event Action<bool> onDownChanged;

	internal event Action<bool> onPullResult;

	internal override void OnEnable()
	{
		base.OnEnable();
		NetworkSystem.Instance.OnPlayerLeft += new Action<NetPlayer>(OnPlayerLeft);
		NetworkSystem.Instance.OnJoinedRoomEvent += new Action(OnRoomChanged);
		NetworkSystem.Instance.OnReturnedToSinglePlayer += new Action(OnRoomChanged);
	}

	internal override void OnDisable()
	{
		base.OnDisable();
		if (NetworkSystem.Instance != null)
		{
			NetworkSystem.Instance.OnPlayerLeft -= new Action<NetPlayer>(OnPlayerLeft);
			NetworkSystem.Instance.OnJoinedRoomEvent -= new Action(OnRoomChanged);
			NetworkSystem.Instance.OnReturnedToSinglePlayer -= new Action(OnRoomChanged);
		}
	}

	private void Update()
	{
		if (isDown && autoResetDelay > 0f && HasAuthority && Time.time - downTime >= autoResetDelay)
		{
			RequestReset();
		}
	}

	private void OnPlayerLeft(NetPlayer player)
	{
		if (player != null && holderActorNr != 0 && player.ActorNumber == holderActorNr)
		{
			holderActorNr = 0;
		}
	}

	private void OnRoomChanged()
	{
		holderActorNr = 0;
		pendingGrabTime = (pendingReleaseTime = (pendingDownTime = 0f));
	}

	internal bool NotifyGrabbed(bool leftHand)
	{
		if (isDown || holderActorNr != 0)
		{
			return false;
		}
		holderActorNr = LocalActorNr;
		isLeftHand = leftHand;
		pendingGrabTime = PendingStamp;
		pendingReleaseTime = 0f;
		if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
		{
			SendRPC("RPC_PullableSwitchMessage", RpcTarget.MasterClient, (!leftHand) ? ((byte)1) : ((byte)0));
		}
		return true;
	}

	internal void NotifyReleased()
	{
		if (IsHeldLocally)
		{
			holderActorNr = 0;
			pendingGrabTime = 0f;
			pendingReleaseTime = PendingStamp;
			if (PhotonNetwork.InRoom)
			{
				SendRPC("RPC_PullableSwitchMessage", RpcTarget.Others, (byte)2);
			}
		}
	}

	internal void NotifyPulledDown()
	{
		if (IsHeldLocally && !isDown)
		{
			holderActorNr = 0;
			pendingGrabTime = 0f;
			pendingReleaseTime = PendingStamp;
			pendingDownTime = PendingStamp;
			if (PhotonNetwork.InRoom)
			{
				SendRPC("RPC_PullableSwitchMessage", RpcTarget.Others, (byte)3);
			}
			SetDown(down: true);
		}
	}

	public void RequestReset()
	{
		if (HasAuthority && isDown)
		{
			if (PhotonNetwork.InRoom)
			{
				SendRPC("RPC_PullableSwitchMessage", RpcTarget.Others, (byte)4);
			}
			SetDown(down: false);
		}
	}

	internal void NotifyPullResult(bool success)
	{
		if (PhotonNetwork.InRoom)
		{
			SendRPC("RPC_PullableSwitchMessage", RpcTarget.Others, (byte)(success ? 5 : 6));
		}
		onPullResult?.Invoke(success);
	}

	private void SetDown(bool down)
	{
		if (isDown != down)
		{
			isDown = down;
			if (down)
			{
				downTime = Time.time;
				holderActorNr = 0;
			}
			onDownChanged?.Invoke(down);
		}
	}

	[PunRPC]
	public void RPC_PullableSwitchMessage(byte msgType, PhotonMessageInfo info)
	{
		MonkeAgent.IncrementRPCCall(info, "RPC_PullableSwitchMessage");
		if (info.Sender == null)
		{
			return;
		}
		int actorNumber = info.Sender.ActorNumber;
		switch ((SwitchMsg)msgType)
		{
		case SwitchMsg.GrabLeft:
		case SwitchMsg.GrabRight:
			if (PhotonNetwork.IsMasterClient && holderActorNr == 0 && !isDown)
			{
				holderActorNr = actorNumber;
				isLeftHand = msgType == 0;
			}
			break;
		case SwitchMsg.Release:
			if (holderActorNr == actorNumber)
			{
				holderActorNr = 0;
			}
			break;
		case SwitchMsg.PulledDown:
			if (holderActorNr == actorNumber)
			{
				SetDown(down: true);
			}
			break;
		case SwitchMsg.Reset:
			if (info.Sender.IsMasterClient)
			{
				SetDown(down: false);
			}
			break;
		case SwitchMsg.PullSuccess:
		case SwitchMsg.PullFailure:
			if (pullResultCallLimiter.CheckCallTime(Time.time))
			{
				onPullResult?.Invoke(msgType == 5);
			}
			break;
		}
	}

	protected override void WriteDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		stream.SendNext(holderActorNr);
		stream.SendNext(isLeftHand);
		stream.SendNext(isDown);
	}

	protected override void ReadDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		if (info.Sender == null || !info.Sender.IsMasterClient)
		{
			return;
		}
		int num = (int)stream.ReceiveNext();
		bool flag = (bool)stream.ReceiveNext();
		bool flag2 = (bool)stream.ReceiveNext();
		int localActorNr = LocalActorNr;
		float time = Time.time;
		if (pendingGrabTime > 0f)
		{
			if (num != 0 || time - pendingGrabTime > 1f)
			{
				pendingGrabTime = 0f;
			}
			else
			{
				num = holderActorNr;
				flag = isLeftHand;
			}
		}
		if (pendingReleaseTime > 0f)
		{
			if (num != localActorNr || time - pendingReleaseTime > 1f)
			{
				pendingReleaseTime = 0f;
			}
			else
			{
				num = 0;
			}
		}
		if (pendingDownTime > 0f)
		{
			if (flag2 || time - pendingDownTime > 1f)
			{
				pendingDownTime = 0f;
			}
			else
			{
				flag2 = true;
			}
		}
		holderActorNr = (Utils.PlayerInRoom(num) ? num : 0);
		isLeftHand = flag;
		SetDown(flag2);
	}

	internal static VRRig FindRigForActor(int actorNr)
	{
		if (VRRigCache.Instance.TryGetVrrig(actorNr, out var playerRig))
		{
			return playerRig.Rig;
		}
		return null;
	}
}
