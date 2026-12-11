using UnityEngine;
using UnityEngine.Playables;

public class TimelineResetter : MonoBehaviour
{
	private PlayableDirector director;

	private void Awake()
	{
		director = GetComponent<PlayableDirector>();
	}

	public void ResetToZeroAndPause()
	{
		director.Stop();
		director.time = 0.0;
		director.Evaluate();
	}
}
