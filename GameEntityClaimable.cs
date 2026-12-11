using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(GameEntity))]
[AddComponentMenu("GorillaTag/Game Entity/Game Entity Claimable")]
public class GameEntityClaimable : MonoBehaviour, IGameEntityComponent
{
	private const float k_restoreDelay = 2f;

	[SerializeField]
	private GameEntity entity;

	[Tooltip("Invoked on the claiming player's client only.")]
	[SerializeField]
	private UnityEvent onClaimedLocally;

	private Renderer[] _renderers;

	private Collider[] _colliders;

	private bool[] _rendererWasEnabled;

	private bool[] _colliderWasEnabled;

	private bool _isHidden;

	private Coroutine _restoreRoutine;

	private void Reset()
	{
		entity = GetComponent<GameEntity>();
	}

	private void Awake()
	{
		if (entity == null)
		{
			entity = GetComponent<GameEntity>();
		}
		_renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
		_colliders = GetComponentsInChildren<Collider>(includeInactive: true);
		_rendererWasEnabled = new bool[_renderers.Length];
		_colliderWasEnabled = new bool[_colliders.Length];
	}

	public void Claim()
	{
		if (!_isHidden && !(entity == null) && !(entity.manager == null))
		{
			SetHidden(hidden: true);
			entity.manager.RequestClaimEntity(entity.id);
			onClaimedLocally?.Invoke();
			_restoreRoutine = StartCoroutine(RestoreIfNotDestroyed());
		}
	}

	private IEnumerator RestoreIfNotDestroyed()
	{
		yield return new WaitForSeconds(2f);
		_restoreRoutine = null;
		SetHidden(hidden: false);
	}

	private void SetHidden(bool hidden)
	{
		if (_isHidden == hidden)
		{
			return;
		}
		_isHidden = hidden;
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (!(_renderers[i] == null))
			{
				if (hidden)
				{
					_rendererWasEnabled[i] = _renderers[i].enabled;
					_renderers[i].enabled = false;
				}
				else
				{
					_renderers[i].enabled = _rendererWasEnabled[i];
				}
			}
		}
		for (int j = 0; j < _colliders.Length; j++)
		{
			if (!(_colliders[j] == null))
			{
				if (hidden)
				{
					_colliderWasEnabled[j] = _colliders[j].enabled;
					_colliders[j].enabled = false;
				}
				else
				{
					_colliders[j].enabled = _colliderWasEnabled[j];
				}
			}
		}
	}

	private void ResetClaim()
	{
		if (_restoreRoutine != null)
		{
			StopCoroutine(_restoreRoutine);
			_restoreRoutine = null;
		}
		SetHidden(hidden: false);
	}

	public void OnEntityInit()
	{
		ResetClaim();
	}

	public void OnEntityDestroy()
	{
		ResetClaim();
	}

	public void OnEntityStateChange(long prevState, long newState)
	{
	}
}
