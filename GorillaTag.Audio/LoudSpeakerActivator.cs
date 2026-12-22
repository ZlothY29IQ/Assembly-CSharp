using System.Collections.Generic;
using UnityEngine;

namespace GorillaTag.Audio;

public class LoudSpeakerActivator : MonoBehaviour
{
	public float PitchAdjustment = 1f;

	public float VolumeAdjustment = 2.5f;

	public bool IsBroadcasting;

	[SerializeField]
	private LoudSpeakerNetwork _network;

	[SerializeField]
	private GTRecorder _recorder;

	private bool _isNonLocalBroadcasting;

	private VRRig _nonLocalBroadcastRig;

	[OnEnterPlay_Clear]
	private static readonly List<LoudSpeakerActivator> s_activeLocalBroadcasts = new List<LoudSpeakerActivator>();

	private void OnDisable()
	{
		StopLocalBroadcast();
	}

	private bool IsParentedToLocalRig()
	{
		if (VRRigCache.Instance == null || VRRigCache.Instance.localRig == null)
		{
			return false;
		}
		Transform parent = transform.parent;
		while (parent != null)
		{
			if (parent == VRRigCache.Instance.localRig.transform)
			{
				return true;
			}
			parent = parent.parent;
		}
		return false;
	}

	public void SetRecorder(GTRecorder recorder)
	{
		_recorder = recorder;
	}

	private bool TryGetRecorder()
	{
		if (_recorder == null && NetworkSystem.Instance != null && NetworkSystem.Instance.LocalRecorder != null)
		{
			SetRecorder((GTRecorder)NetworkSystem.Instance.LocalRecorder);
		}
		return _recorder != null;
	}

	private void ApplyRecorderAdjustments()
	{
		if (!(_recorder == null))
		{
			s_activeLocalBroadcasts.RemoveAll((LoudSpeakerActivator activator) => activator == null);
			if (s_activeLocalBroadcasts.Count > 0)
			{
				LoudSpeakerActivator loudSpeakerActivator = s_activeLocalBroadcasts[s_activeLocalBroadcasts.Count - 1];
				_recorder.AllowPitchAdjustment = true;
				_recorder.PitchAdjustment = loudSpeakerActivator.PitchAdjustment;
				_recorder.AllowVolumeAdjustment = true;
				_recorder.VolumeAdjustment = loudSpeakerActivator.VolumeAdjustment;
			}
			else
			{
				_recorder.AllowPitchAdjustment = false;
				_recorder.PitchAdjustment = 1f;
				_recorder.AllowVolumeAdjustment = false;
				_recorder.VolumeAdjustment = 1f;
			}
		}
	}

	public void StartLocalBroadcast()
	{
		if (!IsParentedToLocalRig())
		{
			if (!_isNonLocalBroadcasting)
			{
				VRRig componentInParent = GetComponentInParent<VRRig>();
				if (_network != null && componentInParent != null)
				{
					_network.StartBroadcastSpeakerOutput(componentInParent);
					_isNonLocalBroadcasting = true;
					_nonLocalBroadcastRig = componentInParent;
				}
			}
		}
		else if (!IsBroadcasting && TryGetRecorder() && _network != null)
		{
			IsBroadcasting = true;
			s_activeLocalBroadcasts.Add(this);
			ApplyRecorderAdjustments();
			_network.StartBroadcastSpeakerOutput(VRRigCache.Instance.localRig.Rig);
		}
	}

	public void StopLocalBroadcast()
	{
		if (_isNonLocalBroadcasting)
		{
			_isNonLocalBroadcasting = false;
			if (_network != null && _nonLocalBroadcastRig != null)
			{
				_network.StopBroadcastSpeakerOutput(_nonLocalBroadcastRig);
			}
			_nonLocalBroadcastRig = null;
		}
		else if (IsBroadcasting)
		{
			IsBroadcasting = false;
			s_activeLocalBroadcasts.Remove(this);
			if (TryGetRecorder())
			{
				ApplyRecorderAdjustments();
			}
			if (_network != null && VRRigCache.Instance != null && VRRigCache.Instance.localRig != null)
			{
				_network.StopBroadcastSpeakerOutput(VRRigCache.Instance.localRig.Rig);
			}
		}
	}
}
