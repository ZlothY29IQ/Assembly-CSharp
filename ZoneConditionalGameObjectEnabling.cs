using System;
using UnityEngine;

public class ZoneConditionalGameObjectEnabling : MonoBehaviour
{
	[SerializeField]
	private GTZone zone;

	[SerializeField]
	private bool invisibleWhileLoaded;

	[SerializeField]
	private GameObject[] gameObjects;

	private void Start()
	{
		OnZoneChanged();
		ZoneManagement instance = ZoneManagement.instance;
		instance.onZoneChanged = (Action)Delegate.Combine(instance.onZoneChanged, new Action(OnZoneChanged));
	}

	private void OnDestroy()
	{
		ZoneManagement instance = ZoneManagement.instance;
		instance.onZoneChanged = (Action)Delegate.Remove(instance.onZoneChanged, new Action(OnZoneChanged));
	}

	private void OnZoneChanged()
	{
		if (gameObjects == null)
		{
			return;
		}
		bool active = ZoneManagement.IsInZone(zone) != invisibleWhileLoaded;
		for (int i = 0; i < gameObjects.Length; i++)
		{
			if (gameObjects[i] != null)
			{
				gameObjects[i].SetActive(active);
			}
		}
	}
}
