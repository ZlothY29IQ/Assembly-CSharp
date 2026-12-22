using System;
using System.Collections.Generic;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;
using UnityEngine.Serialization;

namespace GorillaTag.Audio;

public class GTSpeaker : Speaker
{
	[FormerlySerializedAs("UseExternalAudioSources")]
	public bool BroadcastExternal;

	[SerializeField]
	private AudioSource[] _externalAudioSources;

	private List<IAudioOut<float>> _externalAudioOutputs;

	private int _frequency;

	private int _channels;

	private int _frameSamplesPerChannel;

	[OnEnterPlay_Clear]
	private static readonly Dictionary<AudioSource, GTSpeaker> s_sourceOwners = new Dictionary<AudioSource, GTSpeaker>();

	private static readonly List<AudioSource> s_staleSourceBuffer = new List<AudioSource>();

	private bool _initializedExternalAudioSources;

	private bool _audioOutputStarted;

	public void Start()
	{
		LoudSpeakerNetwork componentInChildren = transform.root.GetComponentInChildren<LoudSpeakerNetwork>();
		if (componentInChildren != null)
		{
			AddExternalAudioSources(componentInChildren.SpeakerSources);
		}
	}

	public void AddExternalAudioSources(AudioSource[] audioSources)
	{
		if (!_initializedExternalAudioSources)
		{
			_externalAudioSources = audioSources;
			InitializeExternalAudioSources();
			if (_audioOutputStarted)
			{
				ExternalAudioOutputStart(_frequency, _channels, _frameSamplesPerChannel);
			}
		}
	}

	public void SetExternalAudioSources(AudioSource[] audioSources)
	{
		if (audioSources != null && audioSources.Length != 0 && (!_initializedExternalAudioSources || _externalAudioSources != audioSources))
		{
			StopExternalOutputs();
			_initializedExternalAudioSources = false;
			AddExternalAudioSources(audioSources);
		}
	}

	public bool IsUsingExternalSources(AudioSource[] audioSources)
	{
		if (_initializedExternalAudioSources && audioSources != null)
		{
			return _externalAudioSources == audioSources;
		}
		return false;
	}

	protected override void Initialize()
	{
		if (IsInitialized)
		{
			if (Logger.IsWarningEnabled)
			{
				Logger.LogWarning("Already initialized.");
			}
		}
		else
		{
			base.Initialize();
		}
	}

	private void InitializeExternalAudioSources()
	{
		_initializedExternalAudioSources = true;
		List<IAudioOut<float>> list = new List<IAudioOut<float>>();
		AudioOutDelayControl.PlayDelayConfig pdc = new AudioOutDelayControl.PlayDelayConfig
		{
			Low = playbackDelaySettings.MinDelaySoft,
			High = playbackDelaySettings.MaxDelaySoft,
			Max = playbackDelaySettings.MaxDelayHard
		};
		AudioSource[] externalAudioSources = _externalAudioSources;
		foreach (AudioSource source in externalAudioSources)
		{
			list.Add(GetAudioOutFactoryFromSource(source, pdc)());
		}
		_externalAudioOutputs = list;
	}

	private Func<IAudioOut<float>> GetAudioOutFactoryFromSource(AudioSource source, AudioOutDelayControl.PlayDelayConfig pdc)
	{
		return () => new GTExternalAudioOut(source, pdc, Logger, string.Empty, Logger.IsDebugEnabled);
	}

	protected override void OnAudioFrame(FrameOut<float> frame)
	{
		base.OnAudioFrame(frame);
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		if (!BroadcastExternal || externalAudioOutputs == null)
		{
			return;
		}
		foreach (IAudioOut<float> item in externalAudioOutputs)
		{
			item.Push(frame.Buf);
			if (frame.EndOfStream)
			{
				item.Flush();
			}
		}
	}

	protected override void AudioOutputStart(int frequency, int channels, int frameSamplesPerChannel)
	{
		_audioOutputStarted = true;
		_frequency = frequency;
		_channels = channels;
		_frameSamplesPerChannel = frameSamplesPerChannel;
		base.AudioOutputStart(frequency, channels, frameSamplesPerChannel);
		ExternalAudioOutputStart(frequency, channels, frameSamplesPerChannel);
	}

