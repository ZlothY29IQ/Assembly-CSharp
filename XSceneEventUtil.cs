using System;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class XSceneEventUtil
{
	public static bool TryGetReceiver<TReceiver>(XSceneRef<TReceiver> reference, UnityEngine.Object context, out TReceiver receiver) where TReceiver : Component
	{
		receiver = null;
		if (reference == null || !reference.IsSet)
		{
			return false;
		}
		if (reference.TryGet(out receiver))
		{
			return true;
		}
		Scene sceneByBuildIndex = SceneManager.GetSceneByBuildIndex((int)reference.TargetScene);
		if (sceneByBuildIndex.IsValid() && sceneByBuildIndex.isLoaded)
		{
			Debug.LogWarning($"XSceneEvent: no {ReceiverName(typeof(TReceiver))} found for {reference.TargetScene}:{reference.Reference.TargetID}" + (context ? (" (from " + context.name + ")") : ""), context);
		}
		return false;
	}

	private static string ReceiverName(Type type)
	{
		if (!type.IsGenericType)
		{
			return type.Name;
		}
		return type.Name.Substring(0, type.Name.IndexOf('`')) + "<" + type.GetGenericArguments()[0].Name + ">";
	}
}
