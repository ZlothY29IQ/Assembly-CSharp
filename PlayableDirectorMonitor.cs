using UnityEngine;
using UnityEngine.Playables;

[RequireComponent(typeof(PlayableDirector))]
[AddComponentMenu("Gorilla Tag/Playable Director Monitor")]
public class PlayableDirectorMonitor : MonoBehaviour
{
	[Tooltip("When enabled, fire OnPlayStart or OnPlayStop to match the director's current state")]
	[SerializeField]
	private bool syncOnEnable = true;

	[Tooltip("Fires when the director starts playing")]
	public XSceneEvent OnPlayStart = new XSceneEvent();

	[Tooltip("Fires when the director stops or pauses, or this is disabled while it's playing")]
	public XSceneEvent OnPlayStop = new XSceneEvent();

	private static bool s_quitting;

	private PlayableDirector _director;

	private bool _hasState;

	private bool _isPlaying;

	public bool IsPlaying => _isPlaying;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void InitQuitting()
	{
		s_quitting = false;
		Application.quitting -= OnQuitting;
		Application.quitting += OnQuitting;
	}

	private static void OnQuitting()
	{
		s_quitting = true;
	}

	private void Awake()
	{
		_director = GetComponent<PlayableDirector>();
	}

	private void OnEnable()
	{
		_director.played += OnPlayed;
		_director.paused += OnStoppedOrPaused;
		_director.stopped += OnStoppedOrPaused;
		_hasState = false;
		if (syncOnEnable)
		{
			SetPlaying(_director.state == PlayState.Playing);
			return;
		}
		_isPlaying = _director.state == PlayState.Playing;
		_hasState = true;
	}

	private void OnDisable()
	{
		if ((bool)_director)
		{
			_director.played -= OnPlayed;
			_director.paused -= OnStoppedOrPaused;
			_director.stopped -= OnStoppedOrPaused;
		}
		if (_isPlaying && !s_quitting)
		{
			SetPlaying(playing: false);
		}
	}

	private void OnPlayed(PlayableDirector director)
	{
		SetPlaying(playing: true);
	}

	private void OnStoppedOrPaused(PlayableDirector director)
	{
		SetPlaying(playing: false);
	}

	private void SetPlaying(bool playing)
	{
		if (!_hasState || playing != _isPlaying)
		{
			_hasState = true;
			_isPlaying = playing;
			if (playing)
			{
				OnPlayStart.Invoke(this);
			}
			else
			{
				OnPlayStop.Invoke(this);
			}
		}
	}
}
