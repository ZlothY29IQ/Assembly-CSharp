using System.Collections.Generic;
using UnityEngine;

public class GlobalGameEntityRegistry : ScriptableObject
{
	public const string ResourcePath = "GlobalGameEntityRegistry";

	[SerializeField]
	private List<GameEntity> entities = new List<GameEntity>();

	private static readonly HashSet<int> s_globalTypeIds = new HashSet<int>();

	private static bool s_loaded;

	public IReadOnlyList<GameEntity> Entities => entities;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void LoadOnStartup()
	{
		s_loaded = false;
		s_globalTypeIds.Clear();
		EnsureLoaded();
	}

	public static void EnsureLoaded()
	{
		if (s_loaded)
		{
			return;
		}
		s_loaded = true;
		GlobalGameEntityRegistry globalGameEntityRegistry = Resources.Load<GlobalGameEntityRegistry>("GlobalGameEntityRegistry");
		if (globalGameEntityRegistry == null)
		{
			Debug.LogError("GlobalGameEntityRegistry: no registry found at Resources/GlobalGameEntityRegistry. Globally spawned game entities will not work.");
			return;
		}
		foreach (GameEntity entity in globalGameEntityRegistry.entities)
		{
			if ((bool)entity)
			{
				s_globalTypeIds.Add(entity.gameObject.name.GetStaticHash());
			}
		}
		GameEntityManager.AddToFactory(globalGameEntityRegistry.entities);
	}

	public static bool IsGlobalType(int entityTypeId)
	{
		EnsureLoaded();
		return s_globalTypeIds.Contains(entityTypeId);
	}
}