	private void ExternalAudioOutputStart(int frequency, int channels, int frameSamplesPerChannel)
	{
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		AudioSource[] externalAudioSources = _externalAudioSources;
		if (externalAudioOutputs == null)
		{
			return;
		}
		for (int i = 0; i < externalAudioOutputs.Count; i++)
		{
			IAudioOut<float> audioOut = externalAudioOutputs[i];
			if (!audioOut.IsPlaying)
			{
				audioOut.Start(frequency, channels, frameSamplesPerChannel);
				AudioSource externalSource = GetExternalSource(externalAudioSources, i);
				GTSpeaker owner;
				if (BroadcastExternal)
				{
					ToggleOutput(audioOut, externalSource, toggle: true);
				}
				else if (TryGetOtherOwner(externalSource, out owner))
				{
					owner.ReclaimSource(externalSource);
				}
				else
				{
					ToggleOutput(audioOut, externalSource, toggle: false);
				}
			}
		}
	}

	protected override void AudioOutputStop()
	{
		_audioOutputStarted = false;
		StopExternalOutputs();
		base.AudioOutputStop();
	}

	private void StopExternalOutputs()
	{
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		AudioSource[] externalAudioSources = _externalAudioSources;
		if (externalAudioOutputs == null)
		{
			return;
		}
		for (int i = 0; i < externalAudioOutputs.Count; i++)
		{
			if (externalAudioOutputs[i].IsPlaying)
			{
				externalAudioOutputs[i].Stop();
			}
			ReleaseOwnership(GetExternalSource(externalAudioSources, i));
		}
	}

	protected override void AudioOutputService()
	{
		base.AudioOutputService();
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		if (externalAudioOutputs == null)
		{
			return;
		}
		foreach (IAudioOut<float> item in externalAudioOutputs)
		{
			item.Service();
		}
	}

	public void ToggleAudioSource(bool toggle)
	{
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		AudioSource[] externalAudioSources = _externalAudioSources;
		if (externalAudioOutputs != null)
		{
			for (int i = 0; i < externalAudioOutputs.Count; i++)
			{
				ToggleOutput(externalAudioOutputs[i], GetExternalSource(externalAudioSources, i), toggle);
			}
		}
	}

	private static AudioSource GetExternalSource(AudioSource[] externalAudioSources, int index)
	{
		if (externalAudioSources == null || index >= externalAudioSources.Length)
		{
			return null;
		}
		return externalAudioSources[index];
	}

	private void ToggleOutput(IAudioOut<float> externalAudioOutput, AudioSource source, bool toggle)
	{
		externalAudioOutput.ToggleAudioSource(toggle);
		if (toggle)
		{
			if (source != null)
			{
				if (!s_sourceOwners.ContainsKey(source))
				{
					PruneDestroyedOwnerEntries();
				}
				s_sourceOwners[source] = this;
			}
		}
		else
		{
			ReleaseOwnership(source);
		}
	}

	private static void PruneDestroyedOwnerEntries()
	{
		s_staleSourceBuffer.Clear();
		foreach (KeyValuePair<AudioSource, GTSpeaker> s_sourceOwner in s_sourceOwners)
		{
			if (s_sourceOwner.Key == null || s_sourceOwner.Value == null)
			{
				s_staleSourceBuffer.Add(s_sourceOwner.Key);
			}
		}
		foreach (AudioSource item in s_staleSourceBuffer)
		{
			s_sourceOwners.Remove(item);
		}
		s_staleSourceBuffer.Clear();
	}

	private bool TryGetOtherOwner(AudioSource source, out GTSpeaker owner)
	{
		owner = null;
		if (source == null || !s_sourceOwners.TryGetValue(source, out owner))
		{
			return false;
		}
		if (owner == null)
		{
			s_sourceOwners.Remove(source);
			return false;
		}
		return owner != this;
	}

	private void ReleaseOwnership(AudioSource source)
	{
		if (source != null && s_sourceOwners.TryGetValue(source, out var value) && (value == this || value == null))
		{
			s_sourceOwners.Remove(source);
		}
	}

	private void ReclaimSource(AudioSource source)
	{
		List<IAudioOut<float>> externalAudioOutputs = _externalAudioOutputs;
		AudioSource[] externalAudioSources = _externalAudioSources;
		if (externalAudioOutputs == null || externalAudioSources == null)
		{
			return;
		}
		for (int i = 0; i < externalAudioOutputs.Count && i < externalAudioSources.Length; i++)
		{
			if ((object)externalAudioSources[i] == source)
			{
				externalAudioOutputs[i].ToggleAudioSource(toggle: true);
				break;
			}
		}
	}
}
