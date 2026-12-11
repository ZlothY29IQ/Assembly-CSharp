using UnityEngine;
using UnityEngine.Events;

[AddComponentMenu("GorillaTag/Game Entity/Game Entity Shared Seed")]
public class GameEntitySharedSeed : MonoBehaviour, IGameEntityComponent
{
	[Tooltip("Invoked on every client when the entity is created, with a seed that's the same on all of them.")]
	[SerializeField]
	private UnityEvent<int> onSeed;

	private GameEntity _entity;

	public void OnEntityInit()
	{
		if (_entity == null)
		{
			_entity = GetComponentInParent<GameEntity>();
		}
		if (!(_entity == null) && !(_entity.manager == null))
		{
			int netIdFromEntityId = _entity.manager.GetNetIdFromEntityId(_entity.id);
			onSeed?.Invoke(StaticHash.Compute(netIdFromEntityId));
		}
	}

	public void OnEntityDestroy()
	{
	}

	public void OnEntityStateChange(long prevState, long newState)
	{
	}
}
