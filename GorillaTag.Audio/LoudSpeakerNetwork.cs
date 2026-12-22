using System.Collections;
using System.Collections.Generic;
using Photon.Voice.Unity;
using UnityEngine;

namespace GorillaTag.Audio;

public class LoudSpeakerNetwork : MonoBehaviour
{
	[SerializeField]
	private AudioSource[] _speakerSources;

	[SerializeField]
	private List<Speaker> _currentSpeakers;

	[SerializeField]
	private int _currentSpeakerActor = -1;

	private GTSpeaker _broadcastingSpeaker;

	public bool ReparentLocalSpeaker = true;

	private RigContainer _rigContainer;

	private GTRecorder _localRecorder;

	private bool _localEchoActive;

	[OnEnterPlay_Set(false)]
	private static bool s_localEchoSuppressed;

	[OnEnterPlay_Clear]
	private static readonly HashSet<LoudSpeakerNetwork> s_networksWithLocalEcho = new HashSet<LoudSpeakerNetwork>();

	public AudioSource[] SpeakerSources => _speakerSources;

	public static void SetLocalEchoSuppressed(bool suppressed)
	{
		if (s_localEchoSuppressed == suppressed)
		{
			return;
		}
		s_localEchoSuppressed = suppressed;
		foreach (LoudSpeakerNetwork item in s_networksWithLocalEcho)
		{
			if (item != null)
			{
				item.ApplyLocalEchoMode();
			}
		}
	}

	private void SetLocalEchoActive(bool active)
	{
		_localEchoActive = active;
		if (active)
		{
			s_networksWithLocalEcho.Add(this);
		}
		else
		{
			s_networksWithLocalEcho.Remove(this);
		}
	}

	private void ApplyLocalEchoMode()
	{
		if (_localRecorder != null)
		{
			_localRecorder.DebugEchoMode = s_networksWithLocalEcho.Count > 0 && !s_localEchoSuppressed;
		}
	}

	private bool TryGetLocalSpeakerTransform(out RigContainer rigContainer, out Transform speakerTransform)
	{
		speakerTransform = null;
		if (!GetParentRigContainer(out rigContainer) && VRRigCache.Instance != null)
		{
			rigContainer = VRRigCache.Instance.localRig;
		}
		if (rigContainer == null || rigContainer.Voice == null || rigContainer.Voice.SpeakerInUse == null)
		{
			return false;
		}
		speakerTransform = rigContainer.Voice.SpeakerInUse.transform;
		return true;
	}

	private GTSpeaker ResolveBroadcastSpeaker(int actorNumber, out RigContainer playerRig)
	{
		_currentSpeakers.RemoveAll((Speaker speaker) => speaker == null);
		if (VRRigCache.Instance.TryGetVrrig(NetworkSystem.Instance.GetPlayer(actorNumber), out playerRig) && playerRig.Voice != null && playerRig.Voice.SpeakerInUse is GTSpeaker gTSpeaker && gTSpeaker != null)
		{
			return gTSpeaker;
		}
		for (int num = _currentSpeakers.Count - 1; num >= 0; num--)
		{
			if (_currentSpeakers[num] is GTSpeaker result)
			{
				return result;
			}
		}
		return null;
	}

	private static void ReparentSpeaker(RigContainer rigContainer, Transform newParent)
	{
		if (!(rigContainer == null) && !(rigContainer.Voice == null) && !(rigContainer.Voice.SpeakerInUse == null) && !(newParent == null))
		{
			Transform transform = rigContainer.Voice.SpeakerInUse.transform;
			transform.SetParent(newParent, worldPositionStays: false);
			transform.localPosition = Vector3.zero;
		}
	}

	private void Awake()
	{
		if (_speakerSources == null || _speakerSources.Length == 0)
		{
			_speakerSources = transform.GetComponentsInChildren<AudioSource>();
		}
		_currentSpeakers = new List<Speaker>();
	}

	private void Start()
	{
		if (GetParentRigContainer(out var rigContainer) && rigContainer.Voice != null)
		{
			GTSpeaker gTSpeaker = rigContainer.Voice.SpeakerInUse as GTSpeaker;
			if (gTSpeaker != null)
			{
				gTSpeaker.AddExternalAudioSources(_speakerSources);
			}
		}
	}

	private bool GetParentRigContainer(out RigContainer rigContainer)
	{
		if (_rigContainer == null)
		{
			_rigContainer = transform.GetComponentInParent<RigContainer>();
		}
		rigContainer = _rigContainer;
		return rigContainer != null;
	}

	private void OnEnable()
	{
		if (GetParentRigContainer(out var rigContainer))
		{
			rigContainer.AddLoudSpeakerNetwork(this);
		}
	}

	private void OnDisable()
	{
		if (GetParentRigContainer(out var rigContainer))
		{
			rigContainer.RemoveLoudSpeakerNetwork(this);
		}
		ResetBroadcastState();
		_currentSpeakers.Clear();
	}

	private void ResetBroadcastState()
	{
		if (GetParentRigContainer(out var rigContainer))
		{
			RestoreSpeakerIfUnderThis(rigContainer);
		}
		else
		{
			if (_localEchoActive && VRRigCache.Instance != null)
			{
				RestoreSpeakerIfUnderThis(VRRigCache.Instance.localRig);
			}
			if (_currentSpeakerActor != -1 && VRRigCache.Instance != null && VRRigCache.Instance.TryGetVrrig(NetworkSystem.Instance.GetPlayer(_currentSpeakerActor), out var playerRig))
			{
				RestoreSpeakerIfUnderThis(playerRig);
			}
		}
		if (_localEchoActive)
		{
			SetLocalEchoActive(active: false);
			ApplyLocalEchoMode();
		}
		if (_currentSpeakerActor != -1)
		{
			TurnOffBroadcastingSpeaker();
			_currentSpeakerActor = -1;
		}
	}

