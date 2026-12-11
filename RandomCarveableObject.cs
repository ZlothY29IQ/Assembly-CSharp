using System;
using Cysharp.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;
using Voxels;

public class RandomCarveableObject : MonoBehaviour
{
	[SerializeField]
	private Transform spawnPoint;

	[SerializeField]
	private GameObject[] prefabs;

	[SerializeField]
	private byte materialId;

	[SerializeField]
	private VoxelWorld world;

	[SerializeField]
	private GameObject spawnFX;

	[Tooltip("Picks the prefab index. Set it to manual publish so clients only sync once the authority's world has reset.")]
	[SerializeField]
	private NetworkedIndexSelector selector;

	private GameObject _carveable;

	private UnityEngine.BoundsInt _voxelBounds;

	private void Awake()
	{
		if ((object)world == null)
		{
			world = GetComponentInParent<VoxelWorld>();
		}
		spawnFX.SetActive(value: false);
		for (int num = spawnPoint.childCount - 1; num >= 0; num--)
		{
			JamUtil.Destroy(spawnPoint.GetChild(num).gameObject);
		}
		selector.EntryCount = prefabs.Length;
	}

	private void SetCarveable(int index)
	{
		for (int num = spawnPoint.childCount - 1; num >= 0; num--)
		{
			JamUtil.Destroy(spawnPoint.GetChild(num).gameObject);
		}
		_carveable = UnityEngine.Object.Instantiate(prefabs[index], spawnPoint.position, spawnPoint.rotation, spawnPoint);
		_carveable.transform.localScale = Vector3.one;
	}

	public void SpawnCarveable(int index)
	{
		SpawnCarveableAsync(index).Forget();
	}

	private async UniTaskVoid SpawnCarveableAsync(int index)
	{
		_ = 1;
		try
		{
			if (!IsValidPrefab(index))
			{
				Debug.LogError($"Invalid index: {index}");
				return;
			}
			spawnFX.SetActive(value: false);
			await UniTask.WaitUntil(() => world.WorldGenerationComplete);
			SetCarveable(index);
			_carveable.gameObject.SetActive(value: false);
			world.ResetChunk(int3.zero);
			await UniTask.WaitUntil(() => world.BoundsChunksLoaded(world.WorldBounds), PlayerLoopTiming.PostLateUpdate);
			_carveable.gameObject.SetActive(value: true);
			spawnFX.SetActive(value: true);
			if (selector.HasAuthority)
			{
				selector.Publish();
			}
			else if (!VoxelManager.HasAuthority)
			{
				VoxelManager.RequestWorldState(world);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private bool IsValidPrefab(int index)
	{
		if (index >= 0)
		{
			return index < prefabs.Length;
		}
		return false;
	}
}
