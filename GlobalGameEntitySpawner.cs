using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[AddComponentMenu("GorillaTag/Game Entity/Global Game Entity Spawner")]
public class GlobalGameEntitySpawner : MonoBehaviour, IGlobalGameEntitySource, ISerializationCallbackReceiver
{
	[Serializable]
	public struct WeightedSpawn
	{
		[Tooltip("Game entity prefab to spawn. Added to the global entity registry automatically.")]
		public GameEntity prefab;

		[Tooltip("Relative chance of picking this entry. 0 never picks it.")]
		[Min(0f)]
		public float weight;
	}

	[Tooltip("Entities to choose from on each spawn, weighted by relative chance. Entries with no prefab or a weight of 0 are skipped.")]
	[SerializeField]
	private WeightedSpawn[] spawns = Array.Empty<WeightedSpawn>();

	[Tooltip("Where to spawn. Defaults to this transform.")]
	[SerializeField]
	private Transform spawnPoint;

	[Tooltip("Minimum seconds between spawns from this spawner.")]
	[SerializeField]
	private float cooldown = 1f;

	[Tooltip("Invoked on the client that requests the spawn: the zone authority's for Spawn, the local player's for SpawnInHand.")]
	[SerializeField]
	private UnityEvent onSpawnRequested;

	[SerializeField]
	[HideInInspector]
	private GameEntity prefab;

	private float _lastSpawnTime = float.NegativeInfinity;

	public IReadOnlyList<WeightedSpawn> Spawns => spawns;

	IEnumerable<GameEntity> IGlobalGameEntitySource.GlobalEntityPrefabs
	{
		get
		{
			if (spawns == null)
			{
				yield break;
			}
			WeightedSpawn[] array = spawns;
			for (int i = 0; i < array.Length; i++)
			{
				WeightedSpawn weightedSpawn = array[i];
				if (weightedSpawn.prefab != null)
				{
					yield return weightedSpawn.prefab;
				}
			}
		}
	}

	public void Spawn()
	{
		Transform transform = ((spawnPoint != null) ? spawnPoint : base.transform);
		SpawnAt(transform.position, transform.rotation);
	}

	public void SpawnAt(Vector3 position, Quaternion rotation)
	{
		GameEntityManager activeManager = GameEntityManager.activeManager;
		if (!(activeManager == null) && activeManager.IsAuthority() && activeManager.IsZoneActive() && !(Time.time - _lastSpawnTime < cooldown) && activeManager.IsPositionInManagerBounds(position) && TryPickSpawn(out var _, out var typeId))
		{
			_lastSpawnTime = Time.time;
			activeManager.RequestCreateItem(typeId, position, rotation, 0L);
			onSpawnRequested?.Invoke();
		}
	}

	public void SpawnInHand()
	{
		GameEntityManager activeManager = GameEntityManager.activeManager;
		GamePlayer gamePlayer = ((GamePlayerLocal.instance != null) ? GamePlayerLocal.instance.gamePlayer : null);
		if (activeManager == null || gamePlayer == null || !activeManager.IsZoneActive() || Time.time - _lastSpawnTime < cooldown)
		{
			return;
		}
		Transform transform = ((spawnPoint != null) ? spawnPoint : base.transform);
		if (TryGetNearestHand(gamePlayer, transform.position, out var isLeftHand) && !gamePlayer.IsHoldingEntity(activeManager, isLeftHand) && TryPickSpawn(out var gameEntity, out var typeId))
		{
			Vector3 localPosition = Vector3.zero;
			Quaternion localRotation = Quaternion.identity;
			if (gameEntity.TryGetComponent<GameGrabbable>(out var component))
			{
				component.TryGetHandLocalPose(isLeftHand, out localPosition, out localRotation);
			}
			_lastSpawnTime = Time.time;
			activeManager.RequestCreateItemInLocalHand(typeId, isLeftHand, localPosition, localRotation);
			onSpawnRequested?.Invoke();
		}
	}

	private static bool TryGetNearestHand(GamePlayer gamePlayer, Vector3 position, out bool isLeftHand)
	{
		Transform handTransform = gamePlayer.GetHandTransform(0);
		Transform handTransform2 = gamePlayer.GetHandTransform(1);
		if (handTransform == null || handTransform2 == null)
		{
			isLeftHand = handTransform != null;
			if (!(handTransform != null))
			{
				return handTransform2 != null;
			}
			return true;
		}
		isLeftHand = (handTransform.position - position).sqrMagnitude <= (handTransform2.position - position).sqrMagnitude;
		return true;
	}

	private bool TryPickSpawn(out GameEntity prefab, out int typeId)
	{
		prefab = null;
		typeId = 0;
		if (spawns == null || spawns.Length == 0)
		{
			return false;
		}
		float num = 0f;
		WeightedSpawn[] array = spawns;
		for (int i = 0; i < array.Length; i++)
		{
			WeightedSpawn entry = array[i];
			if (IsPickable(in entry, out var _))
			{
				num += entry.weight;
			}
		}
		if (num <= 0f)
		{
			return false;
		}
		float num2 = UnityEngine.Random.value * num;
		int num3 = -1;
		for (int j = 0; j < spawns.Length; j++)
		{
			if (IsPickable(in spawns[j], out var typeId3))
			{
				num3 = j;
				prefab = spawns[j].prefab;
				typeId = typeId3;
				num2 -= spawns[j].weight;
				if (num2 < 0f)
				{
					return true;
				}
			}
		}
		return num3 >= 0;
	}

	private static bool IsPickable(in WeightedSpawn entry, out int typeId)
	{
		typeId = 0;
		if (entry.prefab == null || !(entry.weight > 0f))
		{
			return false;
		}
		typeId = entry.prefab.gameObject.name.GetStaticHash();
		return GlobalGameEntityRegistry.IsGlobalType(typeId);
	}

	void ISerializationCallbackReceiver.OnBeforeSerialize()
	{
	}

	void ISerializationCallbackReceiver.OnAfterDeserialize()
	{
		if ((object)prefab != null)
		{
			if (spawns == null || spawns.Length == 0)
			{
				spawns = new WeightedSpawn[1]
				{
					new WeightedSpawn
					{
						prefab = prefab,
						weight = 1f
					}
				};
			}
			prefab = null;
		}
	}

	private void Reset()
	{
		spawns = new WeightedSpawn[1]
		{
			new WeightedSpawn
			{
				weight = 1f
			}
		};
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.DrawWireSphere(((spawnPoint != null) ? spawnPoint : base.transform).position, 0.1f);
	}
}
