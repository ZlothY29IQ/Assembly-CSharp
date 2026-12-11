using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public class XSceneEvent
{
	[Tooltip("Same-scene listeners, called first")]
	[SerializeField]
	private UnityEvent local = new UnityEvent();

	[Tooltip("Receivers in other scenes, called after the local listeners")]
	[SerializeField]
	private List<XSceneRef<XSceneEventReceiver>> receivers = new List<XSceneRef<XSceneEventReceiver>>();

	public UnityEvent Local => local;

	public IReadOnlyList<XSceneRef<XSceneEventReceiver>> Receivers => receivers;

	public int Invoke(UnityEngine.Object context = null)
	{
		local?.Invoke();
		int num = 0;
		for (int i = 0; i < receivers.Count; i++)
		{
			if (XSceneEventUtil.TryGetReceiver(receivers[i], context, out var receiver))
			{
				receiver.Invoke();
				num++;
			}
		}
		return num;
	}
}
[Serializable]
public class XSceneEvent<T>
{
	[Tooltip("Same-scene listeners, called first")]
	[SerializeField]
	private UnityEvent<T> local = new UnityEvent<T>();

	[Tooltip("Receivers in other scenes, called after the local listeners")]
	[SerializeField]
	private List<XSceneRef<XSceneEventReceiver<T>>> receivers = new List<XSceneRef<XSceneEventReceiver<T>>>();

	public UnityEvent<T> Local => local;

	public IReadOnlyList<XSceneRef<XSceneEventReceiver<T>>> Receivers => receivers;

	public int Invoke(T value, UnityEngine.Object context = null)
	{
		local?.Invoke(value);
		int num = 0;
		for (int i = 0; i < receivers.Count; i++)
		{
			if (XSceneEventUtil.TryGetReceiver(receivers[i], context, out var receiver))
			{
				receiver.Invoke(value);
				num++;
			}
		}
		return num;
	}
}
