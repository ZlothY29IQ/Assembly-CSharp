using System;
using System.Collections.Generic;
using UnityEngine;

namespace GorillaTag.Audio;

[RequireComponent(typeof(VRRigCollection))]
public class LoudSpeakerTrigger : MonoBehaviour
{
	[SerializeField]
	private LoudSpeakerNetwork _network;

	[SerializeField]
	private VRRigCollection _rigCollection;

	private readonly List<RigContainer> _playersInZone = new List<RigContainer>();

	private RigContainer _broadcastingRig;

	private int _broadcastingActorNumber = -1;

	private bool _broadcastingIsLocal;

	private void Awake()
	{
		if (_rigCollection == null)
		{
			_rigCollection = GetComponent<VRRigCollection>();
		}
		if (_network == null)
		{
			_network = GetComponentInParent<LoudSpeakerNetwork>();
		}
	}

	private void OnEnable()
	{
		if (_rigCollection == null)
		{
			return;
		}
		VRRigCollection rigCollection = _rigCollection;
		rigCollection.playerEnteredCollection = (Action<RigContainer>)Delegate.Combine(rigCollection.playerEnteredCollection, new Action<RigContainer>(OnPlayerEntered));
		VRRigCollection rigCollection2 = _rigCollection;
		rigCollection2.playerLeftCollection = (Action<RigContainer>)Delegate.Combine(rigCollection2.playerLeftCollection, new Action<RigContainer>(OnPlayerLeft));
		if (NetworkSystem.Instance != null)
		{
			NetworkSystem.Instance.OnJoinedRoomEvent += new Action(OnJoinedRoom);
		}
		foreach (RigContainer rig in _rigCollection.Rigs)
		{
			OnPlayerEntered(rig);
		}
	}

	private void OnDisable()
	{
		if (_rigCollection != null)
		{
			VRRigCollection rigCollection = _rigCollection;
			rigCollection.playerEnteredCollection = (Action<RigContainer>)Delegate.Remove(rigCollection.playerEnteredCollection, new Action<RigContainer>(OnPlayerEntered));
			VRRigCollection rigCollection2 = _rigCollection;
			rigCollection2.playerLeftCollection = (Action<RigContainer>)Delegate.Remove(rigCollection2.playerLeftCollection, new Action<RigContainer>(OnPlayerLeft));
		}
		if (NetworkSystem.Instance != null)
		{
			NetworkSystem.Instance.OnJoinedRoomEvent -= new Action(OnJoinedRoom);
		}
		if (_network != null && !_network.gameObject.activeInHierarchy)
		{
			_broadcastingRig = null;
			_broadcastingActorNumber = -1;
			_broadcastingIsLocal = false;
		}
		else
		{
			StopBroadcast();
		}
		_playersInZone.Clear();
	}

	private void OnPlayerEntered(RigContainer rig)
	{
		if (!(rig == null) && !_playersInZone.Contains(rig))
		{
			_playersInZone.Add(rig);
			if (_broadcastingRig == null)
			{
				BroadcastNextPlayer();
			}
		}
	}

	private void OnPlayerLeft(RigContainer rig)
	{
		_playersInZone.Remove(rig);
		if (isActiveAndEnabled && rig == _broadcastingRig)
		{
			StopBroadcast();
			BroadcastNextPlayer();
		}
	}

	private void OnJoinedRoom()
	{
		if (isActiveAndEnabled)
		{
			if (_broadcastingRig != null && _broadcastingIsLocal)
			{
				StopBroadcast();
			}
			if (_broadcastingRig == null)
			{
				BroadcastNextPlayer();
			}
		}
	}

	private static bool IsLocalRig(RigContainer rig)
	{
		if (rig.Rig != null)
		{
			return rig.Rig.isOfflineVRRig;
		}
		return false;
	}

	private void BroadcastNextPlayer()
	{
		_playersInZone.RemoveAll((RigContainer rig) => rig == null);
		if (_network == null)
		{
			return;
		}
		RigContainer rigContainer = null;
		for (int num = 0; num < _playersInZone.Count; num++)
		{
			if (IsLocalRig(_playersInZone[num]) || _playersInZone[num].Creator != null)
			{
				rigContainer = _playersInZone[num];
				break;
			}
		}
		if (!(rigContainer == null))
		{
			bool flag = IsLocalRig(rigContainer);
			_broadcastingRig = rigContainer;
			_broadcastingActorNumber = ((rigContainer.Creator != null) ? rigContainer.Creator.ActorNumber : (-1));
			_broadcastingIsLocal = flag;
			_network.BroadcastLoudSpeakerNetwork(_broadcastingActorNumber, flag);
		}
	}

	private void StopBroadcast()
	{
		if (!(_broadcastingRig == null))
		{
			if (_network != null)
			{
				_network.StopBroadcastLoudSpeakerNetwork(_broadcastingActorNumber, _broadcastingIsLocal);
			}
			_broadcastingRig = null;
			_broadcastingActorNumber = -1;
			_broadcastingIsLocal = false;
		}
	}
}
