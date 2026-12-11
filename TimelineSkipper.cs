using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public class TimelineSkipper : MonoBehaviour
{
	public PlayableDirector director;

	public void SkipAhead(float secondsToSkip)
	{
		if (!(director == null))
		{
			double num = director.time + (double)secondsToSkip;
			if (num >= director.duration)
			{
				num = director.duration;
			}
			director.time = num;
			director.Evaluate();
		}
	}

	public void SkipToEnd()
	{
		if (!(director == null))
		{
			director.time = director.duration - 0.05;
			director.Evaluate();
		}
	}

	public void SkipToNextMarker()
	{
		if (director == null)
		{
			return;
		}
		TimelineAsset timelineAsset = director.playableAsset as TimelineAsset;
		if (timelineAsset == null || timelineAsset.markerTrack == null)
		{
			return;
		}
		IOrderedEnumerable<IMarker> orderedEnumerable = from m in timelineAsset.markerTrack.GetMarkers()
			orderby m.time
			select m;
		double num = director.time + 0.05;
		foreach (IMarker item in orderedEnumerable)
		{
			if (item.time > num)
			{
				director.time = item.time;
				director.Evaluate();
				break;
			}
		}
	}

	public void SkipToPreviousMarker()
	{
		if (director == null)
		{
			return;
		}
		TimelineAsset timelineAsset = director.playableAsset as TimelineAsset;
		if (timelineAsset == null || timelineAsset.markerTrack == null)
		{
			return;
		}
		IOrderedEnumerable<IMarker> orderedEnumerable = from m in timelineAsset.markerTrack.GetMarkers()
			orderby m.time descending
			select m;
		double num = director.time - 0.5;
		foreach (IMarker item in orderedEnumerable)
		{
			if (item.time < num)
			{
				director.time = item.time;
				director.Evaluate();
				return;
			}
		}
		director.time = 0.0;
		director.Evaluate();
	}

	public void SkipToMarkerByName(string markerName)
	{
		if (director == null)
		{
			return;
		}
		TimelineAsset timelineAsset = director.playableAsset as TimelineAsset;
		if (timelineAsset == null || timelineAsset.markerTrack == null)
		{
			return;
		}
		foreach (IMarker marker in timelineAsset.markerTrack.GetMarkers())
		{
			if (marker is Object obj && obj.name == markerName)
			{
				director.time = marker.time;
				director.Evaluate();
				return;
			}
		}
		Debug.LogWarning("Marker '" + markerName + "' not found on the Timeline.");
	}
}
