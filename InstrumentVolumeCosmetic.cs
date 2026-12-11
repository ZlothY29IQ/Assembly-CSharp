using System.Collections.Generic;
using GorillaNetworking;
using UnityEngine;

[DisallowMultipleComponent]
public class InstrumentVolumeCosmetic : MonoBehaviour
{
	private const float VolumeTolerance = 0.0001f;

	private readonly List<AudioSource> sources = new List<AudioSource>();

	private readonly List<float> baseVolumes = new List<float>();

	private readonly List<float> appliedVolumes = new List<float>();

	private TransferrableObject transferrable;

	private VRRig rig;

	private bool scaling;

	private void Awake()
	{
		transferrable = GetComponentInParent<TransferrableObject>(includeInactive: true);
	}

	private void OnEnable()
	{
		rig = null;
		scaling = false;
	}

	private void CollectSources()
	{
		sources.Clear();
		baseVolumes.Clear();
		appliedVolumes.Clear();
		GetComponentsInChildren(includeInactive: true, sources);
		foreach (AudioSource source in sources)
		{
			baseVolumes.Add(source.volume);
			appliedVolumes.Add(source.volume);
		}
	}

	private void OnDisable()
	{
		RestoreVolumes();
		scaling = false;
	}

	private void LateUpdate()
	{
		if (rig == null)
		{
			rig = ((transferrable != null && transferrable.ownerRig != null) ? transferrable.ownerRig : GetComponentInParent<VRRig>());
			if (rig == null)
			{
				return;
			}
			scaling = IsOtherPlayersRig(rig);
			if (scaling)
			{
				CollectSources();
			}
		}
		if (!scaling)
		{
			return;
		}
		float instrumentVolumeScale = GorillaComputer.InstrumentVolumeScale;
		for (int i = 0; i < sources.Count; i++)
		{
			AudioSource audioSource = sources[i];
			if (!(audioSource == null))
			{
				if (Mathf.Abs(audioSource.volume - appliedVolumes[i]) > 0.0001f)
				{
					baseVolumes[i] = audioSource.volume;
				}
				float volume = baseVolumes[i] * instrumentVolumeScale;
				audioSource.volume = volume;
				appliedVolumes[i] = audioSource.volume;
			}
		}
	}

	private void RestoreVolumes()
	{
		if (!scaling)
		{
			return;
		}
		for (int i = 0; i < sources.Count; i++)
		{
			AudioSource audioSource = sources[i];
			if (audioSource != null && Mathf.Abs(audioSource.volume - appliedVolumes[i]) <= 0.0001f)
			{
				audioSource.volume = baseVolumes[i];
			}
		}
	}

	private static bool IsOtherPlayersRig(VRRig vrRig)
	{
		if (vrRig.isOfflineVRRig)
		{
			return false;
		}
		if (!(vrRig.netView == null))
		{
			return !vrRig.netView.IsMine;
		}
		return true;
	}
}
