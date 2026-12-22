using Photon.Voice;
using UnityEngine;

namespace GorillaTag.Audio;

public class GTExternalAudioOut : AudioOutDelayControl<float>
{
	private readonly AudioSource _source;

	private AudioClip _clip;

	private bool SourceHasOwnClip
	{
		get
		{
			if (_source != null && _clip != null)
			{
				return _source.clip == _clip;
			}
			return false;
		}
	}

	public override int OutPos
	{
		get
		{
			if (!SourceHasOwnClip)
			{
				return 0;
			}
			return _source.timeSamples;
		}
	}

	public GTExternalAudioOut(AudioSource audioSource, PlayDelayConfig playDelayConfig, Photon.Voice.ILogger logger, string logPrefix, bool debugInfo)
		: base(true, playDelayConfig, logger, "[PV] [Unity] GTExternalAudioOut" + ((logPrefix == "") ? "" : (" " + logPrefix)), debugInfo)
	{
		_source = audioSource;
	}

	public override void OutCreate(int frequency, int channels, int bufferSamples)
	{
		if (!(_source == null))
		{
			_source.loop = true;
			_clip = AudioClip.Create("GTExternalAudioOut", bufferSamples, channels, frequency, stream: false);
			_source.clip = _clip;
		}
	}

	public override void OutStart()
	{
		if (SourceHasOwnClip)
		{
			_source.Play();
		}
	}

	public override void OutWrite(float[] data, int offsetSamples)
	{
		if (_clip != null)
		{
			_clip.SetData(data, offsetSamples);
		}
	}

	public override void Stop()
	{
		base.Stop();
		if (SourceHasOwnClip)
		{
			_source.Stop();
			_source.clip = null;
		}
		if (_clip != null)
		{
			Object.Destroy(_clip);
			_clip = null;
		}
	}

	public override void ToggleAudioSource(bool toggle)
	{
		if (!(_source == null))
		{
			if (toggle)
			{
				_source.clip = _clip;
				_source.Play();
			}
			else if (SourceHasOwnClip || _source.clip == null)
			{
				_source.Stop();
				_source.clip = null;
			}
		}
	}
}
