using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[RequireComponent(typeof(PlayableDirector))]
public class ScannerController : MonoBehaviour
{
	[Header("Timelines")]
	[SerializeField]
	private TimelineAsset scanStartTimeline;

	[SerializeField]
	private TimelineAsset scanSuccessTimeline;

	[SerializeField]
	private TimelineAsset scanErrorTimeline;

	[Header("Debug")]
	[SerializeField]
	private bool enableDebugLogs = true;

	private PlayableDirector _director;

	private void Awake()
	{
		_director = GetComponent<PlayableDirector>();
		_director.extrapolationMode = DirectorWrapMode.Hold;
	}

	public void PlayStartTimeline()
	{
		PlayTimeline(scanStartTimeline);
	}

	public void PlaySuccessTimeline()
	{
		PlayTimeline(scanSuccessTimeline);
	}

	public void PlayErrorTimeline()
	{
		PlayTimeline(scanErrorTimeline);
	}

	public void PlayTimeline(TimelineAsset asset)
	{
		if (asset == null)
		{
			Debug.LogWarning("[Scanner] PlayTimeline() was given a null TimelineAsset!", this);
			return;
		}
		if (enableDebugLogs)
		{
			Debug.Log("[Scanner] Playing timeline: '" + asset.name + "'", this);
		}
		_director.extrapolationMode = DirectorWrapMode.Hold;
		_director.playableAsset = asset;
		_director.time = 0.0;
		_director.Play();
	}

	public void ScannerReset()
	{
		if (enableDebugLogs)
		{
			Debug.Log("[Scanner] ScannerReset() called.", this);
		}
		_director.Stop();
		if (scanStartTimeline != null)
		{
			_director.playableAsset = scanStartTimeline;
			_director.time = 0.0;
			_director.Evaluate();
		}
		else
		{
			Debug.LogWarning("[Scanner] No Scan Start Timeline assigned for ScannerReset()!", this);
		}
	}
}
