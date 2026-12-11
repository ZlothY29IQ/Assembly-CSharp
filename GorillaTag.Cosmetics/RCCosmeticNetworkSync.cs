using System;
using GorillaExtensions;
using Photon.Pun;
using UnityEngine;

namespace GorillaTag.Cosmetics;

public class RCCosmeticNetworkSync : MonoBehaviourPun, IPunObservable, IPunInstantiateMagicCallback
{
	public struct SyncedState
	{
		public byte state;

		public Vector3 position;

		public Quaternion rotation;

		public byte dataA;

		public byte dataB;

		public byte dataC;
	}

	private struct PoseSnapshot
	{
		public double time;

		public Vector3 position;

		public Quaternion rotation;
	}

	public SyncedState syncedState;

	private RCRemoteHoldable rcRemote;

	private const int k_maxSnapshots = 8;

	private readonly PoseSnapshot[] _snapshots = new PoseSnapshot[8];

	private int _snapshotCount;

	private void AddSnapshot(double sentServerTime, Vector3 position, Quaternion rotation)
	{
		if (_snapshotCount > 0)
		{
			double num = sentServerTime - _snapshots[_snapshotCount - 1].time;
			if (num <= 0.0 || num > 1.0)
			{
				_snapshotCount = 0;
			}
		}
		if (_snapshotCount == 8)
		{
			Array.Copy(_snapshots, 1, _snapshots, 0, 7);
			_snapshotCount--;
		}
		_snapshots[_snapshotCount++] = new PoseSnapshot
		{
			time = sentServerTime,
			position = position,
			rotation = rotation
		};
	}

	public bool TryGetInterpolatedPose(out Vector3 position, out Quaternion rotation)
	{
		position = default(Vector3);
		rotation = Quaternion.identity;
		if (_snapshotCount == 0)
		{
			return false;
		}
		double num = PhotonNetwork.Time - 2.0 / (double)PhotonNetwork.SerializationRate;
		int i;
		for (i = 0; i < _snapshotCount && _snapshots[i].time <= num; i++)
		{
		}
		PoseSnapshot poseSnapshot = _snapshots[Mathf.Min(i, _snapshotCount - 1)];
		PoseSnapshot poseSnapshot2 = _snapshots[Mathf.Max(i - 1, 0)];
		float t = ((poseSnapshot.time > poseSnapshot2.time) ? ((float)((num - poseSnapshot2.time) / (poseSnapshot.time - poseSnapshot2.time))) : 1f);
		position = Vector3.Lerp(poseSnapshot2.position, poseSnapshot.position, t);
		rotation = Quaternion.Slerp(poseSnapshot2.rotation, poseSnapshot.rotation, t);
		return true;
	}

	public void OnPhotonInstantiate(PhotonMessageInfo info)
	{
		if (info.Sender == null)
		{
			DestroyThis();
			return;
		}
		if (info.Sender != base.photonView.Owner || base.photonView.IsRoomView)
		{
			MonkeAgent.instance.SendReport("spoofed rc instantiate", info.Sender.UserId, info.Sender.NickName);
			DestroyThis();
			return;
		}
		object[] instantiationData = info.photonView.InstantiationData;
		if (instantiationData == null || instantiationData.Length < 1 || !(instantiationData[0] is int num))
		{
			DestroyThis();
			return;
		}
		if (VRRigCache.Instance.TryGetVrrig(NetworkSystem.Instance.GetPlayer(info.Sender.ActorNumber), out var playerRig) && num > -1 && num < playerRig.Rig.myBodyDockPositions.allObjects.Length)
		{
			rcRemote = playerRig.Rig.myBodyDockPositions.allObjects[num] as RCRemoteHoldable;
			if (rcRemote != null)
			{
				rcRemote.networkSync = this;
				rcRemote.WakeUpRemoteVehicle();
			}
		}
		if (rcRemote == null)
		{
			DestroyThis();
		}
	}

	public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
	{
		if (info.Sender != base.photonView.Owner)
		{
			return;
		}
		if (stream.IsWriting)
		{
			stream.SendNext(syncedState.state);
			stream.SendNext(syncedState.position);
			stream.SendNext((int)BitPackUtils.PackRotation(syncedState.rotation));
			stream.SendNext(syncedState.dataA);
			stream.SendNext(syncedState.dataB);
			stream.SendNext(syncedState.dataC);
		}
		else if (stream.IsReading)
		{
			byte state = syncedState.state;
			syncedState.state = (byte)stream.ReceiveNext();
			syncedState.position.SetValueSafe((Vector3)stream.ReceiveNext());
			syncedState.rotation.SetValueSafe(BitPackUtils.UnpackRotation((uint)(int)stream.ReceiveNext()));
			syncedState.dataA = (byte)stream.ReceiveNext();
			syncedState.dataB = (byte)stream.ReceiveNext();
			syncedState.dataC = (byte)stream.ReceiveNext();
			if (RCVehicle.IsMobilizedState(syncedState.state))
			{
				AddSnapshot(info.SentServerTime, syncedState.position, syncedState.rotation);
			}
			else
			{
				_snapshotCount = 0;
			}
			if (state != syncedState.state && rcRemote != null && rcRemote.Vehicle != null && !rcRemote.Vehicle.enabled)
			{
				rcRemote.WakeUpRemoteVehicle();
			}
		}
	}

	[PunRPC]
	public void HitRCVehicleRPC(Vector3 hitVelocity, bool isProjectile, PhotonMessageInfo info)
	{
		MonkeAgent.IncrementRPCCall(info, "HitRCVehicleRPC");
		if (!hitVelocity.IsValid(10000f))
		{
			MonkeAgent.instance.SendReport("nan rc hit", info.Sender.UserId, info.Sender.NickName);
		}
		else if (rcRemote != null && rcRemote.Vehicle != null)
		{
			rcRemote.Vehicle.AuthorityApplyImpact(hitVelocity, isProjectile);
		}
	}

	private void DestroyThis()
	{
		if (base.photonView.IsMine)
		{
			PhotonNetwork.Destroy(base.gameObject);
		}
		else
		{
			base.gameObject.SetActive(value: false);
		}
	}
}