	private void TurnOffBroadcastingSpeaker()
	{
		if (_broadcastingSpeaker != null && _broadcastingSpeaker.IsUsingExternalSources(_speakerSources))
		{
			_broadcastingSpeaker.ToggleAudioSource(toggle: false);
			_broadcastingSpeaker.BroadcastExternal = false;
		}
		_broadcastingSpeaker = null;
	}

	private void RestoreSpeakerIfUnderThis(RigContainer rigContainer)
	{
		if (rigContainer != null && rigContainer.isActiveAndEnabled && rigContainer.Voice != null && rigContainer.Voice.SpeakerInUse != null && rigContainer.Voice.SpeakerInUse.transform.IsChildOf(transform))
		{
			rigContainer.StartCoroutine(RestoreSpeakerParentNextFrame(rigContainer, transform));
		}
	}

	private static IEnumerator RestoreSpeakerParentNextFrame(RigContainer rigContainer, Transform loudSpeaker)
	{
		yield return null;
		if (!(rigContainer == null) && !(rigContainer.Voice == null) && !(rigContainer.Voice.SpeakerInUse == null) && (!(loudSpeaker != null) || !loudSpeaker.gameObject.activeInHierarchy))
		{
			Transform transform = rigContainer.Voice.SpeakerInUse.transform;
			if (!(loudSpeaker == null) && transform.IsChildOf(loudSpeaker))
			{
				transform.SetParent(rigContainer.SpeakerHead, worldPositionStays: false);
				transform.localPosition = Vector3.zero;
			}
		}
	}

	public void AddSpeaker(Speaker speaker)
	{
		if (!_currentSpeakers.Contains(speaker))
		{
			_currentSpeakers.Add(speaker);
		}
	}

	public void RemoveSpeaker(Speaker speaker)
	{
		_currentSpeakers.Remove(speaker);
	}

	public void StartBroadcastSpeakerOutput(VRRig player)
	{
		if (!(player == null) && player.Creator != null)
		{
			GorillaTagger.Instance.rigSerializer.BroadcastLoudSpeakerNetwork(toggleBroadcast: true, player.Creator.ActorNumber, this);
		}
	}

	public void BroadcastLoudSpeakerNetwork(int actorNumber, bool isLocal = false)
	{
		if (isLocal)
		{
			if (_localRecorder == null)
			{
				_localRecorder = (GTRecorder)NetworkSystem.Instance.LocalRecorder;
			}
			if (_localRecorder != null)
			{
				SetLocalEchoActive(active: true);
				ApplyLocalEchoMode();
				if (ReparentLocalSpeaker && TryGetLocalSpeakerTransform(out var rigContainer, out var _))
				{
					ReparentSpeaker(rigContainer, transform);
				}
			}
			return;
		}
		if (_currentSpeakerActor != -1 && _currentSpeakerActor != actorNumber)
		{
			StopBroadcastLoudSpeakerNetwork(_currentSpeakerActor);
		}
		GTSpeaker gTSpeaker = ResolveBroadcastSpeaker(actorNumber, out var playerRig);
		if (!(gTSpeaker == null))
		{
			if (_broadcastingSpeaker != null && _broadcastingSpeaker != gTSpeaker)
			{
				TurnOffBroadcastingSpeaker();
			}
			gTSpeaker.SetExternalAudioSources(_speakerSources);
			gTSpeaker.ToggleAudioSource(toggle: true);
			gTSpeaker.BroadcastExternal = true;
			_broadcastingSpeaker = gTSpeaker;
			ReparentSpeaker(playerRig, transform);
			_currentSpeakerActor = actorNumber;
		}
	}

	public void StopBroadcastSpeakerOutput(VRRig player)
	{
		if (!(player == null) && player.Creator != null)
		{
			GorillaTagger.Instance.rigSerializer.BroadcastLoudSpeakerNetwork(toggleBroadcast: false, player.Creator.ActorNumber, this);
		}
	}

	public void StopBroadcastLoudSpeakerNetwork(int actorNumber, bool isLocal = false)
	{
		if (isLocal)
		{
			if (_localRecorder == null)
			{
				_localRecorder = (GTRecorder)NetworkSystem.Instance.LocalRecorder;
			}
			if (_localRecorder != null)
			{
				SetLocalEchoActive(active: false);
				ApplyLocalEchoMode();
				if (ReparentLocalSpeaker && TryGetLocalSpeakerTransform(out var rigContainer, out var speakerTransform) && speakerTransform.IsChildOf(transform))
				{
					ReparentSpeaker(rigContainer, rigContainer.SpeakerHead);
				}
			}
		}
		else if (actorNumber == _currentSpeakerActor)
		{
			TurnOffBroadcastingSpeaker();
			if (VRRigCache.Instance.TryGetVrrig(NetworkSystem.Instance.GetPlayer(actorNumber), out var playerRig) && playerRig.Voice != null && playerRig.Voice.SpeakerInUse != null && playerRig.Voice.SpeakerInUse.transform.IsChildOf(transform))
			{
				ReparentSpeaker(playerRig, playerRig.SpeakerHead);
			}
			_currentSpeakerActor = -1;
		}
	}
}
